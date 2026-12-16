using System.Net;
using OneTimeSecrets.Tests.Support;

namespace OneTimeSecrets.Tests.Integration;

/// <summary>
/// Интеграционные тесты ограничения частоты запросов (rate limiting).
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class RateLimitTests
{
    private readonly SqlServerFixture _fixture;

    public RateLimitTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task SecretEndpoints_ExceedingLimit_Return429()
    {
        using var factory = new TestApiFactory(_fixture.ConnectionString, rateLimitingEnabled: true, permitLimit: 3);
        using var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            var allowed = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = "s", passphrase = "p" });
            Assert.Equal(HttpStatusCode.Created, allowed.Status);
        }

        var rejected = await TestHttp.PostAsync(client, "/Secret/Generate", new { secret = "s", passphrase = "p" });

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.Status);
        Assert.Equal("too_many_requests", rejected.Code);
    }
}
