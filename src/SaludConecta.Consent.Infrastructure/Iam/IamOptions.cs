namespace SaludConecta.Consent.Infrastructure.Iam;

/// <summary>Base URLs of the other services (Services__Iam, ...).</summary>
public sealed class ServicesOptions
{
    public const string SectionName = "Services";

    public string Iam { get; set; } = "http://localhost:5101";
}

/// <summary>Client credentials of this service, used to obtain a SERVICE token from IAM.</summary>
public sealed class ServiceClientOptions
{
    public const string SectionName = "ServiceClient";

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;
}
