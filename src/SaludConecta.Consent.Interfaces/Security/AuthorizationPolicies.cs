namespace SaludConecta.Consent.Interfaces.Security;

public static class AuthorizationPolicies
{
    /// <summary>Any end user (PATIENT, PROFESSIONAL or ADMIN); service tokens are excluded.</summary>
    public const string AuthenticatedUser = nameof(AuthenticatedUser);

    public const string Patient = nameof(Patient);

    public const string Professional = nameof(Professional);

    public const string Admin = nameof(Admin);

    public const string ProfessionalOrPatient = nameof(ProfessionalOrPatient);

    /// <summary>Client-credentials token (role SERVICE) for /internal/v1.</summary>
    public const string Service = nameof(Service);
}

/// <summary>Claims of the JWT issued by IAM (contract common to every service).</summary>
public static class ConsentClaimTypes
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string EstablishmentId = "establishmentId";
    public const string PatientId = "patientId";
    public const string SessionId = "sid";
}

public static class Roles
{
    public const string Patient = "PATIENT";
    public const string Professional = "PROFESSIONAL";
    public const string Admin = "ADMIN";
    public const string Service = "SERVICE";
}
