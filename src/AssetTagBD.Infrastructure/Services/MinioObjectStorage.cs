using System.Net.Sockets;
using System.Text;
using Amazon.S3;
using Amazon.S3.Model;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AssetTagBD.Infrastructure.Services;

/// <summary>S3-compatible storage backed by MinIO. All keys are tenant-scoped;
/// the API never exposes the MinIO endpoint or credentials to the browser.</summary>
public sealed class MinioObjectStorage : IObjectStorage
{
    private readonly IAmazonS3 _client;
    private readonly IAmazonS3 _presignClient;
    private readonly string _bucket;

    public MinioObjectStorage(IOptions<MinioSettings> options)
    {
        var settings = options.Value;
        _bucket = settings.Bucket;
        _client = CreateClient(settings.Endpoint, settings);
        _presignClient = CreateClient(settings.PublicEndpoint ?? settings.Endpoint, settings);
    }

    private static AmazonS3Client CreateClient(string endpoint, MinioSettings settings) =>
        new(settings.AccessKey, settings.SecretKey, new AmazonS3Config
        {
            ServiceURL = endpoint,
            ForcePathStyle = true,
            // Do NOT set RegionEndpoint here: it resets ServiceURL and sends
            // signed requests to AWS S3 instead of MinIO.
            AuthenticationRegion = "us-east-1"
        });

    public async Task EnsureBucketAsync(CancellationToken cancellationToken = default)
    {
        var buckets = await _client.ListBucketsAsync(cancellationToken);
        if (buckets.Buckets.Any(b => b.BucketName == _bucket)) return;
        await _client.PutBucketAsync(new PutBucketRequest { BucketName = _bucket }, cancellationToken);
    }

    public async Task PutAsync(
        string key, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        // MinIO starts without a healthcheck, so the startup ensure may have run
        // before it was ready. Creating the bucket here is idempotent.
        await EnsureBucketAsync(cancellationToken);
        if (content.CanSeek) content.Position = 0;
        await _client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType
        }, cancellationToken);
    }

    public async Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        var response = await _client.GetObjectAsync(_bucket, key, cancellationToken);
        return new S3ResponseStream(response);
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            await _client.DeleteObjectAsync(_bucket, key, cancellationToken);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // Deleting a missing object is already the desired end state.
        }
    }

    public string GetPresignedUrl(string key, TimeSpan expiresIn) =>
        _presignClient.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = _bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(expiresIn),
            // Never let an uploaded HTML/SVG execute on the storage origin.
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                ContentType = "application/octet-stream",
                ContentDisposition = "attachment"
            }
        });

    /// <summary>Keeps the S3 response alive for as long as its stream is read.</summary>
    private sealed class S3ResponseStream : Stream
    {
        private readonly GetObjectResponse _response;
        private readonly Stream _inner;

        public S3ResponseStream(GetObjectResponse response)
        {
            _response = response;
            _inner = response.ResponseStream;
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => _inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => _inner.Length;
        public override long Position { get => _inner.Position; set => _inner.Position = value; }
        public override void Flush() => _inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
            _inner.ReadAsync(buffer, offset, count, ct);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) =>
            _inner.ReadAsync(buffer, ct);
        public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
                _response.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

/// <summary>Minimal ClamAV INSTREAM client. Fails closed: if the scanner is
/// unreachable the upload is rejected rather than silently accepted.</summary>
public sealed class ClamAvFileScanner : IFileScanner
{
    private readonly string _host;
    private readonly int _port;
    private readonly bool _enabled;

    public ClamAvFileScanner(IConfiguration configuration)
    {
        _host = configuration["ClamAV:Host"] ?? "clamav";
        _port = configuration.GetValue("ClamAV:Port", 3310);
        _enabled = configuration.GetValue("ClamAV:Enabled", true);
    }

    public async Task<bool> IsCleanAsync(Stream content, CancellationToken cancellationToken = default)
    {
        if (!_enabled) return true;
        if (content.CanSeek) content.Position = 0;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));

        // clamd may still be downloading signatures on a fresh deploy.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await ScanOnceAsync(content, timeout.Token);
            }
            catch (Exception) when (attempt < 2)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500 * (attempt + 1)), timeout.Token);
                if (content.CanSeek) content.Position = 0;
            }
        }
    }

    private async Task<bool> ScanOnceAsync(Stream content, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(_host, _port, cancellationToken);
        await using var stream = client.GetStream();
        var greeting = new byte[64];
        var greetingLength = await stream.ReadAsync(greeting, cancellationToken);
        if (greetingLength == 0 || Encoding.ASCII.GetString(greeting, 0, greetingLength).Trim() == "0")
        {
            throw new InvalidOperationException("ClamAV scanner is not ready.");
        }

        await stream.WriteAsync(Encoding.ASCII.GetBytes("zINSTREAM\0"), cancellationToken);
        var buffer = new byte[8192];
        int read;
        while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
        {
            var length = new byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(length, (uint)read);
            await stream.WriteAsync(length, cancellationToken);
            await stream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
        await stream.WriteAsync(new byte[4], cancellationToken);
        await stream.FlushAsync(cancellationToken);

        // clamd replies "1: stream: OK" / "1: stream: Virus FOUND" on one line.
        var reply = new List<byte>(256);
        var one = new byte[1];
        while (reply.Count < 512)
        {
            var count = await stream.ReadAsync(one, cancellationToken);
            if (count == 0 || one[0] == (byte)'\n' || one[0] == 0) break;
            reply.Add(one[0]);
        }
        var text = Encoding.ASCII.GetString(reply.ToArray()).TrimEnd('\0', '\r', '\n', ' ').Trim();
        return text.Equals("OK", StringComparison.OrdinalIgnoreCase) ||
               text.EndsWith(": OK", StringComparison.OrdinalIgnoreCase);
    }
}
