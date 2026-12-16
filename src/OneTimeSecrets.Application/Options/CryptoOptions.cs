namespace OneTimeSecrets.Application.Options;

/// <summary>
/// Настройки криптографии.
/// </summary>
public sealed class CryptoOptions
{
    /// <summary>
    /// Имя секции конфигурации.
    /// </summary>
    public const string SectionName = "Crypto";

    /// <summary>
    /// Количество итераций PBKDF2-HMAC-SHA256 при выводе ключа из кодовой фразы.
    /// </summary>
    /// <remarks>
    /// Чем больше значение, тем дороже перебор кодовой фразы. По умолчанию 210 000 итераций
    /// (рекомендация OWASP для PBKDF2-HMAC-SHA256). В тестах значение уменьшается для скорости.
    /// </remarks>
    public int Pbkdf2Iterations { get; set; } = 210_000;
}
