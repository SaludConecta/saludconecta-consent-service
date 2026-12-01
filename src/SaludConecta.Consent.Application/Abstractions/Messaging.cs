namespace SaludConecta.Consent.Application.Abstractions;

/// <summary>Use case that changes state.</summary>
public interface ICommandHandler<in TCommand, TResult>
{
    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

/// <summary>Use case that only reads state.</summary>
public interface IQueryHandler<in TQuery, TResult>
{
    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken);
}

/// <summary>Result of a command that returns nothing.</summary>
public readonly record struct Unit
{
    public static readonly Unit Value = default;
}
