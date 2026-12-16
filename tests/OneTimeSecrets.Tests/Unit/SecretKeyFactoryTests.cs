using System.Security.Cryptography;
using System.Text.RegularExpressions;
using OneTimeSecrets.Infrastructure.Security;

namespace OneTimeSecrets.Tests.Unit;

/// <summary>
/// Модульные тесты фабрики ключей, хэшей и HMAC-отпечатков.
/// </summary>
public sealed class SecretKeyFactoryTests
{
    private readonly SecretKeyFactory _factory = new();
    private readonly byte[] _pepper = RandomNumberGenerator.GetBytes(32);

    [Fact]
    public void CreateRandomKey_ReturnsBase64UrlOf32Bytes()
    {
        var key = _factory.CreateRandomKey();

        Assert.Equal(43, key.Length);
        Assert.Matches(new Regex("^[A-Za-z0-9_-]{43}$"), key);
    }

    [Fact]
    public void CreateRandomKey_IsUnique()
    {
        Assert.NotEqual(_factory.CreateRandomKey(), _factory.CreateRandomKey());
    }

    [Fact]
    public void ComputeKeyHash_IsStableSha256Hex()
    {
        var first = _factory.ComputeKeyHash("some-key");
        var second = _factory.ComputeKeyHash("some-key");

        Assert.Equal(first, second);
        Assert.Equal(64, first.Length);
        Assert.Matches(new Regex("^[0-9a-f]{64}$"), first);
        Assert.NotEqual(first, _factory.ComputeKeyHash("another-key"));
    }

    [Fact]
    public void PayloadFingerprint_IsDeterministic_AndDependsOnInputs()
    {
        var baseline = _factory.ComputePayloadFingerprint("секрет", "фраза", _pepper);

        Assert.Equal(baseline, _factory.ComputePayloadFingerprint("секрет", "фраза", _pepper));
        Assert.NotEqual(baseline, _factory.ComputePayloadFingerprint("другой секрет", "фраза", _pepper));
        Assert.NotEqual(baseline, _factory.ComputePayloadFingerprint("секрет", "другая фраза", _pepper));
        Assert.NotEqual(baseline, _factory.ComputePayloadFingerprint("секрет", "фраза", RandomNumberGenerator.GetBytes(32)));
    }

    [Fact]
    public void PayloadFingerprint_IsNotAmbiguousForConcatenation()
    {
        // Без префикса длины «ab» + «c» и «a» + «bc» дали бы одинаковую строку.
        var first = _factory.ComputePayloadFingerprint("ab", "c", _pepper);
        var second = _factory.ComputePayloadFingerprint("a", "bc", _pepper);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void DeriveIdempotentKey_IsDeterministic_AndDependsOnInputs()
    {
        var fingerprint = _factory.ComputePayloadFingerprint("секрет", "фраза", _pepper);
        var baseline = _factory.DeriveIdempotentKey("idem-key", fingerprint, _pepper);

        Assert.Equal(baseline, _factory.DeriveIdempotentKey("idem-key", fingerprint, _pepper));
        Assert.Equal(43, baseline.Length);
        Assert.NotEqual(baseline, _factory.DeriveIdempotentKey("other-key", fingerprint, _pepper));
        Assert.NotEqual(baseline, _factory.DeriveIdempotentKey("idem-key", fingerprint, RandomNumberGenerator.GetBytes(32)));
    }
}
