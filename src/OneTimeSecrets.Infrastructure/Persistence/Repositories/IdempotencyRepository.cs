using Microsoft.EntityFrameworkCore;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Application.Exceptions;
using OneTimeSecrets.Domain.Entities;

namespace OneTimeSecrets.Infrastructure.Persistence.Repositories;

/// <summary>
/// Репозиторий записей ключей идемпотентности.
/// </summary>
public sealed class IdempotencyRepository : IIdempotencyRepository
{
    private readonly SecretDbContext _db;

    /// <summary>
    /// Создаёт репозиторий.
    /// </summary>
    /// <param name="db">Контекст EF Core.</param>
    public IdempotencyRepository(SecretDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<IdempotencyRecord?> FindAsync(string keyHash, CancellationToken ct)
    {
        return await _db.IdempotencyRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.KeyHash == keyHash, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IdempotencyRecord?> FindTrackedAsync(string keyHash, CancellationToken ct)
    {
        return await _db.IdempotencyRecords
            .FirstOrDefaultAsync(r => r.KeyHash == keyHash, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task AddAsync(IdempotencyRecord record, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(record);
        _db.IdempotencyRecords.Add(record);
        await SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (SqlErrorHelper.IsUniqueViolation(ex))
        {
            throw new DuplicateKeyException("Нарушение уникальности записи ключа идемпотентности.", ex);
        }
    }

    /// <inheritdoc />
    public async Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (!_db.Database.IsRelational())
        {
            var expired = await _db.IdempotencyRecords
                .Where(r => r.ExpiresAt <= now)
                .ToListAsync(ct)
                .ConfigureAwait(false);

            if (expired.Count == 0)
            {
                return 0;
            }

            _db.IdempotencyRecords.RemoveRange(expired);
            await _db.SaveChangesAsync(ct).ConfigureAwait(false);
            return expired.Count;
        }

        return await _db.IdempotencyRecords
            .Where(r => r.ExpiresAt <= now)
            .ExecuteDeleteAsync(ct)
            .ConfigureAwait(false);
    }

}
