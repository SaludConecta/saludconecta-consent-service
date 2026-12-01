using System.Security.Claims;
using SaludConecta.Consent.Application.Exceptions;

namespace SaludConecta.Consent.Interfaces.Security;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetAccountId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ConsentClaimTypes.Subject), out var value)
            ? value
            : throw new AuthenticationFailedException("El token no identifica una cuenta.");

    public static string GetRole(this ClaimsPrincipal user) =>
        user.FindFirstValue(ConsentClaimTypes.Role)
        ?? throw new AuthenticationFailedException("El token no indica un rol.");

    /// <summary>patientId claim (PATIENT tokens only).</summary>
    public static Guid GetPatientId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ConsentClaimTypes.PatientId), out var value)
            ? value
            : throw new ForbiddenException("La cuenta no está asociada a un paciente.");

    /// <summary>establishmentId claim (PROFESSIONAL and ADMIN tokens only).</summary>
    public static Guid GetEstablishmentId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ConsentClaimTypes.EstablishmentId), out var value)
            ? value
            : throw new ForbiddenException("La cuenta no está asociada a un establecimiento.");

    public static Guid? FindEstablishmentId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ConsentClaimTypes.EstablishmentId), out var value) ? value : null;

    public static Guid? FindPatientId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ConsentClaimTypes.PatientId), out var value) ? value : null;
}
