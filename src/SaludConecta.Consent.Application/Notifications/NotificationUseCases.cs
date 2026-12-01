using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Notifications;

namespace SaludConecta.Consent.Application.Notifications;

public sealed record NotificationLinkView(string Kind, Guid Id);

/// <summary>OpenAPI Notification.</summary>
public sealed record NotificationView(
    Guid NotificationId,
    NotificationType Type,
    string Title,
    string Message,
    DateTimeOffset CreatedAt,
    bool Read,
    NotificationLinkView? Link)
{
    public static NotificationView From(Notification notification) => new(
        notification.Id,
        notification.Type,
        notification.Title,
        notification.Message,
        notification.CreatedAt,
        notification.IsRead,
        notification.LinkKind is not null && notification.LinkId is { } id ? new NotificationLinkView(notification.LinkKind, id) : null);
}

/// <summary>GET /notifications: the inbox of the caller (every recipient the token identifies).</summary>
public sealed record ListNotificationsQuery(IReadOnlyCollection<Recipient> Recipients, bool? Unread, int? Page, int? Size);

public sealed class ListNotificationsQueryHandler(INotificationRepository notifications)
    : IQueryHandler<ListNotificationsQuery, PageView<NotificationView>>
{
    public async Task<PageView<NotificationView>> HandleAsync(ListNotificationsQuery query, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        var page = PageRequest.From(query.Page, query.Size, errors);
        errors.ThrowIfAny();

        var (items, total) = await notifications.ListForAsync(query.Recipients, query.Unread, page.Skip, page.Size, cancellationToken);
        return new PageView<NotificationView>(items.Select(NotificationView.From).ToList(), page.Page, page.Size, total);
    }
}

public sealed record GetUnreadCountQuery(IReadOnlyCollection<Recipient> Recipients);

public sealed class GetUnreadCountQueryHandler(INotificationRepository notifications) : IQueryHandler<GetUnreadCountQuery, int>
{
    public Task<int> HandleAsync(GetUnreadCountQuery query, CancellationToken cancellationToken) =>
        notifications.CountUnreadAsync(query.Recipients, cancellationToken);
}

/// <summary>Another user's notification is reported as not found (404), not as forbidden.</summary>
public sealed record MarkNotificationReadCommand(IReadOnlyCollection<Recipient> Recipients, Guid NotificationId);

public sealed class MarkNotificationReadCommandHandler(
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<MarkNotificationReadCommand, Unit>
{
    public async Task<Unit> HandleAsync(MarkNotificationReadCommand command, CancellationToken cancellationToken)
    {
        var notification = await notifications.FindForAsync(command.NotificationId, command.Recipients, cancellationToken)
                           ?? throw new NotFoundException("La notificación no existe.");
        if (!notification.IsRead)
        {
            notification.MarkRead(timeProvider.GetUtcNow());
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}

/// <summary>PUT /me/devices/{deviceToken}: idempotent; a token already registered moves to this account.</summary>
public sealed record RegisterDeviceCommand(Guid AccountId, Guid PatientId, string DeviceToken);

public sealed class RegisterDeviceCommandHandler(
    IDeviceRegistrationRepository devices,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RegisterDeviceCommand, Unit>
{
    public async Task<Unit> HandleAsync(RegisterDeviceCommand command, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var existing = await devices.FindAsync(command.DeviceToken, cancellationToken);
        if (existing is null)
        {
            try
            {
                devices.Add(DeviceRegistration.Register(command.DeviceToken, command.AccountId, command.PatientId, now));
            }
            catch (DomainValidationException exception)
            {
                throw new RequestValidationException(exception.Field, exception.Message);
            }
        }
        else
        {
            existing.AssignTo(command.AccountId, command.PatientId, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>DELETE /me/devices/{deviceToken} (logout): idempotent; tokens of other accounts are left untouched.</summary>
public sealed record RemoveDeviceCommand(Guid AccountId, string DeviceToken);

public sealed class RemoveDeviceCommandHandler(IDeviceRegistrationRepository devices, IUnitOfWork unitOfWork)
    : ICommandHandler<RemoveDeviceCommand, Unit>
{
    public async Task<Unit> HandleAsync(RemoveDeviceCommand command, CancellationToken cancellationToken)
    {
        var existing = await devices.FindAsync(command.DeviceToken, cancellationToken);
        if (existing is not null && existing.AccountId == command.AccountId)
        {
            devices.Remove(existing);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}
