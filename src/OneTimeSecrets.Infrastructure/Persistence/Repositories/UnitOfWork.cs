using Microsoft.EntityFrameworkCore;
using OneTimeSecrets.Application.Abstractions;

namespace OneTimeSecrets.Infrastructure.Persistence.Repositories;

/// <summary>
/// Координатор транзакций EF Core.
/// </summary>
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly SecretDbContext _db;

    /// <summary>
    /// Создаёт координатор транзакций.
    /// </summary>
    /// <param name="db">Контекст EF Core.</param>
    public UnitOfWork(SecretDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(operation);

        if (_db.Database.CurrentTransaction is not null)
        {
            return await operation(ct).ConfigureAwait(false);
        }

        if (!_db.Database.IsRelational())
        {
            // InMemory-провайдер не поддерживает транзакции. В этом режиме операции с секретами
            // сериализуются процессной блокировкой в SecretService (InMemoryOperationGate),
            // поэтому дополнительная транзакция не требуется.
            return await operation(ct).ConfigureAwait(false);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            var result = await operation(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }
}
