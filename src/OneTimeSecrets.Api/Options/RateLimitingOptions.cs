namespace OneTimeSecrets.Api.Options;

/// <summary>
/// Настройки ограничения частоты запросов (rate limiting).
/// </summary>
public sealed class RateLimitingOptions
{
    /// <summary>
    /// Имя секции конфигурации.
    /// </summary>
    public const string SectionName = "RateLimiting";

    /// <summary>
    /// Включено ли ограничение частоты запросов. В тестах обычно отключается.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Число запросов к API секретов с одного IP за окно.
    /// </summary>
    public int PermitLimit { get; set; } = 300;

    /// <summary>
    /// Длина окна в секундах.
    /// </summary>
    public int WindowSeconds { get; set; } = 60;

    /// <summary>
    /// Размер очереди ожидания сверх лимита (0 — сразу отклонять).
    /// </summary>
    public int QueueLimit { get; set; }
}
