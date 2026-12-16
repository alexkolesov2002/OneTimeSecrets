namespace OneTimeSecrets.Domain.Entities;

/// <summary>
/// Служебные настройки сервера, которые должны переживать перезапуск.
/// <remarks>ИМИТАЦИФЯ СЕКРЕТНЫХ ПЕРЕМЕННЫХ ОКРУЖЕНИЯ</remarks>
/// </summary>
public sealed class ServerSetting
{
    /// <summary>
    /// Идентификатор единственной строки настроек.
    /// </summary>
    public int Id { get; set; } = 1;

    /// <summary>
    /// Случайный серверный «перец» (32 байта), используемый в HMAC при идемпотентной генерации.
    /// </summary>
    public byte[] IdempotencyPepper { get; set; } = [];
}
