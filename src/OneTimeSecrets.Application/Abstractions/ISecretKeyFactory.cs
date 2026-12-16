namespace OneTimeSecrets.Application.Abstractions;

/// <summary>
/// Создаёт ключи доступа и вспомогательные криптографические отпечатки.
/// </summary>
public interface ISecretKeyFactory
{
    /// <summary>
    /// Создаёт криптографически стойкий случайный ключ доступа.
    /// </summary>
    /// <returns>Ключ в формате base64url (256 бит).</returns>
    string CreateRandomKey();

    /// <summary>
    /// Вычисляет SHA-256-хэш ключа доступа в шестнадцатеричном виде.
    /// </summary>
    /// <param name="secretKey">Ключ доступа.</param>
    /// <returns>Хэш из 64 шестнадцатеричных символов.</returns>
    string ComputeKeyHash(string secretKey);

    /// <summary>
    /// Вычисляет SHA-256-хэш ключа идемпотентности в шестнадцатеричном виде.
    /// </summary>
    /// <param name="idempotencyKey">Значение заголовка <c>Idempotency-Key</c>.</param>
    /// <returns>Хэш из 64 шестнадцатеричных символов.</returns>
    string ComputeIdempotencyKeyHash(string idempotencyKey);

    /// <summary>
    /// Вычисляет HMAC-отпечаток содержимого запроса генерации.
    /// </summary>
    /// <param name="secret">Секрет.</param>
    /// <param name="passphrase">Кодовая фраза.</param>
    /// <param name="pepper">Серверный секрет для HMAC.</param>
    /// <returns>Отпечаток из 64 шестнадцатеричных символов.</returns>
    string ComputePayloadFingerprint(string secret, string passphrase, byte[] pepper);

    /// <summary>
    /// Детерминированно выводит ключ доступа из ключа идемпотентности и отпечатка запроса.
    /// </summary>
    /// <param name="idempotencyKey">Значение заголовка <c>Idempotency-Key</c>.</param>
    /// <param name="payloadFingerprint">Отпечаток содержимого запроса.</param>
    /// <param name="pepper">Серверный секрет для HMAC.</param>
    /// <returns>Ключ в формате base64url (256 бит).</returns>
    string DeriveIdempotentKey(string idempotencyKey, string payloadFingerprint, byte[] pepper);
}
