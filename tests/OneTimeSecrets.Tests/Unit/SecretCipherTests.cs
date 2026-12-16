using Microsoft.Extensions.Options;
using OneTimeSecrets.Application.Options;
using OneTimeSecrets.Infrastructure.Security;

namespace OneTimeSecrets.Tests.Unit;

/// <summary>
/// Модульные тесты шифрования секретов (AES-GCM + PBKDF2).
/// </summary>
public sealed class SecretCipherTests
{
    private readonly SecretCipher _cipher = new(Options.Create(new CryptoOptions { Pbkdf2Iterations = 1000 }));

    [Fact]
    public void Encrypt_ThenDecrypt_ReturnsOriginalSecret()
    {
        var encrypted = _cipher.Encrypt("секрет", "кодовая фраза", "key-hash");

        var ok = _cipher.TryDecrypt("кодовая фраза", encrypted, "key-hash", out var secret);

        Assert.True(ok);
        Assert.Equal("секрет", secret);
    }

    [Fact]
    public void Decrypt_WithWrongPassphrase_ReturnsFalse()
    {
        var encrypted = _cipher.Encrypt("секрет", "правильная фраза", "key-hash");

        var ok = _cipher.TryDecrypt("неправильная фраза", encrypted, "key-hash", out var secret);

        Assert.False(ok);
        Assert.Equal(string.Empty, secret);
    }

    [Fact]
    public void Decrypt_WithTamperedCiphertext_ReturnsFalse()
    {
        var encrypted = _cipher.Encrypt("секрет", "фраза", "key-hash");
        var tampered = encrypted.Ciphertext.ToArray();
        tampered[0] ^= 0xFF;

        var ok = _cipher.TryDecrypt("фраза", new(encrypted.Salt, encrypted.Nonce, tampered, encrypted.Tag), "key-hash", out _);

        Assert.False(ok);
    }

    [Fact]
    public void Decrypt_WithDifferentKeyHash_ReturnsFalse()
    {
        var encrypted = _cipher.Encrypt("секрет", "фраза", "key-hash-1");

        var ok = _cipher.TryDecrypt("фраза", encrypted, "key-hash-2", out _);

        Assert.False(ok);
    }

    [Fact]
    public void Encrypt_SameSecretTwice_UsesDifferentSaltAndNonce()
    {
        var first = _cipher.Encrypt("секрет", "фраза", "key-hash");
        var second = _cipher.Encrypt("секрет", "фраза", "key-hash");

        Assert.NotEqual(first.Salt, second.Salt);
        Assert.NotEqual(first.Nonce, second.Nonce);
        Assert.NotEqual(first.Ciphertext, second.Ciphertext);
    }
}
