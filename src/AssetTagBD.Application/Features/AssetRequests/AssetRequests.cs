using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.AssetRequests;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.AssetRequests;

public sealed record CreateAssetRequestCommand(
    AssetCategory? Category,
    string Description,
    DateTime? NeededBy,
    string? SignatureDataUrl) : IRequest<Result<AssetRequestDto>>;

public sealed record GetAssetRequestsQuery(
    AssetRequestStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<AssetRequestDto>>>;

public sealed record GetAllAssetRequestsQuery() : IRequest<Result<IReadOnlyList<AssetRequestDto>>>;

public sealed record GetAssetRequestByIdQuery(Guid Id) : IRequest<Result<AssetRequestDto>>;

public sealed record ApproveAssetRequestCommand(Guid Id, string? DecisionNotes)
    : IRequest<Result<AssetRequestDto>>;

public sealed record RejectAssetRequestCommand(Guid Id, string? DecisionNotes)
    : IRequest<Result<AssetRequestDto>>;

public sealed record FulfillAssetRequestCommand(Guid Id, Guid? AssetId = null)
    : IRequest<Result<AssetRequestDto>>;

public sealed class CreateAssetRequestCommandValidator : AbstractValidator<CreateAssetRequestCommand>
{
    public CreateAssetRequestCommandValidator()
    {
        RuleFor(x => x.Category).IsInEnum().When(x => x.Category.HasValue);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.SignatureDataUrl).MaximumLength(4_000_000)
            .Must(url => string.IsNullOrWhiteSpace(url) ||
                         System.Text.RegularExpressions.Regex.IsMatch(url,
                             @"^data:image/(png|jpeg|gif|webp);base64,",
                             System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .WithMessage("SignatureDataUrl must be a data:image/(png|jpeg|gif|webp);base64, URL.");
    }
}

public sealed class GetAssetRequestsQueryValidator : AbstractValidator<GetAssetRequestsQuery>
{
    public GetAssetRequestsQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
    }
}

public sealed class GetAssetRequestByIdQueryValidator : AbstractValidator<GetAssetRequestByIdQuery>
{
    public GetAssetRequestByIdQueryValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class ApproveAssetRequestCommandValidator : AbstractValidator<ApproveAssetRequestCommand>
{
    public ApproveAssetRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.DecisionNotes).MaximumLength(1000);
    }
}

public sealed class RejectAssetRequestCommandValidator : AbstractValidator<RejectAssetRequestCommand>
{
    public RejectAssetRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.DecisionNotes).MaximumLength(1000);
    }
}

public sealed class FulfillAssetRequestCommandValidator : AbstractValidator<FulfillAssetRequestCommand>
{
    public FulfillAssetRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

internal static class AssetRequestDtoFactory
{
    public static AssetRequestDto FromEntity(AssetRequest request) => new(
        request.Id,
        request.RequestedByUserId,
        request.Category,
        request.Description,
        request.NeededBy,
        request.Status,
        request.ReviewedByUserId,
        request.ReviewedAt,
        request.DecisionNotes,
        request.CreatedAssetId,
        !string.IsNullOrWhiteSpace(request.SignatureDataUrl),
        SignatureDataUrl: request.SignatureDataUrl);
}

public sealed class CreateAssetRequestCommandHandler
    : IRequestHandler<CreateAssetRequestCommand, Result<AssetRequestDto>>
{
    private readonly IAssetRequestRepository _requests;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CreateAssetRequestCommandHandler(
        IAssetRequestRepository requests, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _requests = requests;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<AssetRequestDto>> Handle(
        CreateAssetRequestCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.TenantId.HasValue)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var entity = new AssetRequest
        {
            TenantId = _currentUser.TenantId.Value,
            RequestedByUserId = _currentUser.UserId.Value,
            Category = request.Category,
            Description = request.Description.Trim(),
            NeededBy = request.NeededBy.AsUtc(),
            Status = AssetRequestStatus.Pending,
            SignatureDataUrl = string.IsNullOrWhiteSpace(request.SignatureDataUrl)
                ? null : request.SignatureDataUrl
        };

        await _requests.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(AssetRequestDtoFactory.FromEntity(entity));
    }
}

public sealed class GetAssetRequestsQueryHandler
    : IRequestHandler<GetAssetRequestsQuery, Result<PagedResult<AssetRequestDto>>>
{
    private readonly IAssetRequestRepository _requests;
    private readonly ICurrentUserService _currentUser;

    public GetAssetRequestsQueryHandler(
        IAssetRequestRepository requests, ICurrentUserService currentUser)
    {
        _requests = requests;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<AssetRequestDto>>> Handle(
        GetAssetRequestsQuery request, CancellationToken cancellationToken)
    {
        var isEmployee = string.Equals(_currentUser.Role, "Employee", StringComparison.Ordinal);
        var page = await _requests.SearchAsync(
            request.Status, request.PageNumber, request.PageSize,
            isEmployee ? _currentUser.UserId : null, cancellationToken);

        var items = page.Items.Select(AssetRequestDtoFactory.FromEntity).ToList();

        return Result.Success(PagedResult<AssetRequestDto>.Create(
            items, page.PageNumber, page.PageSize, page.TotalCount));
    }
}

public sealed class GetAllAssetRequestsQueryHandler
    : IRequestHandler<GetAllAssetRequestsQuery, Result<IReadOnlyList<AssetRequestDto>>>
{
    private readonly IAssetRequestRepository _requests;
    private readonly IUserRepository _users;
    private readonly ICurrentUserService _currentUser;

    public GetAllAssetRequestsQueryHandler(
        IAssetRequestRepository requests, IUserRepository users, ICurrentUserService currentUser)
    {
        _requests = requests;
        _users = users;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<AssetRequestDto>>> Handle(
        GetAllAssetRequestsQuery request, CancellationToken cancellationToken)
    {
        var isEmployee = string.Equals(_currentUser.Role, "Employee", StringComparison.Ordinal);
        var all = await _requests.GetAllForUserAsync(
            isEmployee ? _currentUser.UserId : null, cancellationToken);
        var items = new List<AssetRequestDto>();
        foreach (var entity in all)
        {
            var dto = AssetRequestDtoFactory.FromEntity(entity);
            var requester = await _users.GetByIdAsync(entity.RequestedByUserId, cancellationToken);
            items.Add(dto with { RequestedByName = requester?.FullName });
        }
        return Result.Success<IReadOnlyList<AssetRequestDto>>(items);
    }
}

public sealed class GetAssetRequestByIdQueryHandler
    : IRequestHandler<GetAssetRequestByIdQuery, Result<AssetRequestDto>>
{
    private readonly IAssetRequestRepository _requests;
    private readonly ICurrentUserService _currentUser;

    public GetAssetRequestByIdQueryHandler(
        IAssetRequestRepository requests, ICurrentUserService currentUser)
    {
        _requests = requests;
        _currentUser = currentUser;
    }

    public async Task<Result<AssetRequestDto>> Handle(
        GetAssetRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var entity = await _requests.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null ||
            (string.Equals(_currentUser.Role, "Employee", StringComparison.Ordinal) &&
             entity.RequestedByUserId != _currentUser.UserId))
        {
            return Result.Failure<AssetRequestDto>(AppErrors.NotFound("Asset request", request.Id));
        }

        return Result.Success(AssetRequestDtoFactory.FromEntity(entity));
    }
}

public sealed class ApproveAssetRequestCommandHandler
    : IRequestHandler<ApproveAssetRequestCommand, Result<AssetRequestDto>>
{
    private readonly IAssetRequestRepository _requests;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public ApproveAssetRequestCommandHandler(
        IAssetRequestRepository requests, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _requests = requests;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<AssetRequestDto>> Handle(
        ApproveAssetRequestCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var entity = await _requests.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.NotFound("Asset request", request.Id));
        }

        if (entity.Status != AssetRequestStatus.Pending)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.Conflict("Only a pending request can be decided."));
        }

