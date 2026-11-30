using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Notifications;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Notifications;

public sealed record GetNotificationsQuery(
    int PageNumber = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<NotificationDto>>>;

public sealed record GetUnreadNotificationCountQuery() : IRequest<Result<UnreadCountDto>>;

public sealed record MarkNotificationReadCommand(Guid Id) : IRequest<Result<bool>>;

public sealed record MarkAllNotificationsReadCommand() : IRequest<Result<int>>;

public sealed class GetNotificationsQueryValidator : AbstractValidator<GetNotificationsQuery>
{
    public GetNotificationsQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class MarkNotificationReadCommandValidator : AbstractValidator<MarkNotificationReadCommand>
{
    public MarkNotificationReadCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public static class NotificationDtoFactory
{
    public static NotificationDto FromEntity(Domain.Entities.Notification notification) => new(
        notification.Id, notification.UserId, notification.Title, notification.Body,
        notification.Type, notification.IsRead, notification.CreatedAt,
        notification.EntityType, notification.EntityId);
}

public sealed class GetNotificationsQueryHandler
    : IRequestHandler<GetNotificationsQuery, Result<PagedResult<NotificationDto>>>
{
    private readonly INotificationRepository _notifications;
    private readonly ICurrentUserService _currentUser;

    public GetNotificationsQueryHandler(
        INotificationRepository notifications, ICurrentUserService currentUser)
    {
        _notifications = notifications;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<NotificationDto>>> Handle(
        GetNotificationsQuery request, CancellationToken cancellationToken)
    {
        var page = await _notifications.SearchAsync(
            _currentUser.UserId, request.PageNumber, request.PageSize, cancellationToken);
        var dtos = page.Items.Select(NotificationDtoFactory.FromEntity).ToList();
        return Result.Success(PagedResult<NotificationDto>.Create(
            dtos, page.PageNumber, page.PageSize, page.TotalCount));
    }
}

public sealed class GetUnreadNotificationCountQueryHandler
    : IRequestHandler<GetUnreadNotificationCountQuery, Result<UnreadCountDto>>
{
    private readonly INotificationRepository _notifications;
    private readonly ICurrentUserService _currentUser;

    public GetUnreadNotificationCountQueryHandler(
        INotificationRepository notifications, ICurrentUserService currentUser)
    {
        _notifications = notifications;
        _currentUser = currentUser;
    }

    public async Task<Result<UnreadCountDto>> Handle(
        GetUnreadNotificationCountQuery request, CancellationToken cancellationToken)
    {
        var count = await _notifications.CountUnreadAsync(_currentUser.UserId, cancellationToken);
        return Result.Success(new UnreadCountDto(count, count));
    }
}

public sealed class MarkNotificationReadCommandHandler
    : IRequestHandler<MarkNotificationReadCommand, Result<bool>>
{
    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public MarkNotificationReadCommandHandler(
        INotificationRepository notifications, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _notifications = notifications;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<bool>> Handle(
        MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        var marked = await _notifications.TryMarkReadAsync(
            request.Id, _currentUser.UserId, cancellationToken);
        if (!marked)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Notification", request.Id));
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}

public sealed class MarkAllNotificationsReadCommandHandler
    : IRequestHandler<MarkAllNotificationsReadCommand, Result<int>>
{
    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public MarkAllNotificationsReadCommandHandler(
        INotificationRepository notifications, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _notifications = notifications;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<int>> Handle(
        MarkAllNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        var count = await _notifications.MarkAllReadAsync(_currentUser.UserId, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(count);
    }
}
