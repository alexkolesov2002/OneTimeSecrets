using System.Net;
using System.Text.Json;
using OneTimeSecrets.Tests.Support;

namespace OneTimeSecrets.Tests.Integration;

/// <summary>
/// Интеграционные тесты SQL-эндпоинтов (задачи 2 и 3) на демонстрационных данных.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class SqlDemoApiTests
{
    private readonly SqlServerFixture _fixture;

    public SqlDemoApiTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task FamilySpending_DefaultYear_ReturnsOnlyMembersWithNonZeroSpending()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var response = await TestHttp.GetAsync(client, "/api/sql/family-spending");
        Assert.Equal(HttpStatusCode.OK, response.Status);

        var items = response.Json.EnumerateArray()
            .Select(item => new
            {
                Id = item.GetProperty("id").GetInt32(),
                Name = item.GetProperty("name").GetString(),
                TotalSpent = item.GetProperty("total_spent").GetInt64(),
            })
            .ToList();

        Assert.Equal(2, items.Count);
        Assert.Equal(1, items[0].Id);
        Assert.Equal("Иванов Иван Петрович", items[0].Name);
        Assert.Equal(5500L, items[0].TotalSpent);
        Assert.Equal(2, items[1].Id);
        Assert.Equal("Петрова Мария Сергеевна", items[1].Name);
        Assert.Equal(6000L, items[1].TotalSpent);
    }

    [Fact]
    public async Task FamilySpending_ExplicitYear_UsesGivenYear()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var year2004 = await TestHttp.GetAsync(client, "/api/sql/family-spending?year=2004");
        var year2003 = await TestHttp.GetAsync(client, "/api/sql/family-spending?year=2003");

        Assert.Equal(HttpStatusCode.OK, year2004.Status);
        var items2004 = year2004.Json.EnumerateArray().ToList();
        Assert.Single(items2004);
        Assert.Equal("Сидоров Пётр Андреевич", items2004[0].GetProperty("name").GetString());
        Assert.Equal(1400L, items2004[0].GetProperty("total_spent").GetInt64());

        Assert.Equal(HttpStatusCode.OK, year2003.Status);
        Assert.Equal(JsonValueKind.Array, year2003.Json.ValueKind);
        Assert.Empty(year2003.Json.EnumerateArray());
    }

    [Fact]
    public async Task FamilySpending_InvalidYear_Returns400()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var response = await TestHttp.GetAsync(client, "/api/sql/family-spending?year=1800");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Equal("validation_error", response.Code);
    }

    [Fact]
    public async Task People_ReturnsAllNamesInAlphabeticalOrder()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var response = await TestHttp.GetAsync(client, "/api/sql/people");
        Assert.Equal(HttpStatusCode.OK, response.Status);

        var names = response.Json.EnumerateArray()
            .Select(item => item.GetProperty("full_name").GetString())
            .ToList();

        string[] expected =
        [
            "Абрамова Анна Сергеевна",
            "Борисов Борис Петрович",
            "Ветров Виктор",
            "Дроздова Галина Ивановна",
            "Егорова Елена",
            "Жукова Жанна Олеговна",
            "Зайцев Захар Дмитриевич",
        ];

        Assert.Equal(expected, names);
    }
}
