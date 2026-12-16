using System.Net;
using OneTimeSecrets.Tests.Support;

namespace OneTimeSecrets.Tests.InMemory;

/// <summary>
/// Интеграционные тесты режима InMemory (без SQL Server и без Docker): поведение API
/// должно совпадать с режимом SQL Server.
/// </summary>
public sealed class InMemoryApiTests
{
    private const string Secret = "Мой супер секрет";
    private const string Passphrase = "кодовая фраза";

    [Fact]
    public async Task HealthEndpoints_ReturnOk_WithoutSqlServer()
    {
        using var factory = new InMemoryApiFactory();
        using var client = factory.CreateClient();

        var live = await TestHttp.GetAsync(client, "/health/live");
        var ready = await TestHttp.GetAsync(client, "/health/ready");

        Assert.Equal(HttpStatusCode.OK, live.Status);
        Assert.Equal(HttpStatusCode.OK, ready.Status);
    }

    [Fact]
    public async Task Generate_AndRead_ReturnsSecretOnlyOnce()
    {
        using var factory = new InMemoryApiFactory();
        using var client = factory.CreateClient();

        var key = await GenerateAsync(client);

        var firstRead = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.OK, firstRead.Status);
        Assert.Equal(Secret, firstRead.Json.GetProperty("secret").GetString());

