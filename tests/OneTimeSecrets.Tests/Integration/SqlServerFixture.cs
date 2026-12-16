using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace OneTimeSecrets.Tests.Integration;

/// <summary>
/// Поднимает один контейнер SQL Server 2022 на весь прогон интеграционных тестов (через Testcontainers).
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithPassword("YourStrong!Passw0rd")
        .Build();

    /// <summary>
    /// Строка подключения к тестовой базе <c>OneTimeSecretsTests</c>.
    /// </summary>
    public string ConnectionString { get; private set; } = string.Empty;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        await _container.StartAsync().ConfigureAwait(false);

        var builder = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            TrustServerCertificate = true,
            ConnectTimeout = 5,
        };

        ConnectionString = new SqlConnectionStringBuilder(builder.ConnectionString)
        {
            InitialCatalog = "OneTimeSecretsTests",
        }.ConnectionString;

        var masterConnectionString = new SqlConnectionStringBuilder(builder.ConnectionString)
        {
            InitialCatalog = "master",
        }.ConnectionString;

        // Дополнительно ждём, пока тестовый SQL Server начнёт принимать подключения с хоста:
        // на Windows/Docker Desktop отображение порта иногда становится доступно чуть позже,
        // чем контейнер отвечает на sqlcmd внутри себя.
        SqlException? lastError = null;
        for (var attempt = 1; attempt <= 45; attempt++)
        {
            try
            {
                await using var connection = new SqlConnection(masterConnectionString);
                await connection.OpenAsync().ConfigureAwait(false);
                return;
            }
            catch (SqlException exception) when (attempt < 45)
            {
                lastError = exception;
                await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            }
        }

        throw new InvalidOperationException(
            $"Тестовый SQL Server ({builder.DataSource}) не принял подключение за отведённое время.",
            lastError);
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        await _container.DisposeAsync().ConfigureAwait(false);
    }
}

/// <summary>
/// Коллекция тестов, использующих общий контейнер SQL Server.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    /// <summary>
    /// Имя коллекции.
    /// </summary>
    public const string Name = "sqlserver";
}
