using System.Security.Claims;
using SaludConecta.Consent.Domain.Notifications;

namespace SaludConecta.Consent.Interfaces.Security;

public static class NotificationRecipients
{
    /// <summary>
    /// Every inbox the token gives access to: the account itself, plus the patient (PATIENT) or the
    /// establishment's administrators (ADMIN).
    /// </summary>
    public static IReadOnlyCollection<Recipient> GetNotificationRecipients(this ClaimsPrincipal user)
    {
        var recipients = new List<Recipient> { Recipient.Account(user.GetAccountId()) };
        var role = user.GetRole();
        if (role == Roles.Patient && user.FindPatientId() is { } patientId)
        {
            recipients.Add(Recipient.Patient(patientId));
        }
        else if (role == Roles.Admin && user.FindEstablishmentId() is { } establishmentId)
        {
            recipients.Add(Recipient.EstablishmentAdmins(establishmentId));
        }

        return recipients;
    }
}
