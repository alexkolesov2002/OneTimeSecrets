using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace OneTimeSecrets.Tests.Support;

/// <summary>
/// Фабрика тестового приложения в режиме InMemory (без SQL Server): у каждого экземпляра
/// своё изолированное in-memory хранилище.
/// </summary>
public sealed class InMemoryApiFactory : WebApplicationFactory<Program>
{
    private readonly TimeProvider? _timeProvider;
    private readonly ILoggerProvider? _loggerProvider;
    private readonly string _databaseName = "OneTimeSecretsTests-" + Guid.NewGuid().ToString("N");

    /// <summary>
    /// Создаёт фабрику в режиме InMemory.
    /// </summary>
    /// <param name="timeProvider">Необязательный управляемый источник времени.</param>
    /// <param name="loggerProvider">Необязательный перехватчик логов для проверки утечек.</param>
    public InMemoryApiFactory(TimeProvider? timeProvider = null, ILoggerProvider? loggerProvider = null)
    {
        _timeProvider = timeProvider;
        _loggerProvider = loggerProvider;
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["Database:Provider"] = "InMemory",
                ["Database:InMemoryName"] = _databaseName,
                ["Crypto:Pbkdf2Iterations"] = "1000",
                ["Secrets:TtlMinutes"] = "1440",
                ["Secrets:ExpiredRetentionMinutes"] = "1440",
                ["Secrets:MaxFailedAttempts"] = "10",
                ["Secrets:CleanupEnabled"] = "false",
                ["RateLimiting:Enabled"] = "false",
                ["Logging:LogLevel:Default"] = _loggerProvider is null ? "Warning" : "Debug",
                ["Logging:LogLevel:Microsoft.AspNetCore"] = "Warning",
                ["Logging:LogLevel:Microsoft.EntityFrameworkCore"] = "Warning",
            };

            configuration.AddInMemoryCollection(settings);
        });

        builder.ConfigureServices(services =>
        {
            if (_timeProvider is not null)
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(_timeProvider);
            }
        });

        if (_loggerProvider is not null)
        {
            builder.ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.SetMinimumLevel(LogLevel.Debug);
                logging.AddProvider(_loggerProvider);
            });
        }
    }
}
