namespace OneTimeSecrets.Domain.Entities;

/// <summary>
/// Запись об использованном ключе идемпотентности запроса генерации секрета.
/// </summary>
/// <remarks>
/// Хранится только хэш <c>Idempotency-Key</c> и отпечаток содержимого запроса. Сам ключ
/// идемпотентности и параметры запроса в базе не сохраняются.
/// </remarks>
public sealed class IdempotencyRecord
{
    /// <summary>
    /// SHA-256-хэш значения заголовка <c>Idempotency-Key</c> в шестнадцатеричном виде. Первичный ключ.
    /// </summary>
    public string KeyHash { get; set; } = string.Empty;

    /// <summary>
    /// Отпечаток содержимого запроса (секрет + кодовая фраза), вычисленный через HMAC.
    /// Нужен, чтобы отличить повтор того же запроса от повторного использования ключа с другими данными.
    /// </summary>
    public string Fingerprint { get; set; } = string.Empty;

    /// <summary>
    /// Момент создания записи (UTC).
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// Момент, после которого запись считается устаревшей (UTC).
    /// </summary>
    public DateTimeOffset ExpiresAt { get; set; }
}
