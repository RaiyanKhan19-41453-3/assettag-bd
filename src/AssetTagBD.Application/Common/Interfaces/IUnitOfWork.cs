namespace AssetTagBD.Application.Common.Interfaces;

/// <summary>A database transaction without leaking EF Core types into Application.</summary>
public interface IWorkTransaction : IAsyncDisposable
{
    /// <summary>False when a pipeline behavior already owns the transaction.
    /// Non-owners must not commit or roll back — the owner does it once.</summary>
    bool IsOwner { get; }

    Task CommitAsync(CancellationToken cancellationToken = default);

    Task RollbackAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Unit of Work abstraction. Repositories and this service share the same
/// scoped DbContext, so SaveChangesAsync commits all tracked modifications.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    IWorkTransaction? CurrentTransaction { get; }

    Task<IWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
