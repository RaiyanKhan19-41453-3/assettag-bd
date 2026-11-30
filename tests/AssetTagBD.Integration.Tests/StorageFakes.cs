using AssetTagBD.Application.Common.Interfaces;

namespace AssetTagBD.Integration.Tests;

/// <summary>In-memory MinIO/ClamAV stand-ins so tests never need those services.</summary>
public sealed class InMemoryObjectStorage : IObjectStorage
{
    private readonly Dictionary<string, byte[]> _objects = new();

    public Task EnsureBucketAsync(CancellationToken ct = default) => Task.CompletedTask;

    public async Task PutAsync(string key, Stream content, string contentType, CancellationToken ct = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        _objects[key] = buffer.ToArray();
    }

    public Task<Stream> OpenReadAsync(string key, CancellationToken ct = default) =>
        Task.FromResult<Stream>(new MemoryStream(_objects.TryGetValue(key, out var bytes) ? bytes : Array.Empty<byte>()));

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        _objects.Remove(key);
        return Task.CompletedTask;
    }

    public string GetPresignedUrl(string key, TimeSpan expiresIn) => $"https://storage.test/{key}";
}

public sealed class AlwaysCleanScanner : IFileScanner
{
    public Task<bool> IsCleanAsync(Stream content, CancellationToken ct = default) => Task.FromResult(true);
}
