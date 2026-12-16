using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Application.Options;
using OneTimeSecrets.Infrastructure.BackgroundServices;
using OneTimeSecrets.Infrastructure.Initialization;
using OneTimeSecrets.Infrastructure.Persistence;
using OneTimeSecrets.Infrastructure.Persistence.Repositories;
using OneTimeSecrets.Infrastructure.Security;
using OneTimeSecrets.Infrastructure.Services;

namespace OneTimeSecrets.Infrastructure;

/// <summary>
/// Регистрация сервисов инфраструктурного слоя.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Добавляет EF Core (SQL Server или InMemory), репозитории, криптографию, инициализатор БД и фоновую очистку.
    /// </summary>
    /// <param name="services">Коллекция сервисов.</param>
    /// <param name="configuration">Конфигурация приложения.</param>
    /// <returns>Та же коллекция сервисов для цепочки вызовов.</returns>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<SecretDbContext>((serviceProvider, options) =>
        {
            // Провайдер и строку подключения читаем из DI в момент создания контекста, а не на этапе
            // регистрации сервисов: так учитывается и конфигурация, добавленная хостом позже
            // (например, переопределения в интеграционных тестах через WebApplicationFactory).
            var databaseOptions = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;

            if (databaseOptions.IsSqlServer)
            {
                var configuration = serviceProvider.GetRequiredService<IConfiguration>();
                var connectionString = configuration.GetConnectionString("Default");
                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    throw new InvalidOperationException(
                        "Не задана строка подключения ConnectionStrings:Default. Укажите её в appsettings.json или через переменную окружения ConnectionStrings__Default.");
                }

                options.UseSqlServer(
                    connectionString,
                    sql => sql.MigrationsAssembly(typeof(SecretDbContext).Assembly.FullName));
            }
            else
            {
                // Режим без SQL Server: данные (секреты, идемпотентность, настройки) живут в памяти процесса.
                options.UseInMemoryDatabase(databaseOptions.InMemoryName);
            }
        });

        services.AddScoped<ISecretRepository, SecretRepository>();
        services.AddScoped<IIdempotencyRepository, IdempotencyRepository>();
        services.AddScoped<IServerSettingsRepository, ServerSettingsRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ISqlDemoService, SqlDemoService>();
        services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();

        services.AddSingleton<ISecretCipher, SecretCipher>();
        services.AddSingleton<ISecretKeyFactory, SecretKeyFactory>();

        services.AddHostedService<SecretCleanupService>();

        return services;
    }
}
