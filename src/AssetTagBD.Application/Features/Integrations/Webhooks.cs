using System.Net;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Integrations;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Integrations;

public sealed record CreateWebhookCommand(
    string Name,
    string Url,
    IReadOnlyList<string>? Events = null,
    string? EventsCsv = null,
    bool IsActive = true) : IRequest<Result<WebhookDto>>;

public sealed record UpdateWebhookCommand(
    Guid Id,
    string Name,
    string Url,
    IReadOnlyList<string>? Events,
    bool IsActive,
    string? EventsCsv = null) : IRequest<Result<WebhookDto>>;

public sealed record DeleteWebhookCommand(Guid Id) : IRequest<Result<bool>>;

public sealed record GetWebhooksQuery() : IRequest<Result<IReadOnlyList<WebhookDto>>>;

public sealed record GetWebhookDeliveriesQuery(
    Guid WebhookId,
    int PageNumber = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<WebhookDeliveryDto>>>;

public static class WebhookUrlValidator
{
    /// <summary>SSRF guard: no private, loopback, link-local or reserved targets,
    /// at creation time and again at delivery time. HTTPS only in production.</summary>
    public static bool IsValid(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme == Uri.UriSchemeHttps) return IsPublicHost(uri.Host);

        var isDevelopment = !string.Equals(
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
            "Production", StringComparison.OrdinalIgnoreCase);
        return isDevelopment && uri.Scheme == Uri.UriSchemeHttp &&
               (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                uri.Host.Equals("127.0.0.1", StringComparison.Ordinal) ||
                uri.Host.Equals("::1", StringComparison.Ordinal));
    }

    public static bool IsPublicHost(string host)
    {
        if (IPAddress.TryParse(host, out var literal)) return IsPublicAddress(literal);
        try
        {
            var addresses = System.Net.Dns.GetHostAddresses(host);
            return addresses.Length > 0 && addresses.All(IsPublicAddress);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork &&
            address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
        {
            return false;
        }
        if (IPAddress.IsLoopback(address)) return false;

        var bytes = address.GetAddressBytes();
        if (bytes.Length == 16)
        {
            // Unspecified ::/128
            if (bytes.All(b => b == 0)) return false;
            // Multicast ff00::/8
            if (bytes[0] == 0xFF) return false;
            // IPv6 unique-local fc00::/7 and link-local fe80::/10.
            if ((bytes[0] & 0xFE) == 0xFC) return false;
            if (bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80) return false;
            // Documentation 2001:db8::/32 - not routable/public.
            if (bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0D && bytes[3] == 0xB8) return false;
        }
        else if (bytes.Length == 4)
        {
            if (bytes[0] == 0 || bytes[0] == 10 || bytes[0] == 127 ||
                bytes[0] >= 224) return false;
            if (bytes[0] == 100 && (bytes[1] & 0xC0) == 64) return false; // CGNAT 100.64.0.0/10
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return false;
            if (bytes[0] == 192 && (bytes[1] == 168 || bytes[1] == 0)) return false;
            if (bytes[0] == 169 && bytes[1] == 254) return false;
            if (bytes[0] == 198 && (bytes[1] == 18 || bytes[1] == 19)) return false; // benchmark
        }
        return true;
    }

    public static bool EventsValid(IReadOnlyList<string>? events) =>
        events is { Count: > 0 } && events.All(IsKnownEvent);

    public static bool CsvValid(string? csv) =>
        !string.IsNullOrWhiteSpace(csv) &&
        csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .All(IsKnownEvent);

    private static bool IsKnownEvent(string value) =>
        Enum.TryParse<WebhookEvent>(value, true, out var parsed) && Enum.IsDefined(parsed);
}

public sealed class CreateWebhookCommandValidator : AbstractValidator<CreateWebhookCommand>
{
    public CreateWebhookCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Url).NotEmpty().MaximumLength(2048)
            .Must(WebhookUrlValidator.IsValid)
            .WithMessage("Webhook URL must be an absolute HTTPS URL (HTTP is allowed for localhost outside production).");
        RuleFor(x => x).Must(x =>
                (x.Events is { Count: > 0 } ? WebhookUrlValidator.EventsValid(x.Events) : WebhookUrlValidator.CsvValid(x.EventsCsv)))
            .WithMessage("At least one known webhook event is required.");
    }
}

public sealed class UpdateWebhookCommandValidator : AbstractValidator<UpdateWebhookCommand>
{
    public UpdateWebhookCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Url).NotEmpty().MaximumLength(2048)
            .Must(WebhookUrlValidator.IsValid)
            .WithMessage("Webhook URL must be an absolute HTTPS URL (HTTP is allowed for localhost outside production).");
        RuleFor(x => x).Must(x =>
                (x.Events is { Count: > 0 } ? WebhookUrlValidator.EventsValid(x.Events) : WebhookUrlValidator.CsvValid(x.EventsCsv)))
            .WithMessage("At least one known webhook event is required.");
    }
}

