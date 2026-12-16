using System.Security.Cryptography;
using System.Text;
using OneTimeSecrets.Application.Abstractions;

namespace OneTimeSecrets.Infrastructure.Security;

/// <summary>
/// Создаёт ключи доступа, хэши и HMAC-отпечатки для идемпотентной генерации.
/// </summary>
public sealed class SecretKeyFactory : ISecretKeyFactory
{
    private const int KeySizeBytes = 32;

    private static readonly byte[] FingerprintContext = Encoding.UTF8.GetBytes("ots:payload:v1\n");
    private static readonly byte[] DerivationContext = Encoding.UTF8.GetBytes("ots:secret-key:v1\n");

    /// <inheritdoc />
    public string CreateRandomKey() => Base64Url(RandomNumberGenerator.GetBytes(KeySizeBytes));

    /// <inheritdoc />
    public string ComputeKeyHash(string secretKey) => Sha256Hex(secretKey);

    /// <inheritdoc />
    public string ComputeIdempotencyKeyHash(string idempotencyKey) => Sha256Hex(idempotencyKey);

    /// <inheritdoc />
    public string ComputePayloadFingerprint(string secret, string passphrase, byte[] pepper)
    {
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(passphrase);
        ArgumentNullException.ThrowIfNull(pepper);

        using var hmac = new HMACSHA256(pepper);
        using var buffer = new MemoryStream();
        buffer.Write(FingerprintContext, 0, FingerprintContext.Length);
        WriteLengthPrefixed(buffer, Encoding.UTF8.GetBytes(secret));
        WriteLengthPrefixed(buffer, Encoding.UTF8.GetBytes(passphrase));

        return Convert.ToHexString(hmac.ComputeHash(buffer.ToArray())).ToLowerInvariant();
    }

    /// <inheritdoc />
    public string DeriveIdempotentKey(string idempotencyKey, string payloadFingerprint, byte[] pepper)
    {
        ArgumentNullException.ThrowIfNull(idempotencyKey);
        ArgumentNullException.ThrowIfNull(payloadFingerprint);
        ArgumentNullException.ThrowIfNull(pepper);

        using var hmac = new HMACSHA256(pepper);
        using var buffer = new MemoryStream();
        buffer.Write(DerivationContext, 0, DerivationContext.Length);
        WriteLengthPrefixed(buffer, Encoding.UTF8.GetBytes(idempotencyKey));
        WriteLengthPrefixed(buffer, Encoding.UTF8.GetBytes(payloadFingerprint));

        return Base64Url(hmac.ComputeHash(buffer.ToArray()));
    }

    private static string Sha256Hex(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static void WriteLengthPrefixed(Stream stream, byte[] data)
    {
        // Длина в big-endian: исключает неоднозначность склейки «секрет + фраза».
        Span<byte> length = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        stream.Write(length);
        stream.Write(data, 0, data.Length);
    }

    private static string Base64Url(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
