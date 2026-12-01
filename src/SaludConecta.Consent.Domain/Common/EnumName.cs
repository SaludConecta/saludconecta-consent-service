namespace SaludConecta.Consent.Domain.Common;

/// <summary>Strict enum parsing: only exact member names are accepted (no numbers, no case folding).</summary>
public static class EnumName
{
    public static bool TryParse<TEnum>(string? value, out TEnum result)
        where TEnum : struct, Enum
    {
        result = default;
        return !string.IsNullOrEmpty(value)
               && Enum.GetNames<TEnum>().Contains(value, StringComparer.Ordinal)
               && Enum.TryParse(value, ignoreCase: false, out result);
    }
}
