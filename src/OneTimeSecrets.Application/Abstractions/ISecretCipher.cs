using OneTimeSecrets.Domain.Entities;

namespace OneTimeSecrets.Application.Abstractions;

/// <summary>
/// Зашифрованное представление секрета: соль, nonce, шифртекст и тег аутентификации.
/// </summary>
/// <param name="Salt">Соль для PBKDF2.</param>
/// <param name="Nonce">Nonce для AES-GCM.</param>
/// <param name="Ciphertext">Зашифрованные данные.</param>
/// <param name="Tag">Тег аутентификации AES-GCM.</param>
public sealed record EncryptedSecret(byte[] Salt, byte[] Nonce, byte[] Ciphertext, byte[] Tag);

/// <summary>
/// Шифрует и расшифровывает секрет с использованием кодовой фразы.
/// </summary>
public interface ISecretCipher
{
    /// <summary>
    /// Шифрует секрет кодовой фразой.
    /// </summary>
    /// <param name="secret">Открытый текст секрета.</param>
    /// <param name="passphrase">Кодовая фраза.</param>
    /// <param name="keyHash">Хэш ключа доступа; используется как дополнительно аутентифицируемые данные (AAD).</param>
    /// <returns>Зашифрованное представление секрета.</returns>
    EncryptedSecret Encrypt(string secret, string passphrase, string keyHash);

    /// <summary>
    /// Пытается расшифровать секрет кодовой фразой.
    /// </summary>
    /// <param name="passphrase">Кодовая фраза.</param>
    /// <param name="encrypted">Зашифрованное представление секрета.</param>
    /// <param name="keyHash">Хэш ключа доступа (AAD).</param>
    /// <param name="secret">Расшифрованный секрет при успехе.</param>
    /// <returns><see langword="true"/>, если кодовая фраза верна и данные не повреждены.</returns>
    bool TryDecrypt(string passphrase, EncryptedSecret encrypted, string keyHash, out string secret);

    /// <summary>
    /// Преобразует сущность хранилища в зашифрованное представление.
    /// </summary>
    /// <param name="entity">Запись секрета.</param>
    /// <returns>Зашифрованное представление.</returns>
    EncryptedSecret ToEncrypted(Secret entity);
}
