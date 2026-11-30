using AssetTagBD.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace AssetTagBD.Infrastructure.Persistence;

internal sealed class WorkTransaction : IWorkTransaction
{
    private readonly IDbContextTransaction _transaction;
    private readonly Action? _onDispose;
    private readonly bool _disposeUnderlying;

    public WorkTransaction(IDbContextTransaction transaction, bool isOwner, Action? onDispose = null)
    {
        _transaction = transaction;
        IsOwner = isOwner;
        _onDispose = onDispose;
        _disposeUnderlying = isOwner;
    }

    public bool IsOwner { get; }

    internal IDbContextTransaction Transaction => _transaction;

    public Task CommitAsync(CancellationToken cancellationToken = default) =>
        _transaction.CommitAsync(cancellationToken);

    public Task RollbackAsync(CancellationToken cancellationToken = default) =>
        _transaction.RollbackAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (_disposeUnderlying)
        {
            await _transaction.DisposeAsync();
        }
        _onDispose?.Invoke();
    }
}
