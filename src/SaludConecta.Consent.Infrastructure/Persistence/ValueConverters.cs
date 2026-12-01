using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Infrastructure.Persistence;

internal static class ValueConverters
{
    /// <summary>Scope ↔ "ALLERGIES,MEDICATIONS".</summary>
    public static readonly ValueConverter<Scope, string> Scope = new(scope => scope.ToString(), value => Domain.Shared.Scope.Parse(value));

    /// <summary>Same as <see cref="Scope"/> for nullable columns (EF never passes null to a converter).</summary>
    public static readonly ValueConverter<Scope?, string> OptionalScope = new(scope => scope!.ToString(), value => Domain.Shared.Scope.Parse(value));

    public static readonly ValueComparer<Scope?> OptionalScopeComparer = new(
        (left, right) => Equals(left, right),
        scope => scope == null ? 0 : scope.GetHashCode(),
        scope => scope);

    public static readonly ValueComparer<Scope> ScopeComparer = new(
        (left, right) => Equals(left, right),
        scope => scope.GetHashCode(),
        scope => scope);

    public static readonly ValueConverter<AccessJustification, string> Justification =
        new(justification => justification.Value, value => AccessJustification.FromStorage(value));
}