        entity.Status = AssetRequestStatus.Approved;
        entity.ReviewedByUserId = _currentUser.UserId.Value;
        entity.ReviewedAt = DateTime.UtcNow;
        entity.DecisionNotes = string.IsNullOrWhiteSpace(request.DecisionNotes) ? null : request.DecisionNotes.Trim();

        _requests.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(AssetRequestDtoFactory.FromEntity(entity));
    }
}

public sealed class RejectAssetRequestCommandHandler
    : IRequestHandler<RejectAssetRequestCommand, Result<AssetRequestDto>>
{
    private readonly IAssetRequestRepository _requests;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public RejectAssetRequestCommandHandler(
        IAssetRequestRepository requests, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _requests = requests;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<AssetRequestDto>> Handle(
        RejectAssetRequestCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var entity = await _requests.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.NotFound("Asset request", request.Id));
        }

        if (entity.Status != AssetRequestStatus.Pending)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.Conflict("Only a pending request can be decided."));
        }

        entity.Status = AssetRequestStatus.Rejected;
        entity.ReviewedByUserId = _currentUser.UserId.Value;
        entity.ReviewedAt = DateTime.UtcNow;
        entity.DecisionNotes = string.IsNullOrWhiteSpace(request.DecisionNotes) ? null : request.DecisionNotes.Trim();

        _requests.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(AssetRequestDtoFactory.FromEntity(entity));
    }
}

public sealed class FulfillAssetRequestCommandHandler
    : IRequestHandler<FulfillAssetRequestCommand, Result<AssetRequestDto>>
{
    private readonly IAssetRequestRepository _requests;
    private readonly IAssetRepository _assets;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public FulfillAssetRequestCommandHandler(
        IAssetRequestRepository requests,
        IAssetRepository assets,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _requests = requests;
        _assets = assets;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<AssetRequestDto>> Handle(
        FulfillAssetRequestCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var entity = await _requests.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.NotFound("Asset request", request.Id));
        }

        if (entity.Status != AssetRequestStatus.Approved)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.Conflict("Only an approved request can be fulfilled."));
        }

        if (request.AssetId.HasValue &&
            await _assets.GetByIdAsync(request.AssetId.Value, cancellationToken) is null)
        {
            return Result.Failure<AssetRequestDto>(AppErrors.NotFound("Asset", request.AssetId.Value));
        }

        entity.Status = AssetRequestStatus.Fulfilled;
        entity.CreatedAssetId = request.AssetId;
        entity.ReviewedByUserId = _currentUser.UserId.Value;
        entity.ReviewedAt = DateTime.UtcNow;

        _requests.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(AssetRequestDtoFactory.FromEntity(entity));
    }
}
