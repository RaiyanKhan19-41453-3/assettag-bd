using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.SavedViews;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.SavedViews;

public sealed record GetSavedViewsQuery() : IRequest<Result<IReadOnlyList<SavedViewDto>>>;

public sealed record CreateSavedViewCommand(
    string Name,
    string FiltersJson = "{}",
    bool IsShared = false) : IRequest<Result<SavedViewDto>>;

public sealed record DeleteSavedViewCommand(Guid Id) : IRequest<Result<bool>>;

public sealed class CreateSavedViewCommandValidator : AbstractValidator<CreateSavedViewCommand>
{
    public CreateSavedViewCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.FiltersJson).NotEmpty().MaximumLength(4000);
    }
}

public sealed class DeleteSavedViewCommandValidator : AbstractValidator<DeleteSavedViewCommand>
{
    public DeleteSavedViewCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetSavedViewsQueryHandler
    : IRequestHandler<GetSavedViewsQuery, Result<IReadOnlyList<SavedViewDto>>>
{
    private readonly ISavedViewRepository _views;
    private readonly ICurrentUserService _currentUser;

    public GetSavedViewsQueryHandler(ISavedViewRepository views, ICurrentUserService currentUser)
    {
        _views = views;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<SavedViewDto>>> Handle(
        GetSavedViewsQuery request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<IReadOnlyList<SavedViewDto>>(
                AppErrors.Unauthorized("Authentication is required."));
        }

        var views = await _views.GetForUserAsync(_currentUser.UserId.Value, cancellationToken);
        return Result.Success<IReadOnlyList<SavedViewDto>>(
            views.OrderBy(x => x.Name).Select(SavedViewDto.FromEntity).ToList());
    }
}

public sealed class CreateSavedViewCommandHandler
    : IRequestHandler<CreateSavedViewCommand, Result<SavedViewDto>>
{
    private readonly ISavedViewRepository _views;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CreateSavedViewCommandHandler(
        ISavedViewRepository views, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _views = views;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<SavedViewDto>> Handle(
        CreateSavedViewCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.TenantId.HasValue)
        {
            return Result.Failure<SavedViewDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var view = new SavedView
        {
            TenantId = _currentUser.TenantId.Value,
            UserId = _currentUser.UserId.Value,
            Name = request.Name.Trim(),
            FiltersJson = string.IsNullOrWhiteSpace(request.FiltersJson) ? "{}" : request.FiltersJson,
            IsShared = request.IsShared
        };

        await _views.AddAsync(view, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(SavedViewDto.FromEntity(view));
    }
}

public sealed class DeleteSavedViewCommandHandler
    : IRequestHandler<DeleteSavedViewCommand, Result<bool>>
{
    private readonly ISavedViewRepository _views;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public DeleteSavedViewCommandHandler(
        ISavedViewRepository views, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _views = views;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<bool>> Handle(
        DeleteSavedViewCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<bool>(AppErrors.Unauthorized("Authentication is required."));
        }

        var view = await _views.GetByIdAsync(request.Id, cancellationToken);
        if (view is null || view.UserId != _currentUser.UserId.Value)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Saved view", request.Id));
        }

        _views.Remove(view);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
