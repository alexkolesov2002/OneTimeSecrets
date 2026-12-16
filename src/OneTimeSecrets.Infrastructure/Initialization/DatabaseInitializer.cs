using System.Net.Sockets;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OneTimeSecrets.Infrastructure.Persistence;

namespace OneTimeSecrets.Infrastructure.Initialization;

/// <summary>
/// Инициализирует базу данных при старте приложения: миграции EF Core, демо-схема, демо-данные и представление <c>People</c>.
/// </summary>
public interface IDatabaseInitializer
{
    /// <summary>
    /// Применяет миграции и выполняет идемпотентные SQL-скрипты инициализации.
    /// </summary>
    /// <param name="ct">Токен отмены.</param>
    Task InitializeAsync(CancellationToken ct = default);
}

/// <summary>
/// Реализация инициализатора базы данных.
/// </summary>
public sealed class DatabaseInitializer : IDatabaseInitializer
{
    private const int MaxMigrationAttempts = 30;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    private readonly SecretDbContext _db;
    private readonly ILogger<DatabaseInitializer> _logger;

    /// <summary>
    /// Создаёт инициализатор.
    /// </summary>
    /// <param name="db">Контекст EF Core.</param>
    /// <param name="logger">Логгер.</param>
    public DatabaseInitializer(SecretDbContext db, ILogger<DatabaseInitializer> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (!_db.Database.IsRelational())
        {
            // InMemory-режим: SQL Server не используется. Секреты, идемпотентность и настройки
            // хранятся в памяти процесса; демо-набор для SQL-эндпоинтов формируется в памяти
            // (см. InMemoryDemoData), SQL-скрипты не выполняются.
            await _db.Database.EnsureCreatedAsync(ct).ConfigureAwait(false);
            _logger.LogInformation(
                "InMemory-режим: SQL Server не используется, данные хранятся в памяти процесса, SQL-скрипты не выполняются.");
            return;
        }

        await MigrateWithRetryAsync(ct).ConfigureAwait(false);

        var sqlDirectory = Path.Combine(AppContext.BaseDirectory, "Sql");
        await ExecuteScriptAsync(Path.Combine(sqlDirectory, "demo", "01_schema.sql"), ct).ConfigureAwait(false);
        await ExecuteScriptAsync(Path.Combine(sqlDirectory, "demo", "02_seed.sql"), ct).ConfigureAwait(false);
        await ExecuteScriptAsync(Path.Combine(sqlDirectory, "task3_people_view.sql"), ct).ConfigureAwait(false);

        _logger.LogInformation("База данных инициализирована: миграции применены, демо-данные и представление People готовы.");
    }

    private async Task MigrateWithRetryAsync(CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _db.Database.MigrateAsync(ct).ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (attempt < MaxMigrationAttempts && IsTransient(ex))
            {
                _logger.LogWarning(
                    ex,
                    "SQL Server недоступен (попытка {Attempt}/{MaxAttempts}); повтор через {DelaySeconds} с.",
                    attempt,
                    MaxMigrationAttempts,
                    RetryDelay.TotalSeconds);
                await Task.Delay(RetryDelay, ct).ConfigureAwait(false);
            }
        }
    }

    private async Task ExecuteScriptAsync(string path, CancellationToken ct)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Не найден SQL-скрипт инициализации: {path}", path);
        }

        var sql = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
        await _db.Database.ExecuteSqlRawAsync(sql, ct).ConfigureAwait(false);
        _logger.LogInformation("Выполнен SQL-скрипт {Script}", Path.GetFileName(path));
    }

    private static bool IsTransient(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException or TimeoutException or SocketException)
            {
                return true;
            }
        }

        return false;
    }
}
