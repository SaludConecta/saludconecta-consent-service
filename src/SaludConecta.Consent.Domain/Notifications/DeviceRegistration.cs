using SaludConecta.Consent.Domain.Common;

namespace SaludConecta.Consent.Domain.Notifications;

/// <summary>FCM token of a patient's device. A token belongs to one account at a time (last registration wins).</summary>
public sealed class DeviceRegistration
{
    public const int TokenMaxLength = 4096;

    private DeviceRegistration()
    {
    }

    public string Token { get; private set; } = string.Empty;

    public Guid AccountId { get; private set; }

    public Guid PatientId { get; private set; }

    public DateTimeOffset RegisteredAt { get; private set; }

    public static DeviceRegistration Register(string token, Guid accountId, Guid patientId, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > TokenMaxLength)
        {
            throw new DomainValidationException("deviceToken", "El token del dispositivo no es válido.");
        }

        return new DeviceRegistration { Token = token, AccountId = accountId, PatientId = patientId, RegisteredAt = Timestamps.Normalize(now) };
    }

    public void AssignTo(Guid accountId, Guid patientId, DateTimeOffset now)
    {
        AccountId = accountId;
        PatientId = patientId;
        RegisteredAt = Timestamps.Normalize(now);
    }
}

public interface IDeviceRegistrationRepository
{
    Task<DeviceRegistration?> FindAsync(string token, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> ListTokensForPatientAsync(Guid patientId, CancellationToken cancellationToken);

    void Add(DeviceRegistration registration);

    void Remove(DeviceRegistration registration);
}
