using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SaludConecta.Consent.Domain.Notifications;

namespace SaludConecta.Consent.Infrastructure.Persistence.Repositories;

internal sealed class NotificationRepository(ConsentDbContext dbContext) : INotificationRepository
{
    public void Add(Notification notification) => dbContext.Notifications.Add(notification);

    public Task<Notification?> FindForAsync(Guid notificationId, IReadOnlyCollection<Recipient> recipients, CancellationToken cancellationToken) =>
        dbContext.Notifications
            .Where(notification => notification.Id == notificationId)
            .Where(AddressedTo(recipients))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<(IReadOnlyList<Notification> Items, int Total)> ListForAsync(
        IReadOnlyCollection<Recipient> recipients,
        bool? unread,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Notifications.AsNoTracking().Where(AddressedTo(recipients));
        if (unread is { } onlyUnread)
        {
            query = onlyUnread ? query.Where(n => n.ReadAt == null) : query.Where(n => n.ReadAt != null);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(notification => notification.CreatedAt)
            .ThenByDescending(notification => notification.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<int> CountUnreadAsync(IReadOnlyCollection<Recipient> recipients, CancellationToken cancellationToken) =>
        dbContext.Notifications.Where(AddressedTo(recipients)).CountAsync(notification => notification.ReadAt == null, cancellationToken);

    /// <summary>(kind = k1 AND id = i1) OR (kind = k2 AND id = i2) ...; no recipient matches nothing.</summary>
    private static Expression<Func<Notification, bool>> AddressedTo(IReadOnlyCollection<Recipient> recipients)
    {
        var parameter = Expression.Parameter(typeof(Notification), "notification");
        Expression body = Expression.Constant(false);
        foreach (var recipient in recipients)
        {
            var kind = Expression.Equal(
                Expression.Property(parameter, nameof(Notification.RecipientKind)),
                Expression.Constant(recipient.Kind));
            var id = Expression.Equal(
                Expression.Property(parameter, nameof(Notification.RecipientId)),
                Expression.Constant(recipient.Id));
            body = Expression.OrElse(body, Expression.AndAlso(kind, id));
        }

        return Expression.Lambda<Func<Notification, bool>>(body, parameter);
    }
}

internal sealed class DeviceRegistrationRepository(ConsentDbContext dbContext) : IDeviceRegistrationRepository
{
    public Task<DeviceRegistration?> FindAsync(string token, CancellationToken cancellationToken) =>
        dbContext.DeviceRegistrations.FirstOrDefaultAsync(registration => registration.Token == token, cancellationToken);

    public async Task<IReadOnlyList<string>> ListTokensForPatientAsync(Guid patientId, CancellationToken cancellationToken) =>
        await dbContext.DeviceRegistrations
            .AsNoTracking()
            .Where(registration => registration.PatientId == patientId)
            .Select(registration => registration.Token)
            .ToListAsync(cancellationToken);

    public void Add(DeviceRegistration registration) => dbContext.DeviceRegistrations.Add(registration);

    public void Remove(DeviceRegistration registration) => dbContext.DeviceRegistrations.Remove(registration);
}
