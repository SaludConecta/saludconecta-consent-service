namespace SaludConecta.Consent.Application.Common;

/// <summary>A page of results. <see cref="Page"/> is 1-based (same convention as IAM).</summary>
public sealed record PageView<T>(IReadOnlyList<T> Items, int Page, int Size, int Total);

/// <summary>Validated paging parameters.</summary>
public readonly record struct PageRequest(int Page, int Size)
{
    public const int DefaultSize = 20;
    public const int MaxSize = 100;

    public int Skip => (Page - 1) * Size;

    internal static PageRequest From(int? page, int? size, ValidationCollector errors)
    {
        var resolvedPage = page ?? 1;
        var resolvedSize = size ?? DefaultSize;
        if (resolvedPage < 1)
        {
            errors.Add("page", "La página empieza en 1.");
        }

        if (resolvedSize is < 1 or > MaxSize)
        {
            errors.Add("size", $"El tamaño de página debe estar entre 1 y {MaxSize}.");
        }

        return new PageRequest(Math.Max(resolvedPage, 1), Math.Clamp(resolvedSize, 1, MaxSize));
    }
}
