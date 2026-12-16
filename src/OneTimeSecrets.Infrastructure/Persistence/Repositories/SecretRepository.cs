using Microsoft.EntityFrameworkCore;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Application.Exceptions;
using OneTimeSecrets.Domain.Entities;

namespace OneTimeSecrets.Infrastructure.Persistence.Repositories;

/// <summary>
/// Репозиторий одноразовых секретов на EF Core.
/// </summary>
public sealed class SecretRepository : ISecretRepository
{
    private readonly SecretDbContext _db;

    /// <summary>
    /// Создаёт репозиторий.
    /// </summary>
    /// <param name="db">Контекст EF Core.</param>
    public SecretRepository(SecretDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<Secret?> FindByKeyHashAsync(string keyHash, CancellationToken ct)
    {
        return await _db.Secrets
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.KeyHash == keyHash, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Secret?> FindTrackedByKeyHashAsync(string keyHash, CancellationToken ct)
    {
        return await _db.Secrets
            .FirstOrDefaultAsync(s => s.KeyHash == keyHash, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task AddAsync(Secret secret, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(secret);
        _db.Secrets.Add(secret);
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
            throw new DuplicateKeyException("Нарушение уникальности записи секрета.", ex);
        }
    }

    /// <inheritdoc />
    public async Task<bool> TryConsumeAsync(
        string keyHash,
        DateTimeOffset consumedAt,
        string? idempotencyKeyHash,
        CancellationToken ct)
    {
        if (!_db.Database.IsRelational())
        {
            // InMemory-провайдер не поддерживает ExecuteUpdate: читаем отслеживаемую сущность
            // и меняем состояние. В InMemory-режиме операции с секретами сериализуются
            // процессной блокировкой в SecretService (см. InMemoryOperationGate).
            var secret = await _db.Secrets
                .FirstOrDefaultAsync(s => s.KeyHash == keyHash, ct)
                .ConfigureAwait(false);

            if (secret is null || secret.State != SecretState.Active || secret.ExpiresAt <= consumedAt)
            {
                return false;
            }

            secret.State = SecretState.Consumed;
            secret.ConsumedAt = consumedAt;
            secret.ConsumedWithIdempotencyKeyHash = idempotencyKeyHash;
            await _db.SaveChangesAsync(ct).ConfigureAwait(false);
            return true;
        }

        // Один атомарный UPDATE: из параллельных запросов состояние Active -> Consumed
        // переведёт ровно один, остальные получат 0 затронутых строк.
        var affected = await _db.Secrets
            .Where(s => s.KeyHash == keyHash && s.State == SecretState.Active && s.ExpiresAt > consumedAt)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(s => s.State, SecretState.Consumed)
                    .SetProperty(s => s.ConsumedAt, consumedAt)
                    .SetProperty(s => s.ConsumedWithIdempotencyKeyHash, idempotencyKeyHash),
                ct)
            .ConfigureAwait(false);

        return affected == 1;
    }

    /// <inheritdoc />
    public async Task<bool> RegisterFailedAttemptAsync(string keyHash, int maxAttempts, CancellationToken ct)
    {
        if (!_db.Database.IsRelational())
        {
            var secret = await _db.Secrets
                .FirstOrDefaultAsync(s => s.KeyHash == keyHash, ct)
                .ConfigureAwait(false);

            if (secret is null || secret.State != SecretState.Active)
            {
                return false;
            }

            secret.FailedAttempts++;
            if (secret.FailedAttempts >= maxAttempts)
            {
                secret.State = SecretState.Burned;
            }

            await _db.SaveChangesAsync(ct).ConfigureAwait(false);
            return true;
        }

        // Атомарно увеличиваем счётчик ошибок, затем при достижении лимита «сжигаем» секрет.
        // Используем ExecuteUpdate, чтобы параметры соответствовали типам колонок (varchar для KeyHash).
        var incremented = await _db.Secrets
            .Where(s => s.KeyHash == keyHash && s.State == SecretState.Active)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(s => s.FailedAttempts, s => s.FailedAttempts + 1),
                ct)
            .ConfigureAwait(false);

        if (incremented == 0)
        {
            return false;
        }

        await _db.Secrets
            .Where(s => s.KeyHash == keyHash && s.State == SecretState.Active && s.FailedAttempts >= maxAttempts)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(s => s.State, SecretState.Burned),
                ct)
            .ConfigureAwait(false);

        return true;
    }

    /// <inheritdoc />
    public async Task<int> DeleteExpiredAsync(DateTimeOffset cutoff, CancellationToken ct)
    {
        if (!_db.Database.IsRelational())
        {
            var expired = await _db.Secrets
                .Where(s => s.ExpiresAt <= cutoff)
                .ToListAsync(ct)
                .ConfigureAwait(false);

            if (expired.Count == 0)
            {
                return 0;
            }

            _db.Secrets.RemoveRange(expired);
            await _db.SaveChangesAsync(ct).ConfigureAwait(false);
            return expired.Count;
        }

        return await _db.Secrets
            .Where(s => s.ExpiresAt <= cutoff)
            .ExecuteDeleteAsync(ct)
            .ConfigureAwait(false);
    }

}
