using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Tests.Support;

namespace OneTimeSecrets.Tests.Integration;

/// <summary>
/// Интеграционные тесты API одноразовых секретов на реальном SQL Server (Testcontainers).
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class SecretApiTests
{
    private const string Secret = "Мой супер секрет";
    private const string Passphrase = "кодовая фраза";

    private readonly SqlServerFixture _fixture;

    public SecretApiTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Generate_AndRead_ReturnsSecretOnlyOnce()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var generated = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.Created, generated.Status);
        var key = generated.Json.GetProperty("secret_key").GetString();
        Assert.False(string.IsNullOrWhiteSpace(key));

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
        using var factory = new TestApiFactory(_fixture.ConnectionString);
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
        using var factory = new TestApiFactory(_fixture.ConnectionString);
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
    public async Task Read_UnknownKey_Returns404()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var response = await TestHttp.PostAsync(client, "/Secret/this-key-does-not-exist", new { passphrase = Passphrase });

        Assert.Equal(HttpStatusCode.NotFound, response.Status);
        Assert.Equal("secret_not_found", response.Code);
    }

    [Fact]
    public async Task Generate_ValidationFailures_Return400()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var emptySecret = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = string.Empty, passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.BadRequest, emptySecret.Status);
        Assert.Equal("validation_error", emptySecret.Code);

        var emptyPassphrase = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = string.Empty });
        Assert.Equal(HttpStatusCode.BadRequest, emptyPassphrase.Status);
        Assert.Equal("validation_error", emptyPassphrase.Code);

        var malformed = await TestHttp.SendAsync(client, HttpMethod.Post, "/Secret/Generate", rawBody: "{not-a-json");
        Assert.Equal(HttpStatusCode.BadRequest, malformed.Status);
        Assert.Equal("validation_error", malformed.Code);
    }

    [Fact]
    public async Task Read_ExpiredSecret_Returns410()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        using var factory = new TestApiFactory(_fixture.ConnectionString, time);
        using var client = factory.CreateClient();

        var key = await GenerateAsync(client);

        // TTL по умолчанию — 24 часа.
        time.Advance(TimeSpan.FromHours(24) + TimeSpan.FromMinutes(1));

        var response = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.Gone, response.Status);
        Assert.Equal("secret_expired", response.Code);
    }

    [Fact]
    public async Task Generate_WithIdempotencyKey_ReturnsSameKeyForSamePayload()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();
        var idempotencyKey = "idem-" + Guid.NewGuid().ToString("N");

        var first = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = Passphrase }, idempotencyKey);
        var second = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = Passphrase }, idempotencyKey);

        Assert.Equal(HttpStatusCode.Created, first.Status);
        Assert.Equal(HttpStatusCode.Created, second.Status);
        Assert.Equal(
            first.Json.GetProperty("secret_key").GetString(),
            second.Json.GetProperty("secret_key").GetString());
        Assert.True(second.Headers.TryGetValue("Idempotent-Replayed", out var replay) && replay == "true");
    }

    [Fact]
    public async Task Generate_WithIdempotencyKeyAndDifferentPayload_Returns409()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();
        var idempotencyKey = "idem-" + Guid.NewGuid().ToString("N");

        var first = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = Passphrase }, idempotencyKey);
        var conflict = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = "другой секрет", passphrase = Passphrase }, idempotencyKey);

        Assert.Equal(HttpStatusCode.Created, first.Status);
        Assert.Equal(HttpStatusCode.Conflict, conflict.Status);
        Assert.Equal("idempotency_conflict", conflict.Code);
    }

    [Fact]
    public async Task Generate_WithIdempotencyKey_ConcurrentRequestsReturnSameKey()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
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
    public async Task Read_WithSameIdempotencyKey_AllowsSafeRetry()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();
        var idempotencyKey = "read-" + Guid.NewGuid().ToString("N");
        var key = await GenerateAsync(client);

        var first = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase }, idempotencyKey);
        var retry = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase }, idempotencyKey);
        var withoutKey = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });

        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal(HttpStatusCode.OK, retry.Status);
        Assert.Equal(Secret, retry.Json.GetProperty("secret").GetString());
        Assert.True(retry.Headers.TryGetValue("Idempotent-Replayed", out var replay) && replay == "true");
        Assert.Equal(HttpStatusCode.Gone, withoutKey.Status);
        Assert.Equal("secret_used", withoutKey.Code);
    }

    [Fact]
    public async Task Read_WithDifferentIdempotencyKey_Returns410_AndOriginalKeyStillReplays()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();
        var originalKey = "read-" + Guid.NewGuid().ToString("N");
        var otherKey = "read-" + Guid.NewGuid().ToString("N");
        var key = await GenerateAsync(client);

        var first = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase }, originalKey);
        Assert.Equal(HttpStatusCode.OK, first.Status);

        // Другой Idempotency-Key — это уже другое логическое чтение: секрет израсходован.
        var other = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase }, otherKey);
        Assert.Equal(HttpStatusCode.Gone, other.Status);
        Assert.Equal("secret_used", other.Code);

        // Неудачная попытка с другим ключом не должна портить идемпотентный повтор исходного запроса.
        var replay = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase }, originalKey);
        Assert.Equal(HttpStatusCode.OK, replay.Status);
        Assert.Equal(Secret, replay.Json.GetProperty("secret").GetString());
        Assert.True(replay.Headers.TryGetValue("Idempotent-Replayed", out var replayHeader) && replayHeader == "true");

        // Без ключа — по-прежнему ошибка.
        var withoutKey = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.Gone, withoutKey.Status);
        Assert.Equal("secret_used", withoutKey.Code);
    }

    [Fact]
    public async Task Read_ConcurrentCorrectRequests_OnlyOneSucceeds()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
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
    public async Task ReadViaGet_ReturnsSecretOnce()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();
        var key = await GenerateAsync(client);

        var url = $"/Secret/{key}?passphrase={Uri.EscapeDataString(Passphrase)}";
        var read = await TestHttp.GetAsync(client, url);
        var secondRead = await TestHttp.GetAsync(client, url);

        Assert.Equal(HttpStatusCode.OK, read.Status);
        Assert.Equal(Secret, read.Json.GetProperty("secret").GetString());
        Assert.Equal(HttpStatusCode.Gone, secondRead.Status);
    }

    [Fact]
    public async Task Generate_WithoutIdempotencyKey_ReturnsDifferentKeys()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var first = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = Passphrase });
        var second = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = Passphrase });

        Assert.NotEqual(
            first.Json.GetProperty("secret_key").GetString(),
            second.Json.GetProperty("secret_key").GetString());
    }

    [Fact]
    public async Task Secret_SurvivesApplicationRestart()
    {
        string key;
        using (var factory = new TestApiFactory(_fixture.ConnectionString))
        using (var client = factory.CreateClient())
        {
            key = await GenerateAsync(client);
        }

        using (var restartedFactory = new TestApiFactory(_fixture.ConnectionString))
        using (var restartedClient = restartedFactory.CreateClient())
        {
            var read = await TestHttp.PostAsync(restartedClient, $"/Secret/{key}", new { passphrase = Passphrase });

            Assert.Equal(HttpStatusCode.OK, read.Status);
            Assert.Equal(Secret, read.Json.GetProperty("secret").GetString());
        }
    }

    [Fact]
    public async Task HealthEndpoints_ReturnOk()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var live = await TestHttp.GetAsync(client, "/health/live");
        var ready = await TestHttp.GetAsync(client, "/health/ready");

        Assert.Equal(HttpStatusCode.OK, live.Status);
        Assert.Equal(HttpStatusCode.OK, ready.Status);
    }

    [Fact]
    public async Task Generate_AfterIdempotencyWindowExpired_AllowsNewRequestWithSameKey()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        using var factory = new TestApiFactory(_fixture.ConnectionString, time);
        using var client = factory.CreateClient();
        var idempotencyKey = "idem-" + Guid.NewGuid().ToString("N");

        var first = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = "первый", passphrase = "p" }, idempotencyKey);
        Assert.Equal(HttpStatusCode.Created, first.Status);

        // Окно идемпотентности равно TTL: спустя TTL тот же ключ — новый запрос.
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
        using var factory = new TestApiFactory(_fixture.ConnectionString);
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
    public async Task Generate_WithSameIdempotencyKeyAndDifferentPayloads_Concurrently_OnlyOneWins()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();
        var idempotencyKey = "idem-" + Guid.NewGuid().ToString("N");

        var tasks = Enumerable.Range(0, 10)
            .Select(i => TestHttp.PostAsync(
                client,
                "/Secret/Generate",
                new { secret = "секрет-" + i, passphrase = "p" },
                idempotencyKey));
        var responses = await Task.WhenAll(tasks);

        Assert.Equal(1, responses.Count(response => response.Status == HttpStatusCode.Created));
        Assert.Equal(9, responses.Count(response => response.Status == HttpStatusCode.Conflict));
        Assert.All(
            responses.Where(response => response.Status == HttpStatusCode.Conflict),
            response => Assert.Equal("idempotency_conflict", response.Code));
    }

    [Fact]
    public async Task Logs_DoNotContainSecretKeySecretOrPassphrase()
    {
        var logs = new CapturingLoggerProvider();
        using var factory = new TestApiFactory(_fixture.ConnectionString, loggerProvider: logs);
        using var client = factory.CreateClient();

        const string uniqueSecret = "log-secret-marker-7f3a";
        const string uniquePassphrase = "log-passphrase-marker-9c1d";

        var generated = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = uniqueSecret, passphrase = uniquePassphrase });
        Assert.Equal(HttpStatusCode.Created, generated.Status);
        var key = generated.Json.GetProperty("secret_key").GetString()!;

        await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = "неверная-фраза" });
        await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = uniquePassphrase });
        await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = uniquePassphrase });
        await TestHttp.GetAsync(client, $"/Secret/{key}?passphrase={Uri.EscapeDataString(uniquePassphrase)}");
        await TestHttp.GetAsync(client, "/no-such-route");

        var allLogs = string.Join("\n", logs.Messages);
        Assert.DoesNotContain(key, allLogs, StringComparison.Ordinal);
        Assert.DoesNotContain(uniqueSecret, allLogs, StringComparison.Ordinal);
        Assert.DoesNotContain(uniquePassphrase, allLogs, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FrameworkErrors_UseUnifiedJsonFormat()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var notFound = await TestHttp.GetAsync(client, "/no-such-route");
        Assert.Equal(HttpStatusCode.NotFound, notFound.Status);
        Assert.Equal("not_found", notFound.Code);

        var methodNotAllowed = await TestHttp.SendAsync(client, HttpMethod.Put, "/Secret/Generate", rawBody: "{}");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, methodNotAllowed.Status);
        Assert.Equal("method_not_allowed", methodNotAllowed.Code);

        using var unsupportedRequest = new HttpRequestMessage(HttpMethod.Post, "/Secret/Generate")
        {
            Content = new StringContent("secret=test", Encoding.UTF8, "text/plain"),
        };
        using var unsupportedResponse = await client.SendAsync(unsupportedRequest);
        var unsupportedBody = await unsupportedResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupportedResponse.StatusCode);
        using (var document = JsonDocument.Parse(unsupportedBody))
        {
            Assert.Equal("unsupported_media_type", document.RootElement.GetProperty("code").GetString());
        }

        var badQuery = await TestHttp.GetAsync(client, "/api/sql/family-spending?year=abc");
        Assert.Equal(HttpStatusCode.BadRequest, badQuery.Status);
        Assert.Equal("validation_error", badQuery.Code);
        Assert.Contains("Некорректное значение параметра", badQuery.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Responses_IncludeSecurityHeadersAndNoStore()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var generated = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = Secret, passphrase = Passphrase });
        var key = generated.Json.GetProperty("secret_key").GetString()!;
        var read = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });

        foreach (var response in new[] { generated, read })
        {
            Assert.True(response.Headers.TryGetValue("Cache-Control", out var cacheControl));
            Assert.Contains("no-store", cacheControl, StringComparison.OrdinalIgnoreCase);
            Assert.True(response.Headers.TryGetValue("X-Content-Type-Options", out var nosniff));
            Assert.Equal("nosniff", nosniff);
        }
    }

    [Fact]
    public async Task ExpiredSecret_AfterRetentionCleanup_Returns404()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        using var factory = new TestApiFactory(_fixture.ConnectionString, time);
        using var client = factory.CreateClient();
        var key = await GenerateAsync(client);

        // TTL (24 ч) + период хранения (24 ч) + минута: запись можно удалять.
        time.Advance(TimeSpan.FromHours(48) + TimeSpan.FromMinutes(1));

        using (var scope = factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<ISecretRepository>();
            var cutoff = time.GetUtcNow().AddMinutes(-1440);
            await repository.DeleteExpiredAsync(cutoff, CancellationToken.None);
        }

        var read = await TestHttp.PostAsync(client, $"/Secret/{key}", new { passphrase = Passphrase });
        Assert.Equal(HttpStatusCode.NotFound, read.Status);
        Assert.Equal("secret_not_found", read.Code);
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
