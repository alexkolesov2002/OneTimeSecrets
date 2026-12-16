using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace OneTimeSecrets.Tests.Integration;

/// <summary>
/// Фабрика тестового приложения: подменяет строку подключения, ускоряет PBKDF2 и настраивает rate limiting.
/// </summary>
public sealed class TestApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly TimeProvider? _timeProvider;
    private readonly bool _rateLimitingEnabled;
    private readonly int _permitLimit;
    private readonly ILoggerProvider? _loggerProvider;

    /// <summary>
    /// Создаёт фабрику.
    /// </summary>
    /// <param name="connectionString">Строка подключения к тестовой базе.</param>
    /// <param name="timeProvider">Необязательный управляемый источник времени.</param>
    /// <param name="rateLimitingEnabled">Включить ли ограничение частоты запросов.</param>
    /// <param name="permitLimit">Лимит запросов в окне (если rate limiting включён).</param>
    /// <param name="loggerProvider">Необязательный перехватчик логов для проверки утечек.</param>
    public TestApiFactory(
        string connectionString,
        TimeProvider? timeProvider = null,
        bool rateLimitingEnabled = false,
        int permitLimit = 1000,
        ILoggerProvider? loggerProvider = null)
    {
        _connectionString = connectionString;
        _timeProvider = timeProvider;
        _rateLimitingEnabled = rateLimitingEnabled;
        _permitLimit = permitLimit;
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
                ["Database:Provider"] = "SqlServer",
                ["ConnectionStrings:Default"] = _connectionString,
                ["Crypto:Pbkdf2Iterations"] = "1000",
                ["Secrets:TtlMinutes"] = "1440",
                ["Secrets:ExpiredRetentionMinutes"] = "1440",
                ["Secrets:MaxFailedAttempts"] = "10",
                ["Secrets:CleanupEnabled"] = "false",
                ["RateLimiting:Enabled"] = _rateLimitingEnabled ? "true" : "false",
                ["RateLimiting:PermitLimit"] = _permitLimit.ToString(CultureInfo.InvariantCulture),
                ["RateLimiting:WindowSeconds"] = "60",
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
