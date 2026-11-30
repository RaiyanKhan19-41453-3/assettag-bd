using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.AuditCampaigns;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.AuditCampaigns;

public sealed record CreateAuditCampaignCommand(
    string Name,
    DateTime? StartedAt = null,
    string? Notes = null) : IRequest<Result<AuditCampaignDto>>;

public sealed record GetAuditCampaignsQuery(
    AuditCampaignStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<AuditCampaignDto>>>;

public sealed record GetAllAuditCampaignsQuery() : IRequest<Result<IReadOnlyList<AuditCampaignDto>>>;

public sealed record GetAuditCampaignByIdQuery(Guid Id) : IRequest<Result<AuditCampaignDetailDto>>;

public sealed record StartAuditCampaignCommand(Guid Id) : IRequest<Result<AuditCampaignDto>>;

public sealed record CompleteAuditCampaignCommand(Guid Id) : IRequest<Result<AuditCampaignDto>>;

public sealed record RecordAuditCountCommand(
    Guid CampaignId,
    string AssetTag,
    AuditItemStatus Status,
    string? Notes) : IRequest<Result<AuditCampaignItemDto>>;

public sealed record GetAuditCampaignReportQuery(Guid Id) : IRequest<Result<ReportTable>>;

public sealed class CreateAuditCampaignCommandValidator : AbstractValidator<CreateAuditCampaignCommand>
{
    public CreateAuditCampaignCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class GetAuditCampaignsQueryValidator : AbstractValidator<GetAuditCampaignsQuery>
{
    public GetAuditCampaignsQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
    }
}

public sealed class GetAuditCampaignByIdQueryValidator : AbstractValidator<GetAuditCampaignByIdQuery>
{
    public GetAuditCampaignByIdQueryValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class StartAuditCampaignCommandValidator : AbstractValidator<StartAuditCampaignCommand>
{
    public StartAuditCampaignCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class CompleteAuditCampaignCommandValidator : AbstractValidator<CompleteAuditCampaignCommand>
{
    public CompleteAuditCampaignCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class RecordAuditCountCommandValidator : AbstractValidator<RecordAuditCountCommand>
{
    public RecordAuditCountCommandValidator()
    {
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.AssetTag).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class GetAuditCampaignReportQueryValidator : AbstractValidator<GetAuditCampaignReportQuery>
{
    public GetAuditCampaignReportQueryValidator() => RuleFor(x => x.Id).NotEmpty();
}

internal static class AuditCampaignDtoFactory
{
    public static AuditCampaignDto FromEntity(
        AuditCampaign campaign,
        string? createdByName = null,
        int totalItems = 0,
        int countedItems = 0,
        int missingItems = 0) => new(
        campaign.Id, campaign.Name, campaign.Status, campaign.StartedAt,
        campaign.CompletedAt, campaign.CreatedByUserId, campaign.Notes,
        createdByName, totalItems, countedItems, missingItems, campaign.StartedAt);

    public static AuditCampaignItemDto FromItem(
        AuditCampaignItem item,
        Guid campaignId,
        string? assetTag,
        string? assetName = null,
        string? countedByName = null) => new(
        item.Id, campaignId, item.AssetId, assetTag, assetName, item.Status,
        item.CountedAt, item.CountedByUserId, countedByName, item.Notes);
}

public sealed class CreateAuditCampaignCommandHandler
    : IRequestHandler<CreateAuditCampaignCommand, Result<AuditCampaignDto>>
{
    private readonly IAuditCampaignRepository _campaigns;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CreateAuditCampaignCommandHandler(
        IAuditCampaignRepository campaigns, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _campaigns = campaigns;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<AuditCampaignDto>> Handle(
        CreateAuditCampaignCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.TenantId.HasValue)
        {
            return Result.Failure<AuditCampaignDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var campaign = new AuditCampaign
        {
            TenantId = _currentUser.TenantId.Value,
            Name = request.Name.Trim(),
            Status = AuditCampaignStatus.Draft,
            StartedAt = request.StartedAt.AsUtc() ?? DateTime.UtcNow,
            CreatedByUserId = _currentUser.UserId.Value,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
        };

        await _campaigns.AddAsync(campaign, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(AuditCampaignDtoFactory.FromEntity(campaign));
    }
}

public sealed class AuditCampaignSummary
{
    private readonly IAuditCampaignItemRepository _items;
    private readonly IUserRepository _users;

    public AuditCampaignSummary(IAuditCampaignItemRepository items, IUserRepository users)
    {
        _items = items;
        _users = users;
    }

    public async Task<AuditCampaignDto> BuildAsync(
        AuditCampaign campaign, CancellationToken cancellationToken)
    {
        var stored = await _items.GetForCampaignAsync(campaign.Id, cancellationToken);
        var creator = await _users.GetByIdAsync(campaign.CreatedByUserId, cancellationToken);
        return AuditCampaignDtoFactory.FromEntity(
            campaign,
            creator?.FullName,
            stored.Count,
            stored.Count(x => x.CountedAt.HasValue),
            stored.Count(x => x.Status == AuditItemStatus.Missing));
    }
}

public sealed class GetAuditCampaignsQueryHandler
    : IRequestHandler<GetAuditCampaignsQuery, Result<PagedResult<AuditCampaignDto>>>
{
    private readonly IAuditCampaignRepository _campaigns;
    private readonly AuditCampaignSummary _summary;

    public GetAuditCampaignsQueryHandler(
        IAuditCampaignRepository campaigns, AuditCampaignSummary summary)
    {
        _campaigns = campaigns;
        _summary = summary;
    }

    public async Task<Result<PagedResult<AuditCampaignDto>>> Handle(
        GetAuditCampaignsQuery request, CancellationToken cancellationToken)
    {
        var page = await _campaigns.SearchAsync(request.PageNumber, request.PageSize, cancellationToken);
        var items = new List<AuditCampaignDto>(page.Items.Count);
        foreach (var campaign in page.Items)
        {
            items.Add(await _summary.BuildAsync(campaign, cancellationToken));
        }
        return Result.Success(PagedResult<AuditCampaignDto>.Create(
            items, page.PageNumber, page.PageSize, page.TotalCount));
    }
}

public sealed class GetAllAuditCampaignsQueryHandler
    : IRequestHandler<GetAllAuditCampaignsQuery, Result<IReadOnlyList<AuditCampaignDto>>>
{
    private readonly IAuditCampaignRepository _campaigns;
    private readonly AuditCampaignSummary _summary;

    public GetAllAuditCampaignsQueryHandler(
        IAuditCampaignRepository campaigns, AuditCampaignSummary summary)
    {
        _campaigns = campaigns;
        _summary = summary;
    }

    public async Task<Result<IReadOnlyList<AuditCampaignDto>>> Handle(
        GetAllAuditCampaignsQuery request, CancellationToken cancellationToken)
    {
        var campaigns = (await _campaigns.GetAllAsync(cancellationToken))
            .OrderByDescending(x => x.StartedAt)
            .ToList();
        var items = new List<AuditCampaignDto>(campaigns.Count);
        foreach (var campaign in campaigns)
        {
            items.Add(await _summary.BuildAsync(campaign, cancellationToken));
        }
        return Result.Success<IReadOnlyList<AuditCampaignDto>>(items);
    }
}

public sealed class GetAuditCampaignByIdQueryHandler
    : IRequestHandler<GetAuditCampaignByIdQuery, Result<AuditCampaignDetailDto>>
{
    private readonly IAuditCampaignRepository _campaigns;
    private readonly IAuditCampaignItemRepository _items;
    private readonly IAssetRepository _assets;
    private readonly IUserRepository _users;

    public GetAuditCampaignByIdQueryHandler(
        IAuditCampaignRepository campaigns,
        IAuditCampaignItemRepository items,
        IAssetRepository assets,
        IUserRepository users)
    {
        _campaigns = campaigns;
        _items = items;
        _assets = assets;
        _users = users;
    }

    public async Task<Result<AuditCampaignDetailDto>> Handle(
        GetAuditCampaignByIdQuery request, CancellationToken cancellationToken)
    {
        var campaign = await _campaigns.GetByIdAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure<AuditCampaignDetailDto>(AppErrors.NotFound("Audit campaign", request.Id));
        }

        var stored = await _items.GetForCampaignAsync(campaign.Id, cancellationToken);
        var items = new List<AuditCampaignItemDto>(stored.Count);
        foreach (var item in stored)
        {
            var asset = await _assets.GetByIdAsync(item.AssetId, cancellationToken);
            var countedBy = item.CountedByUserId.HasValue
                ? await _users.GetByIdAsync(item.CountedByUserId.Value, cancellationToken)
                : null;
            items.Add(AuditCampaignDtoFactory.FromItem(
                item, campaign.Id, asset?.AssetTag, asset?.Name, countedBy?.FullName));
        }

        return Result.Success(new AuditCampaignDetailDto(
            AuditCampaignDtoFactory.FromEntity(
                campaign,
                (await _users.GetByIdAsync(campaign.CreatedByUserId, cancellationToken))?.FullName,
                stored.Count,
                stored.Count(x => x.CountedAt.HasValue),
                stored.Count(x => x.Status == AuditItemStatus.Missing)),
            items));
    }
}

public sealed class StartAuditCampaignCommandHandler
    : IRequestHandler<StartAuditCampaignCommand, Result<AuditCampaignDto>>
{
    private readonly IAuditCampaignRepository _campaigns;
    private readonly IUnitOfWork _unitOfWork;

    public StartAuditCampaignCommandHandler(IAuditCampaignRepository campaigns, IUnitOfWork unitOfWork)
    {
        _campaigns = campaigns;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<AuditCampaignDto>> Handle(
        StartAuditCampaignCommand request, CancellationToken cancellationToken)
    {
        var campaign = await _campaigns.GetByIdAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure<AuditCampaignDto>(AppErrors.NotFound("Audit campaign", request.Id));
        }

        if (campaign.Status != AuditCampaignStatus.Draft)
        {
            return Result.Failure<AuditCampaignDto>(AppErrors.Conflict("Only a draft campaign can be started."));
        }

        campaign.Status = AuditCampaignStatus.InProgress;
        campaign.StartedAt = DateTime.UtcNow;
        _campaigns.Update(campaign);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(AuditCampaignDtoFactory.FromEntity(campaign));
    }
}

public sealed class CompleteAuditCampaignCommandHandler
    : IRequestHandler<CompleteAuditCampaignCommand, Result<AuditCampaignDto>>
{
    private readonly IAuditCampaignRepository _campaigns;
    private readonly IOutboxWriter _outbox;
    private readonly IUnitOfWork _unitOfWork;

    public CompleteAuditCampaignCommandHandler(
        IAuditCampaignRepository campaigns, IOutboxWriter outbox, IUnitOfWork unitOfWork)
    {
        _campaigns = campaigns;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<AuditCampaignDto>> Handle(
        CompleteAuditCampaignCommand request, CancellationToken cancellationToken)
    {
        var campaign = await _campaigns.GetByIdAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure<AuditCampaignDto>(AppErrors.NotFound("Audit campaign", request.Id));
        }

        if (campaign.Status != AuditCampaignStatus.InProgress)
        {
            return Result.Failure<AuditCampaignDto>(
                AppErrors.Conflict("Only an in-progress campaign can be completed."));
        }

        campaign.Status = AuditCampaignStatus.Completed;
        campaign.CompletedAt = DateTime.UtcNow;
        _campaigns.Update(campaign);

        await _outbox.EnqueueAsync(
            "webhook:AuditCompleted",
            new { CampaignId = campaign.Id, campaign.Name },
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(AuditCampaignDtoFactory.FromEntity(campaign));
    }
}

public sealed class RecordAuditCountCommandHandler
    : IRequestHandler<RecordAuditCountCommand, Result<AuditCampaignItemDto>>
{
    private readonly IAuditCampaignRepository _campaigns;
    private readonly IAuditCampaignItemRepository _items;
    private readonly IAssetRepository _assets;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public RecordAuditCountCommandHandler(
        IAuditCampaignRepository campaigns,
        IAuditCampaignItemRepository items,
        IAssetRepository assets,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _campaigns = campaigns;
        _items = items;
        _assets = assets;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<AuditCampaignItemDto>> Handle(
        RecordAuditCountCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<AuditCampaignItemDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var campaign = await _campaigns.GetByIdAsync(request.CampaignId, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure<AuditCampaignItemDto>(
                AppErrors.NotFound("Audit campaign", request.CampaignId));
        }

        if (campaign.Status != AuditCampaignStatus.InProgress)
        {
            return Result.Failure<AuditCampaignItemDto>(
                AppErrors.Conflict("The campaign is not in progress."));
        }

        var asset = await _assets.GetByTagAsync(
            request.AssetTag.Trim().ToUpperInvariant(), cancellationToken);
        if (asset is null)
        {
            return Result.Failure<AuditCampaignItemDto>(AppErrors.NotFound("Asset", request.AssetTag));
        }

        var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var item = await _items.GetAsync(campaign.Id, asset.Id, cancellationToken);
            var isNew = item is null;
            item ??= new AuditCampaignItem
            {
                TenantId = campaign.TenantId,
                CampaignId = campaign.Id,
                AssetId = asset.Id
            };

            item.Status = request.Status;
            item.CountedAt = DateTime.UtcNow;
            item.CountedByUserId = _currentUser.UserId.Value;
            item.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

            if (isNew)
            {
                await _items.AddAsync(item, cancellationToken);
            }
            else
            {
                _items.Update(item);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);

            return Result.Success(AuditCampaignDtoFactory.FromItem(
                item, campaign.Id, asset.AssetTag, asset.Name));
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }
}

public sealed class GetAuditCampaignReportQueryHandler
    : IRequestHandler<GetAuditCampaignReportQuery, Result<ReportTable>>
{
    private readonly IAuditCampaignRepository _campaigns;
    private readonly IAuditCampaignItemRepository _items;
    private readonly IAssetRepository _assets;

    public GetAuditCampaignReportQueryHandler(
        IAuditCampaignRepository campaigns,
        IAuditCampaignItemRepository items,
        IAssetRepository assets)
    {
        _campaigns = campaigns;
        _items = items;
        _assets = assets;
    }

    public async Task<Result<ReportTable>> Handle(
        GetAuditCampaignReportQuery request, CancellationToken cancellationToken)
    {
        var campaign = await _campaigns.GetByIdAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure<ReportTable>(AppErrors.NotFound("Audit campaign", request.Id));
        }

        var stored = await _items.GetForCampaignAsync(campaign.Id, cancellationToken);
        var rows = new List<IReadOnlyList<string>>();
        foreach (var item in stored)
        {
            var asset = await _assets.GetByIdAsync(item.AssetId, cancellationToken);
            rows.Add(new[]
            {
                asset?.AssetTag ?? string.Empty,
                asset?.Name ?? string.Empty,
                item.Status.ToString(),
                item.CountedAt?.ToString("O") ?? string.Empty,
                item.Notes ?? string.Empty
            });
        }

        return Result.Success(new ReportTable(
            $"Campaign {campaign.Name}",
            new[] { "Asset Tag", "Asset Name", "Status", "Counted At", "Notes" },
            rows));
    }
}
