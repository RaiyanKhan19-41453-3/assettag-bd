using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Infrastructure.Configuration;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Configuration;
using MimeKit;

namespace AssetTagBD.Infrastructure.Services;

/// <summary>Production email sender. Configure Email:Smtp:* and Email:From.</summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly ITenantBrandingRepository _branding;

    public SmtpEmailSender(IConfiguration configuration, ITenantBrandingRepository branding)
    {
        _configuration = configuration;
        _branding = branding;
    }

    public async Task SendPasswordResetAsync(string email, string token, CancellationToken cancellationToken = default)
    {
        var host = _configuration["Email:Smtp:Host"]
            ?? throw new InvalidOperationException("Email:Smtp:Host is not configured.");
        var port = int.TryParse(_configuration["Email:Smtp:Port"], out var parsed) ? parsed : 587;
        var from = _configuration["Email:From"] ?? "noreply@assettagbd.local";
        var fromName = _configuration["Email:FromName"] ?? "AssetTag BD";
        var user = _configuration["Email:Smtp:User"];
        var password = SecretReader.Read(_configuration, "Email:Smtp:Password");
        var useSsl = _configuration.GetValue<bool>("Email:Smtp:UseSsl");

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromName, from));
        message.To.Add(MailboxAddress.Parse(email));
        message.Subject = "Reset your AssetTag BD password";
        message.Body = new TextPart("plain")
        {
            Text = $"Use this token to reset your password:\n\n{token}\n\n" +
                   "It expires in one hour. If you did not request this, ignore this email."
        };

        using var client = new SmtpClient();
        await client.ConnectAsync(host, port, useSsl, cancellationToken);

        if (!string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(password))
        {
            await client.AuthenticateAsync(user, password, cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    /// <summary>Generic transactional email used by verification and other flows.</summary>
    public async Task SendAsync(
        string to,
        string subject,
        string htmlBody,
        CancellationToken ct = default)
    {
        var body = await WithBrandedFooterAsync(htmlBody, ct);
        await SendCoreAsync(to, subject, body, null, null, ct);
    }

    public async Task SendWithAttachmentAsync(
        string to,
        string subject,
        string htmlBody,
        byte[]? attachment = null,
        string? attachmentName = null,
        CancellationToken ct = default)
    {
        var body = await WithBrandedFooterAsync(htmlBody, ct);
        await SendCoreAsync(to, subject, body, attachment, attachmentName, ct);
    }

    private async Task<string> WithBrandedFooterAsync(
        string htmlBody, CancellationToken cancellationToken)
    {
        // In background sweeps the tenant comes from ITenantOverride; for
        // anonymous auth flows there is no tenant and the generic body is used.
        var branding = await _branding.GetCurrentAsync(cancellationToken);
        var footer = branding?.EmailFooterHtml;
        return string.IsNullOrWhiteSpace(footer) ? htmlBody : htmlBody + SanitizeFooter(footer);
    }

    // Strict allowlist for tenant-supplied footer HTML: plain text plus
    // <p>, <b>, <i>, <br> and <a href="https://...">. Everything else (scripts,
    // event handlers, forms, external images, style attributes, ...) is dropped.
    private static readonly Regex UnsafeBlock = new(
        @"(?is)<\s*(script|style|iframe|object|embed|form|svg|math|template|noscript|link|meta|base)\b[^>]*>.*?<\s*/\s*\1\s*>",
        RegexOptions.Compiled);
    private static readonly Regex UnsafeElement = new(
        @"(?is)<\s*(script|style|iframe|object|embed|form|svg|math|template|noscript|link|meta|base|img)\b[^>]*/?\s*>",
        RegexOptions.Compiled);
    private static readonly Regex HtmlComment = new(@"(?s)<!--.*?-->", RegexOptions.Compiled);
    private static readonly Regex AnyTag = new(@"(?s)<[^>]*>", RegexOptions.Compiled);
    private static readonly Regex SimpleTag = new(
        @"(?i)^<(?<close>/?)(?<name>p|b|i)\b[^>]*>$", RegexOptions.Compiled);
    private static readonly Regex BreakTag = new(@"(?i)^<br\b[^>]*>$", RegexOptions.Compiled);
    private static readonly Regex AnchorTag = new(@"(?is)^<a\b(?<attrs>.*)>$", RegexOptions.Compiled);
    private static readonly Regex HrefAttribute = new(
        @"(?is)\bhref\s*=\s*(?:""(?<double>[^""]*)""|'(?<single>[^']*)'|(?<bare>[^\s>]+))",
        RegexOptions.Compiled);

    internal static string SanitizeFooter(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;

        var cleaned = UnsafeBlock.Replace(html, string.Empty);
        cleaned = UnsafeElement.Replace(cleaned, string.Empty);
        cleaned = HtmlComment.Replace(cleaned, string.Empty);

        var output = new StringBuilder(cleaned.Length);
        var position = 0;
        foreach (Match tag in AnyTag.Matches(cleaned))
        {
            if (tag.Index > position)
            {
                output.Append(WebUtility.HtmlEncode(
                    WebUtility.HtmlDecode(cleaned[position..tag.Index])));
            }
            output.Append(RewriteTag(tag.Value));
            position = tag.Index + tag.Length;
        }
        if (position < cleaned.Length)
        {
            output.Append(WebUtility.HtmlEncode(WebUtility.HtmlDecode(cleaned[position..])));
        }
        return output.ToString();
    }

    private static string RewriteTag(string raw)
    {
        var tag = raw.Trim();
        var simple = SimpleTag.Match(tag);
        if (simple.Success)
        {
            return $"<{simple.Groups["close"].Value}{simple.Groups["name"].Value.ToLowerInvariant()}>";
        }
        if (BreakTag.IsMatch(tag)) return "<br>";
        if (string.Equals(tag, "</a>", StringComparison.OrdinalIgnoreCase)) return "</a>";

        var anchor = AnchorTag.Match(tag);
        if (anchor.Success)
        {
            var href = HrefAttribute.Match(anchor.Groups["attrs"].Value);
            var value = href.Success
                ? href.Groups["double"].Value + href.Groups["single"].Value + href.Groups["bare"].Value
                : string.Empty;
            if (Uri.TryCreate(WebUtility.HtmlDecode(value), UriKind.Absolute, out var uri) &&
                string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return $"<a href=\"{WebUtility.HtmlEncode(uri.AbsoluteUri)}\">";
            }
        }
        return string.Empty;
    }

    private async Task SendCoreAsync(
        string to,
        string subject,
        string htmlBody,
        byte[]? attachment,
        string? attachmentName,
        CancellationToken ct)
    {
        var host = _configuration["Email:Smtp:Host"]
            ?? throw new InvalidOperationException("Email:Smtp:Host is not configured.");
        var port = int.TryParse(_configuration["Email:Smtp:Port"], out var parsed) ? parsed : 587;
        var from = _configuration["Email:From"] ?? "noreply@assettagbd.local";
        var fromName = _configuration["Email:FromName"] ?? "AssetTag BD";
        var user = _configuration["Email:Smtp:User"];
        var password = SecretReader.Read(_configuration, "Email:Smtp:Password");
        var useSsl = _configuration.GetValue<bool>("Email:Smtp:UseSsl");

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromName, from));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        var builder = new BodyBuilder { HtmlBody = htmlBody };
        if (attachment is { Length: > 0 })
        {
            builder.Attachments.Add(attachmentName ?? "report.xlsx", attachment);
        }
        message.Body = builder.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(host, port, useSsl, ct);

        if (!string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(password))
        {
            await client.AuthenticateAsync(user, password, ct);
        }

        await client.SendAsync(message, ct);
        await client.DisconnectAsync(true, ct);
    }
}
