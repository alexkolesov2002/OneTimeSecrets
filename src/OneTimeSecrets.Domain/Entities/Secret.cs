namespace OneTimeSecrets.Domain.Entities;

/// <summary>
/// Состояние одноразового секрета.
/// </summary>
public enum SecretState
{
    /// <summary>
    /// Секрет активен и может быть прочитан один раз.
    /// </summary>
    Active = 1,

    /// <summary>
    /// Секрет успешно прочитан и больше недоступен.
    /// </summary>
    Consumed = 2,

    /// <summary>
    /// Секрет заблокирован после исчерпания попыток ввода кодовой фразы.
    /// </summary>
    Burned = 3,
}

/// <summary>
/// Запись одноразового секрета в хранилище.
/// </summary>
/// <remarks>
/// Секрет хранится только в зашифрованном виде. Ключ шифрования выводится из кодовой фразы
/// (PBKDF2) и в базе не сохраняется, поэтому восстановить секрет без кодовой фразы нельзя.
/// Вместо самого <c>secret_key</c> хранится только его SHA-256-хэш.
/// </remarks>
public sealed class Secret
{
    /// <summary>
    /// SHA-256-хэш ключа доступа (<c>secret_key</c>) в шестнадцатеричном виде. Первичный ключ записи.
    /// </summary>
    public string KeyHash { get; set; } = string.Empty;

    /// <summary>
    /// Случайная соль для вывода ключа шифрования из кодовой фразы (PBKDF2).
    /// </summary>
    public byte[] Salt { get; set; } = [];

    /// <summary>
    /// Случайный nonce для AES-GCM.
    /// </summary>
    public byte[] Nonce { get; set; } = [];

    /// <summary>
    /// Зашифрованный секрет (AES-256-GCM).
    /// </summary>
    public byte[] Ciphertext { get; set; } = [];

    /// <summary>
    /// Тег аутентификации AES-GCM; проверяет и кодовую фразу, и целостность данных.
    /// </summary>
    public byte[] Tag { get; set; } = [];

    /// <summary>
    /// Момент создания записи (UTC).
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// Момент, после которого секрет считается истёкшим (UTC).
    /// </summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>
    /// Текущее состояние секрета.
    /// </summary>
    public SecretState State { get; set; } = SecretState.Active;

    /// <summary>
    /// Количество неудачных попыток ввода кодовой фразы.
    /// </summary>
    public int FailedAttempts { get; set; }

    /// <summary>
    /// Момент успешного чтения секрета (UTC), если он уже был прочитан.
    /// </summary>
    public DateTimeOffset? ConsumedAt { get; set; }

    /// <summary>
    /// Хэш <c>Idempotency-Key</c>, с которым секрет был успешно прочитан.
    /// Позволяет безопасно повторить то же чтение при сетевом сбое.
    /// </summary>
    public string? ConsumedWithIdempotencyKeyHash { get; set; }

    /// <summary>
    /// Отпечаток содержимого запроса генерации (HMAC), использованный для детерминированного
    /// вывода <c>secret_key</c> при идемпотентной генерации.
    /// </summary>
    public string? IdempotencyFingerprint { get; set; }
}