public sealed class DeleteWebhookCommandValidator : AbstractValidator<DeleteWebhookCommand>
{
    public DeleteWebhookCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetWebhookDeliveriesQueryValidator : AbstractValidator<GetWebhookDeliveriesQuery>
{
    public GetWebhookDeliveriesQueryValidator()
    {
        RuleFor(x => x.WebhookId).NotEmpty();
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

internal static class WebhookEvents
{
    public static string Normalize(IReadOnlyList<string>? events, string? csv)
    {
        var names = events is { Count: > 0 }
            ? events
            : (csv ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join(',', names.Select(e => Enum.Parse<WebhookEvent>(e, true).ToString()));
    }
}

public sealed class CreateWebhookCommandHandler
    : IRequestHandler<CreateWebhookCommand, Result<WebhookDto>>
{
    private readonly IWebhookRepository _webhooks;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CreateWebhookCommandHandler(
        IWebhookRepository webhooks, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _webhooks = webhooks;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<WebhookDto>> Handle(
        CreateWebhookCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<WebhookDto>(AppErrors.Unauthorized("An active tenant is required."));
        }

        var secret = SecretGenerator.NewBase64Url(32);
        var webhook = new Webhook
        {
            TenantId = _currentUser.TenantId.Value,
            Name = request.Name.Trim(),
            Url = request.Url.Trim(),
            SecretHash = SecretGenerator.Sha256(secret),
            EventsCsv = WebhookEvents.Normalize(request.Events, request.EventsCsv),
            IsActive = request.IsActive
        };

        await _webhooks.AddAsync(webhook, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        // Return the exact HMAC key used for X-AssetTagBD-Signature. The raw
        // secret is never stored or returned; this hash is the signing secret.
        return Result.Success(WebhookDto.FromEntity(webhook, webhook.SecretHash));
    }
}

public sealed class UpdateWebhookCommandHandler
    : IRequestHandler<UpdateWebhookCommand, Result<WebhookDto>>
{
    private readonly IWebhookRepository _webhooks;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateWebhookCommandHandler(IWebhookRepository webhooks, IUnitOfWork unitOfWork)
    {
        _webhooks = webhooks;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<WebhookDto>> Handle(
        UpdateWebhookCommand request, CancellationToken cancellationToken)
    {
        var webhook = await _webhooks.GetByIdAsync(request.Id, cancellationToken);
        if (webhook is null)
        {
            return Result.Failure<WebhookDto>(AppErrors.NotFound("Webhook", request.Id));
        }

        webhook.Name = request.Name.Trim();
        webhook.Url = request.Url.Trim();
        webhook.EventsCsv = WebhookEvents.Normalize(request.Events, request.EventsCsv);
        webhook.IsActive = request.IsActive;

        _webhooks.Update(webhook);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(WebhookDto.FromEntity(webhook));
    }
}

public sealed class DeleteWebhookCommandHandler : IRequestHandler<DeleteWebhookCommand, Result<bool>>
{
    private readonly IWebhookRepository _webhooks;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteWebhookCommandHandler(IWebhookRepository webhooks, IUnitOfWork unitOfWork)
    {
        _webhooks = webhooks;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteWebhookCommand request, CancellationToken cancellationToken)
    {
        var webhook = await _webhooks.GetByIdAsync(request.Id, cancellationToken);
        if (webhook is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Webhook", request.Id));
        }

        _webhooks.Remove(webhook);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}

public sealed class GetWebhooksQueryHandler
    : IRequestHandler<GetWebhooksQuery, Result<IReadOnlyList<WebhookDto>>>
{
    private readonly IWebhookRepository _webhooks;

    public GetWebhooksQueryHandler(IWebhookRepository webhooks) => _webhooks = webhooks;

    public async Task<Result<IReadOnlyList<WebhookDto>>> Handle(
        GetWebhooksQuery request, CancellationToken cancellationToken)
    {
        var webhooks = await _webhooks.GetAllAsync(cancellationToken);
        return Result.Success<IReadOnlyList<WebhookDto>>(
            webhooks.OrderBy(x => x.Name).Select(x => WebhookDto.FromEntity(x)).ToList());
    }
}

public sealed class GetWebhookDeliveriesQueryHandler
    : IRequestHandler<GetWebhookDeliveriesQuery, Result<PagedResult<WebhookDeliveryDto>>>
{
    private readonly IWebhookDeliveryRepository _deliveries;
    private readonly IWebhookRepository _webhooks;

    public GetWebhookDeliveriesQueryHandler(
        IWebhookDeliveryRepository deliveries, IWebhookRepository webhooks)
    {
        _deliveries = deliveries;
        _webhooks = webhooks;
    }

    public async Task<Result<PagedResult<WebhookDeliveryDto>>> Handle(
        GetWebhookDeliveriesQuery request, CancellationToken cancellationToken)
    {
        if (await _webhooks.GetByIdAsync(request.WebhookId, cancellationToken) is null)
        {
            return Result.Failure<PagedResult<WebhookDeliveryDto>>(
                AppErrors.NotFound("Webhook", request.WebhookId));
        }

        var page = await _deliveries.SearchAsync(
            request.WebhookId, request.PageNumber, request.PageSize, cancellationToken);
        var items = page.Items.Select(WebhookDeliveryDto.FromEntity).ToList();
        return Result.Success(PagedResult<WebhookDeliveryDto>.Create(
            items, page.PageNumber, page.PageSize, page.TotalCount));
    }
}
