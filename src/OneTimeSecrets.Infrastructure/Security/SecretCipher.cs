using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Application.Options;
using OneTimeSecrets.Domain.Entities;

namespace OneTimeSecrets.Infrastructure.Security;

/// <summary>
/// Шифрует секреты с помощью AES-256-GCM; ключ шифрования выводится из кодовой фразы через PBKDF2-HMAC-SHA256.
/// </summary>
/// <remarks>
/// Соль и nonce генерируются случайно для каждой записи. В качестве AAD используется хэш ключа доступа,
/// поэтому шифртекст нельзя переставить между записями. Кодовая фраза и ключ шифрования нигде не сохраняются:
/// неверная фраза приводит к ошибке аутентификации GCM.
/// </remarks>
public sealed class SecretCipher : ISecretCipher
{
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;

    private readonly CryptoOptions _options;

    /// <summary>
    /// Создаёт шифратор.
    /// </summary>
    /// <param name="options">Настройки криптографии (число итераций PBKDF2).</param>
    public SecretCipher(IOptions<CryptoOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    /// <inheritdoc />
    public EncryptedSecret Encrypt(string secret, string passphrase, string keyHash)
    {
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(passphrase);
        ArgumentNullException.ThrowIfNull(keyHash);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var key = DeriveKey(passphrase, salt);
        var plaintext = Encoding.UTF8.GetBytes(secret);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, Encoding.UTF8.GetBytes(keyHash));

        return new EncryptedSecret(salt, nonce, ciphertext, tag);
    }

    /// <inheritdoc />
    public bool TryDecrypt(string passphrase, EncryptedSecret encrypted, string keyHash, out string secret)
    {
        secret = string.Empty;
        if (encrypted is null || string.IsNullOrEmpty(passphrase) || string.IsNullOrEmpty(keyHash))
        {
            return false;
        }

        if (encrypted.Salt.Length != SaltSize ||
            encrypted.Nonce.Length != NonceSize ||
            encrypted.Tag.Length != TagSize)
        {
            return false;
        }

        try
        {
            var key = DeriveKey(passphrase, encrypted.Salt);
            var plaintext = new byte[encrypted.Ciphertext.Length];
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(
                encrypted.Nonce,
                encrypted.Ciphertext,
                encrypted.Tag,
                plaintext,
                Encoding.UTF8.GetBytes(keyHash));

            secret = Encoding.UTF8.GetString(plaintext);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public EncryptedSecret ToEncrypted(Secret entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return new EncryptedSecret(entity.Salt, entity.Nonce, entity.Ciphertext, entity.Tag);
    }

    private byte[] DeriveKey(string passphrase, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, _options.Pbkdf2Iterations, HashAlgorithmName.SHA256, KeySize);
}
