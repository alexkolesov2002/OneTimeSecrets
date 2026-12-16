using OneTimeSecrets.Application.Models;

namespace OneTimeSecrets.Application.Abstractions;

/// <summary>
/// Сценарии работы с одноразовыми секретами.
/// </summary>
public interface ISecretService
{
    /// <summary>
    /// Генерирует одноразовый секрет и возвращает ключ для его чтения.
    /// </summary>
    /// <param name="command">Параметры генерации.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Ключ доступа, срок жизни и признак идемпотентного повтора.</returns>
    Task<GenerateSecretResult> GenerateAsync(GenerateSecretCommand command, CancellationToken ct = default);

    /// <summary>
    /// Читает секрет по ключу и кодовой фразе ровно один раз.
    /// </summary>
    /// <param name="command">Параметры чтения.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Значение секрета.</returns>
    Task<ReadSecretResult> ReadAsync(ReadSecretCommand command, CancellationToken ct = default);
}
