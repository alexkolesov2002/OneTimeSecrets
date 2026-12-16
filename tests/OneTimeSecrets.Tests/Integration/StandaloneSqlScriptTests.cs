using Microsoft.Data.SqlClient;
using OneTimeSecrets.Tests.Support;

namespace OneTimeSecrets.Tests.Integration;

/// <summary>
/// Проверяет, что самодостаточные SQL-скрипты задач 2 и 3 можно выполнить как обычные файлы
/// на пустой базе — без API, без миграций и без демо-схемы: они сами создают таблицы,
/// наполняют их данными и возвращают корректный результат.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class StandaloneSqlScriptTests
{
    private static readonly string[] ExpectedPeople =
    [
        "Абрамова Анна Сергеевна",
        "Борисов Борис Петрович",
        "Ветров Виктор",
        "Дроздова Галина Ивановна",
        "Егорова Елена",
        "Жукова Жанна Олеговна",
        "Зайцев Захар Дмитриевич",
    ];

    private readonly SqlServerFixture _fixture;

    public StandaloneSqlScriptTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Task2StandaloneScript_CreatesTablesAndReturnsExpectedRows()
    {
        var connectionString = await CreateDatabaseAsync();
        try
        {
            var script = await ReadScriptAsync("task2_family_spending.sql");
            var result = await SqlScriptRunner.ExecuteScriptAsync(connectionString, script);

            Assert.Equal(["Id", "Name", "TotalSpent"], result.Columns);
            Assert.Equal(2, result.Rows.Count);
            Assert.Equal(1, Convert.ToInt32(result.Rows[0][0]));
            Assert.Equal("Иванов Иван Петрович", Assert.IsType<string>(result.Rows[0][1]));
            Assert.Equal(5500L, Convert.ToInt64(result.Rows[0][2]));
            Assert.Equal(2, Convert.ToInt32(result.Rows[1][0]));
            Assert.Equal("Петрова Мария Сергеевна", Assert.IsType<string>(result.Rows[1][1]));
            Assert.Equal(6000L, Convert.ToInt64(result.Rows[1][2]));

            // Скрипт действительно создал таблицы и индекс из ТЗ.
            Assert.Equal(2L, await ScalarLongAsync(
                connectionString,
                "SELECT COUNT(*) FROM sys.tables WHERE name IN (N'FamilyMembers', N'Payments')"));
            Assert.Equal(1L, await ScalarLongAsync(
                connectionString,
                "SELECT COUNT(*) FROM sys.indexes WHERE name = N'IX_Payments_FamilyMemberId_Date'"));

            // Повторный запуск безопасен (идемпотентность) и не создаёт дублей.
            var second = await SqlScriptRunner.ExecuteScriptAsync(connectionString, script);
            Assert.Equal(2, second.Rows.Count);
            Assert.Equal(5L, await ScalarLongAsync(connectionString, "SELECT COUNT(*) FROM dbo.FamilyMembers"));
            Assert.Equal(8L, await ScalarLongAsync(connectionString, "SELECT COUNT(*) FROM dbo.Payments"));
        }
        finally
        {
            await DropDatabaseAsync(connectionString);
        }
    }

    [Fact]
    public async Task Task3StandaloneScript_CreatesTablesViewAndReturnsAlphabeticalPeople()
    {
        var connectionString = await CreateDatabaseAsync();
        try
        {
            var script = await ReadScriptAsync("task3_people.sql");
            var result = await SqlScriptRunner.ExecuteScriptAsync(connectionString, script);

            Assert.Equal(["FullName"], result.Columns);
            Assert.Equal(ExpectedPeople, ReadNames(result));

            // Скрипт создал таблицы и представление dbo.People.
            Assert.Equal(2L, await ScalarLongAsync(
                connectionString,
                "SELECT COUNT(*) FROM sys.tables WHERE name IN (N'Teachers', N'Students')"));
            Assert.Equal(1L, await ScalarLongAsync(
                connectionString,
                "SELECT COUNT(*) FROM sys.views WHERE name = N'People'"));

            // Повторный запуск безопасен (идемпотентность) и не создаёт дублей.
            var second = await SqlScriptRunner.ExecuteScriptAsync(connectionString, script);
            Assert.Equal(ExpectedPeople, ReadNames(second));
            Assert.Equal(3L, await ScalarLongAsync(connectionString, "SELECT COUNT(*) FROM dbo.Teachers"));
            Assert.Equal(4L, await ScalarLongAsync(connectionString, "SELECT COUNT(*) FROM dbo.Students"));
        }
        finally
        {
            await DropDatabaseAsync(connectionString);
        }
    }

    [Fact]
    public async Task StandaloneScripts_CanRunInSameDatabase()
    {
        var connectionString = await CreateDatabaseAsync();
        try
        {
            var task2Script = await ReadScriptAsync("task2_family_spending.sql");
            var task3Script = await ReadScriptAsync("task3_people.sql");

            var family = await SqlScriptRunner.ExecuteScriptAsync(connectionString, task2Script);
            var people = await SqlScriptRunner.ExecuteScriptAsync(connectionString, task3Script);

            Assert.Equal(2, family.Rows.Count);
            Assert.Equal(ExpectedPeople, ReadNames(people));

            // Повторный запуск обоих скриптов в той же базе не ломает результат.
            var familyAgain = await SqlScriptRunner.ExecuteScriptAsync(connectionString, task2Script);
            var peopleAgain = await SqlScriptRunner.ExecuteScriptAsync(connectionString, task3Script);
            Assert.Equal(2, familyAgain.Rows.Count);
            Assert.Equal(ExpectedPeople, ReadNames(peopleAgain));
        }
        finally
        {
            await DropDatabaseAsync(connectionString);
        }
    }

    [Fact]
    public async Task StandaloneScripts_WorkOnApiDemoSchema()
    {
        var connectionString = await CreateDatabaseAsync();
        try
        {
            // Сначала — схема и данные, которые создаёт API (как в режиме SQL Server).
            await SqlScriptRunner.ExecuteNonQueryAsync(connectionString, await ReadScriptAsync("demo", "01_schema.sql"));
            await SqlScriptRunner.ExecuteNonQueryAsync(connectionString, await ReadScriptAsync("demo", "02_seed.sql"));
            await SqlScriptRunner.ExecuteNonQueryAsync(connectionString, await ReadScriptAsync("task3_people_view.sql"));

            // Самодостаточный скрипт задачи 2 поверх уже существующих таблиц API.
            var family = await SqlScriptRunner.ExecuteScriptAsync(connectionString, await ReadScriptAsync("task2_family_spending.sql"));
            Assert.Equal(2, family.Rows.Count);
            Assert.Equal(5500L, Convert.ToInt64(family.Rows[0][2]));

            // Частичные файлы задачи 3 (view + select) и самодостаточный task3_people.sql.
            var peopleFromSelect = await SqlScriptRunner.ExecuteScriptAsync(connectionString, await ReadScriptAsync("task3_people_select.sql"));
            var peopleFromStandalone = await SqlScriptRunner.ExecuteScriptAsync(connectionString, await ReadScriptAsync("task3_people.sql"));
            Assert.Equal(ExpectedPeople, ReadNames(peopleFromSelect));
            Assert.Equal(ExpectedPeople, ReadNames(peopleFromStandalone));

            // Демо-данные не задвоились.
            Assert.Equal(5L, await ScalarLongAsync(connectionString, "SELECT COUNT(*) FROM dbo.FamilyMembers"));
            Assert.Equal(8L, await ScalarLongAsync(connectionString, "SELECT COUNT(*) FROM dbo.Payments"));
            Assert.Equal(3L, await ScalarLongAsync(connectionString, "SELECT COUNT(*) FROM dbo.Teachers"));
            Assert.Equal(4L, await ScalarLongAsync(connectionString, "SELECT COUNT(*) FROM dbo.Students"));
        }
        finally
        {
            await DropDatabaseAsync(connectionString);
        }
    }

    private static string[] ReadNames(SqlResultSet result)
    {
        return result.Rows.Select(row => Assert.IsType<string>(row[0])).ToArray();
    }

    private static Task<string> ReadScriptAsync(params string[] parts)
    {
        return File.ReadAllTextAsync(SqlScriptRunner.SqlPath(parts));
    }

    private static async Task<long> ScalarLongAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var value = await command.ExecuteScalarAsync().ConfigureAwait(false);
        return Convert.ToInt64(value);
    }

    private async Task<string> CreateDatabaseAsync()
    {
        var databaseName = "OtsSqlTest_" + Guid.NewGuid().ToString("N");
        var masterConnectionString = new SqlConnectionStringBuilder(_fixture.ConnectionString)
        {
            InitialCatalog = "master",
            ConnectTimeout = 10,
        }.ConnectionString;

        await using (var connection = new SqlConnection(masterConnectionString))
        {
            await connection.OpenAsync().ConfigureAwait(false);
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE [{databaseName}];";
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        return new SqlConnectionStringBuilder(_fixture.ConnectionString)
        {
            InitialCatalog = databaseName,
            ConnectTimeout = 10,
        }.ConnectionString;
    }

    private static async Task DropDatabaseAsync(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var databaseName = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"IF DB_ID(N'{databaseName}') IS NOT NULL BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]; END";
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}