        var secondRead = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.Gone, secondRead.Status);
        Assert.Equal("secret_used", secondRead.Code);
    }

    [Fact]
    public async Task Read_WithWrongPassphrase_Returns401_AndDoesNotConsumeSecret()
    {
        using var factory = new InMemoryApiFactory();
        using var client = factory.CreateClient();
        var key = await GenerateAsync(client);

        var wrong = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = "неверная фраза" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.Status);
        Assert.Equal("invalid_passphrase", wrong.Code);

        var correct = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.OK, correct.Status);
        Assert.Equal(Secret, correct.Json.GetProperty("secret").GetString());
    }

    [Fact]
    public async Task Read_AfterMaxFailedAttempts_BurnsSecret()
    {
        using var factory = new InMemoryApiFactory();
        using var client = factory.CreateClient();
        var key = await GenerateAsync(client);

        ApiResponse? last = null;
        for (var attempt = 1; attempt <= 10; attempt++)
        {
            last = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = "неверно" });
            if (attempt < 10)
            {
                Assert.Equal(HttpStatusCode.Unauthorized, last.Status);
            }
        }

        Assert.NotNull(last);
        Assert.Equal(HttpStatusCode.Gone, last!.Status);
        Assert.Equal("too_many_attempts", last.Code);

        var afterBurn = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.Gone, afterBurn.Status);
        Assert.Equal("secret_burned", afterBurn.Code);
    }

    [Fact]
    public async Task Read_ConcurrentCorrectRequests_OnlyOneSucceeds()
    {
        using var factory = new InMemoryApiFactory();
        using var client = factory.CreateClient();
        var key = await GenerateAsync(client);

        var tasks = Enumerable.Range(0, 50)
            .Select(_ => TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase }));
        var responses = await Task.WhenAll(tasks);

        Assert.Equal(1, responses.Count(response => response.Status == HttpStatusCode.OK));
        Assert.Equal(49, responses.Count(response => response.Status == HttpStatusCode.Gone));
        Assert.All(
            responses.Where(response => response.Status == HttpStatusCode.Gone),
            response => Assert.Equal("secret_used", response.Code));
    }

    [Fact]
    public async Task Generate_WithIdempotencyKey_ConcurrentRequestsReturnSameKey()
    {
        using var factory = new InMemoryApiFactory();
        using var client = factory.CreateClient();
        var idempotencyKey = "idem-" + Guid.NewGuid().ToString("N");

        var tasks = Enumerable.Range(0, 10)
            .Select(_ => TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = Passphrase }, idempotencyKey));
        var responses = await Task.WhenAll(tasks);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.Status));
        var keys = responses.Select(response => response.Json.GetProperty("secret_key").GetString()).Distinct().ToList();
        Assert.Single(keys);
    }

    [Fact]
    public async Task Generate_WithIdempotencyKeyAndDifferentPayload_Returns409()
    {
        using var factory = new InMemoryApiFactory();
        using var client = factory.CreateClient();
        var idempotencyKey = "idem-" + Guid.NewGuid().ToString("N");

        var first = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = Passphrase }, idempotencyKey);
        var conflict = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = "другой секрет", passphrase = Passphrase }, idempotencyKey);

        Assert.Equal(HttpStatusCode.Created, first.Status);
        Assert.Equal(HttpStatusCode.Conflict, conflict.Status);
        Assert.Equal("idempotency_conflict", conflict.Code);
    }

    [Fact]
    public async Task Generate_AfterIdempotencyWindowExpired_AllowsNewRequestWithSameKey()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        using var factory = new InMemoryApiFactory(time);
        using var client = factory.CreateClient();
        var idempotencyKey = "idem-" + Guid.NewGuid().ToString("N");

        var first = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = "первый", passphrase = "p" }, idempotencyKey);
        Assert.Equal(HttpStatusCode.Created, first.Status);

        time.Advance(TimeSpan.FromHours(24) + TimeSpan.FromMinutes(1));

        var second = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = "второй", passphrase = "p" }, idempotencyKey);
        Assert.Equal(HttpStatusCode.Created, second.Status);
        Assert.NotEqual(
            first.Json.GetProperty("secret_key").GetString(),
            second.Json.GetProperty("secret_key").GetString());

        var secondKey = second.Json.GetProperty("secret_key").GetString();
        var read = await TestHttp.PostAsync(client, $"/Secret/{secondKey}", new { passphrase = "p" });
        Assert.Equal(HttpStatusCode.OK, read.Status);
        Assert.Equal("второй", read.Json.GetProperty("secret").GetString());
    }

    [Fact]
    public async Task Read_WithSameIdempotencyKey_ConcurrentRequests_AllReturnSecret()
    {
        using var factory = new InMemoryApiFactory();
        using var client = factory.CreateClient();
        var idempotencyKey = "read-" + Guid.NewGuid().ToString("N");
        var key = await GenerateAsync(client);

        var tasks = Enumerable.Range(0, 20)
            .Select(_ => TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase }, idempotencyKey));
        var responses = await Task.WhenAll(tasks);

        Assert.All(responses, response =>
        {
            Assert.Equal(HttpStatusCode.OK, response.Status);
            Assert.Equal(Secret, response.Json.GetProperty("secret").GetString());
        });
    }

    [Fact]
    public async Task Read_WithDifferentIdempotencyKey_Returns410_AndOriginalKeyStillReplays()
    {
        using var factory = new InMemoryApiFactory();
        using var client = factory.CreateClient();
        var originalKey = "read-" + Guid.NewGuid().ToString("N");
        var otherKey = "read-" + Guid.NewGuid().ToString("N");
        var key = await GenerateAsync(client);

        var first = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase }, originalKey);
        Assert.Equal(HttpStatusCode.OK, first.Status);

        var other = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase }, otherKey);
        Assert.Equal(HttpStatusCode.Gone, other.Status);
        Assert.Equal("secret_used", other.Code);

        var replay = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase }, originalKey);
        Assert.Equal(HttpStatusCode.OK, replay.Status);
        Assert.Equal(Secret, replay.Json.GetProperty("secret").GetString());
        Assert.True(replay.Headers.TryGetValue("Idempotent-Replayed", out var replayHeader) && replayHeader == "true");

        var withoutKey = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.Gone, withoutKey.Status);
        Assert.Equal("secret_used", withoutKey.Code);
    }

    [Fact]
    public async Task Read_ExpiredSecret_Returns410()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        using var factory = new InMemoryApiFactory(time);
        using var client = factory.CreateClient();
        var key = await GenerateAsync(client);

        time.Advance(TimeSpan.FromHours(24) + TimeSpan.FromMinutes(1));

        var response = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.Gone, response.Status);
        Assert.Equal("secret_expired", response.Code);
    }

    [Fact]
    public async Task SqlEndpoints_InMemoryMode_ReturnSameDataAsSqlServer()
    {
        using var factory = new InMemoryApiFactory();
        using var client = factory.CreateClient();

        var family = await TestHttp.GetAsync(client, "/api/sql/family-spending");
        Assert.Equal(HttpStatusCode.OK, family.Status);
        var items = family.Json.EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal("Иванов Иван Петрович", items[0].GetProperty("name").GetString());
        Assert.Equal(5500L, items[0].GetProperty("total_spent").GetInt64());
        Assert.Equal("Петрова Мария Сергеевна", items[1].GetProperty("name").GetString());
        Assert.Equal(6000L, items[1].GetProperty("total_spent").GetInt64());

        var year2004 = await TestHttp.GetAsync(client, "/api/sql/family-spending?year=2004");
        var items2004 = year2004.Json.EnumerateArray().ToList();
        Assert.Single(items2004);
        Assert.Equal("Сидоров Пётр Андреевич", items2004[0].GetProperty("name").GetString());
        Assert.Equal(1400L, items2004[0].GetProperty("total_spent").GetInt64());

        var year2003 = await TestHttp.GetAsync(client, "/api/sql/family-spending?year=2003");
        Assert.Empty(year2003.Json.EnumerateArray());

        var invalidYear = await TestHttp.GetAsync(client, "/api/sql/family-spending?year=1800");
        Assert.Equal(HttpStatusCode.BadRequest, invalidYear.Status);
        Assert.Equal("validation_error", invalidYear.Code);

        var people = await TestHttp.GetAsync(client, "/api/sql/people");
        Assert.Equal(HttpStatusCode.OK, people.Status);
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
        Assert.Equal(expected, people.Json.EnumerateArray().Select(item => item.GetProperty("full_name").GetString()).ToList());
    }

    [Fact]
    public async Task Logs_DoNotContainSecretKeySecretOrPassphrase()
    {
        var logs = new CapturingLoggerProvider();
        using var factory = new InMemoryApiFactory(loggerProvider: logs);
        using var client = factory.CreateClient();

        const string uniqueSecret = "log-secret-marker-7f3a";
        const string uniquePassphrase = "log-passphrase-marker-9c1d";

        var generated = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = uniqueSecret, passphrase = uniquePassphrase });
        Assert.Equal(HttpStatusCode.Created, generated.Status);
        var key = generated.Json.GetProperty("secret_key").GetString()!;

        await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = "неверная-фраза" });
        await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = uniquePassphrase });
        await TestHttp.GetAsync(client, $"/Secret/{key}?passphrase={Uri.EscapeDataString(uniquePassphrase)}");

        var allLogs = string.Join("\n", logs.Messages);
        Assert.DoesNotContain(key, allLogs, StringComparison.Ordinal);
        Assert.DoesNotContain(uniqueSecret, allLogs, StringComparison.Ordinal);
        Assert.DoesNotContain(uniquePassphrase, allLogs, StringComparison.Ordinal);
    }

    private static async Task<string> GenerateAsync(HttpClient client)
    {
        var generated = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.Created, generated.Status);
        var key = generated.Json.GetProperty("secret_key").GetString();
        Assert.False(string.IsNullOrWhiteSpace(key));
        return key!;
    }
}
