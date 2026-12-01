using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Domain.Common;

namespace SaludConecta.Consent.Application.Common;

/// <summary>Gathers every field error of a request so the user sees them all at once.</summary>
internal sealed class ValidationCollector
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    public bool HasErrors => _errors.Count > 0;

    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var messages))
        {
            messages = [];
            _errors[field] = messages;
        }

        messages.Add(message);
    }

    /// <summary>Parses an optional enum filter; records an error when the value is not a member name.</summary>
    public TEnum? OptionalEnum<TEnum>(string? value, string field, string message)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (EnumName.TryParse<TEnum>(value, out var parsed))
        {
            return parsed;
        }

        Add(field, message);
        return null;
    }

    public void ThrowIfAny()
    {
        if (_errors.Count > 0)
        {
            throw new RequestValidationException(_errors.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray()));
        }
    }
}
