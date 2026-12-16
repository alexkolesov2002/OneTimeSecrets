using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Application.Options;
using OneTimeSecrets.Application.Services;

namespace OneTimeSecrets.Application;

/// <summary>
/// Регистрация сервисов прикладного слоя.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Добавляет сервисы прикладного слоя и валидацию настроек.
    /// </summary>
    /// <param name="services">Коллекция сервисов.</param>
    /// <param name="configuration">Конфигурация приложения.</param>
    /// <returns>Та же коллекция сервисов для цепочки вызовов.</returns>
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<SecretsOptions>()
            .Bind(configuration.GetSection(SecretsOptions.SectionName))
            .Validate(o => o.TtlMinutes is >= 1 and <= 525_600, "Secrets:TtlMinutes должен быть в диапазоне 1..525600.")
            .Validate(o => o.ExpiredRetentionMinutes is >= 0 and <= 525_600, "Secrets:ExpiredRetentionMinutes должен быть в диапазоне 0..525600.")
            .Validate(o => o.MaxFailedAttempts is >= 1 and <= 1000, "Secrets:MaxFailedAttempts должен быть в диапазоне 1..1000.")
            .Validate(o => o.MaxSecretLength is >= 1 and <= 1_048_576, "Secrets:MaxSecretLength должен быть в диапазоне 1..1048576.")
            .Validate(o => o.MaxPassphraseLength is >= 1 and <= 4096, "Secrets:MaxPassphraseLength должен быть в диапазоне 1..4096.")
            .Validate(o => o.MaxIdempotencyKeyLength is >= 1 and <= 1024, "Secrets:MaxIdempotencyKeyLength должен быть в диапазоне 1..1024.")
            .Validate(o => o.CleanupIntervalSeconds is >= 1 and <= 86_400, "Secrets:CleanupIntervalSeconds должен быть в диапазоне 1..86400.")
            .ValidateOnStart();

        services.AddOptions<CryptoOptions>()
            .Bind(configuration.GetSection(CryptoOptions.SectionName))
            .Validate(o => o.Pbkdf2Iterations is >= 1_000 and <= 10_000_000, "Crypto:Pbkdf2Iterations должен быть в диапазоне 1000..10000000.")
            .ValidateOnStart();

        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .Validate(
                o => o.IsInMemory || o.IsSqlServer,
                "Database:Provider должен быть InMemory или SqlServer.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.InMemoryName), "Database:InMemoryName не может быть пустым.")
            .ValidateOnStart();

        services.AddSingleton<InMemoryOperationGate>();
        services.AddScoped<ISecretService, SecretService>();

        return services;
    }
}
