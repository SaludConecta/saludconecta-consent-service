using SaludConecta.Consent.Domain.Common;

namespace SaludConecta.Consent.Domain.Shared;

/// <summary>Non-empty set of clinical categories, kept in the enum order so it compares and hashes deterministically.</summary>
public sealed class Scope : IEquatable<Scope>
{
    private Scope(IReadOnlyList<ClinicalCategory> categories)
    {
        Categories = categories;
    }

    public IReadOnlyList<ClinicalCategory> Categories { get; }

    public static Scope Of(IEnumerable<ClinicalCategory> categories, string field = "scope")
    {
        var distinct = categories.Distinct().Order().ToList();
        if (distinct.Count == 0)
        {
            throw new DomainValidationException(field, "Seleccione al menos una categoría de información.");
        }

        return new Scope(distinct);
    }

    public static Scope Of(params ClinicalCategory[] categories) => Of(categories.AsEnumerable());

    /// <summary>Parses "ALLERGIES,MEDICATIONS" as stored in the database.</summary>
    public static Scope Parse(string value) =>
        Of(value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<ClinicalCategory>));

    public bool Contains(ClinicalCategory category) => Categories.Contains(category);

    public bool IsSubsetOf(Scope other) => Categories.All(other.Contains);

    public IReadOnlyList<string> ToNames() => Categories.Select(category => category.ToString()).ToList();

    public override string ToString() => string.Join(',', Categories);

    public bool Equals(Scope? other) => other is not null && Categories.SequenceEqual(other.Categories);

    public override bool Equals(object? obj) => Equals(obj as Scope);

    public override int GetHashCode() => ToString().GetHashCode(StringComparison.Ordinal);
}
