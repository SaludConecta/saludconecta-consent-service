using SaludConecta.Consent.Domain.Common;

namespace SaludConecta.Consent.Domain.AccessRequests;

/// <summary>Clinical justification of an access request (mandatory, US007 E02). Never logged nor published.</summary>
public sealed record AccessJustification
{
    public const int MinLength = 10;
    public const int MaxLength = 500;

    private AccessJustification(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static AccessJustification Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainValidationException("justification", "La justificación clínica es obligatoria.");
        }

        if (trimmed.Length < MinLength)
        {
            throw new DomainValidationException("justification", $"La justificación clínica debe tener al menos {MinLength} caracteres.");
        }

        if (trimmed.Length > MaxLength)
        {
            throw new DomainValidationException("justification", $"La justificación clínica admite como máximo {MaxLength} caracteres.");
        }

        return new AccessJustification(trimmed);
    }

    public static AccessJustification FromStorage(string value) => new(value);
}

/// <summary>Requested validity in hours: 1 to 720 (30 days).</summary>
public static class ValidityHours
{
    public const int Min = 1;
    public const int Max = 720;

    public static int Validate(int? hours, string field = "validityHours")
    {
        if (hours is null)
        {
            throw new DomainValidationException(field, "Indique la vigencia solicitada en horas.");
        }

        if (hours is < Min or > Max)
        {
            throw new DomainValidationException(field, $"La vigencia debe estar entre {Min} y {Max} horas.");
        }

        return hours.Value;
    }
}
