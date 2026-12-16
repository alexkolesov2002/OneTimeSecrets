using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Application.Options;
using OneTimeSecrets.Application.Services;

namespace OneTimeSecrets.Infrastructure.BackgroundServices;

/// <summary>
/// Периодически удаляет истёкшие секреты и записи ключей идемпотентности.
/// </summary>
public sealed class SecretCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly SecretsOptions _options;
    private readonly DatabaseOptions _databaseOptions;
    private readonly InMemoryOperationGate _gate;
    private readonly ILogger<SecretCleanupService> _logger;

    /// <summary>
    /// Создаёт фоновый сервис очистки.
    /// </summary>
    /// <param name="scopeFactory">Фабрика областей видимости для получения scoped-репозиториев.</param>
    /// <param name="timeProvider">Источник времени.</param>
    /// <param name="options">Настройки секретов.</param>
    /// <param name="databaseOptions">Настройки хранилища (InMemory или SQL Server).</param>
    /// <param name="gate">Процессная блокировка для InMemory-режима.</param>
    /// <param name="logger">Логгер.</param>
    public SecretCleanupService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        IOptions<SecretsOptions> options,
        IOptions<DatabaseOptions> databaseOptions,
        InMemoryOperationGate gate,
        ILogger<SecretCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _options = options.Value;
        _databaseOptions = databaseOptions.Value;
        _gate = gate;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.CleanupEnabled)
        {
            _logger.LogInformation("Фоновая очистка истёкших секретов отключена настройками.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.CleanupIntervalSeconds), _timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                var gateAcquired = false;
                try
                {
                    if (_databaseOptions.IsInMemory)
                    {
                        await _gate.Semaphore.WaitAsync(stoppingToken).ConfigureAwait(false);
                        gateAcquired = true;
                    }

                    using var scope = _scopeFactory.CreateScope();
                    var secrets = scope.ServiceProvider.GetRequiredService<ISecretRepository>();
                    var idempotency = scope.ServiceProvider.GetRequiredService<IIdempotencyRepository>();

                    var now = _timeProvider.GetUtcNow();

                    var cutoff = now.AddMinutes(-_options.ExpiredRetentionMinutes);
                    var removedSecrets = await secrets.DeleteExpiredAsync(cutoff, stoppingToken).ConfigureAwait(false);
                    var removedIdempotency = await idempotency.DeleteExpiredAsync(cutoff, stoppingToken).ConfigureAwait(false);

                    if (removedSecrets > 0 || removedIdempotency > 0)
                    {
                        _logger.LogInformation(
                            "Очистка истёкших записей: секретов — {Secrets}, ключей идемпотентности — {Idempotency}.",
                            removedSecrets,
                            removedIdempotency);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Ошибка фоновой очистки истёкших секретов.");
                }
                finally
                {
                    if (gateAcquired)
                    {
                        _gate.Semaphore.Release();
                    }
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
