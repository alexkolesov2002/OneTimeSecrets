namespace OneTimeSecrets.Application.Options;

/// <summary>
/// Настройки времени жизни секретов и ограничений запросов.
/// </summary>
public sealed class SecretsOptions
{
    /// <summary>
    /// Имя секции конфигурации.
    /// </summary>
    public const string SectionName = "Secrets";

    /// <summary>
    /// Время жизни секрета в минутах. По истечении секрет недоступен для чтения.
    /// </summary>
    public int TtlMinutes { get; set; } = 24 * 60;

    /// <summary>
    /// Сколько минут после истечения срока жизни хранить запись до физического удаления.
    /// Нужно, чтобы истёкший секрет какое-то время отвечал <c>410 secret_expired</c>, а не 404.
    /// </summary>
    public int ExpiredRetentionMinutes { get; set; } = 24 * 60;

    /// <summary>
    /// Максимальное число неудачных попыток ввода кодовой фразы, после которого секрет сгорает.
    /// </summary>
    public int MaxFailedAttempts { get; set; } = 10;

    /// <summary>
    /// Максимальная длина секрета в символах.
    /// </summary>
    public int MaxSecretLength { get; set; } = 64 * 1024;

    /// <summary>
    /// Максимальная длина кодовой фразы в символах.
    /// </summary>
    public int MaxPassphraseLength { get; set; } = 1024;

    /// <summary>
    /// Максимальная длина заголовка <c>Idempotency-Key</c> в символах.
    /// </summary>
    public int MaxIdempotencyKeyLength { get; set; } = 256;

    /// <summary>
    /// Включён ли фоновый сборщик истёкших секретов.
    /// </summary>
    public bool CleanupEnabled { get; set; } = true;

    /// <summary>
    /// Интервал работы сборщика истёкших записей в секундах.
    /// </summary>
    public int CleanupIntervalSeconds { get; set; } = 300;
}
