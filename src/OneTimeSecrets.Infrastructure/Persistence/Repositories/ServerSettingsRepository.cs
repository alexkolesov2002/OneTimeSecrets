using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Domain.Entities;

namespace OneTimeSecrets.Infrastructure.Persistence.Repositories;

/// <summary>
/// Хранит и лениво создаёт серверный «перец» для HMAC-отпечатков идемпотентной генерации.
/// </summary>
public sealed class ServerSettingsRepository : IServerSettingsRepository
{
    private const int PepperSize = 32;
    private readonly SecretDbContext _db;

    /// <summary>
    /// Создаёт репозиторий.
    /// </summary>
    /// <param name="db">Контекст EF Core.</param>
    public ServerSettingsRepository(SecretDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<byte[]> GetOrCreatePepperAsync(CancellationToken ct)
    {
        var existing = await _db.ServerSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == 1, ct)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            return existing.IdempotencyPepper;
        }

        var pepper = RandomNumberGenerator.GetBytes(PepperSize);
        _db.ServerSettings.Add(new ServerSetting { Id = 1, IdempotencyPepper = pepper });

        try
        {
            await _db.SaveChangesAsync(ct).ConfigureAwait(false);
            return pepper;
        }
        catch (DbUpdateException ex) when (SqlErrorHelper.IsUniqueViolation(ex))
        {
            // Параллельный запрос успел создать настройку первым — читаем её.
            _db.ChangeTracker.Clear();
            var created = await _db.ServerSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == 1, ct)
                .ConfigureAwait(false);

            if (created is not null)
            {
                return created.IdempotencyPepper;
            }

            throw;
        }
    }

}
