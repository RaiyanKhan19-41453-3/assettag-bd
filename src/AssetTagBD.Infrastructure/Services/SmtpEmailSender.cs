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
        return string.IsNullOrWhiteSpace(footer) ? htmlBody : htmlBody + footer;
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
