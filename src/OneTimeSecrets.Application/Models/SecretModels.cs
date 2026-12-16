namespace OneTimeSecrets.Application.Models;

/// <summary>
/// Команда генерации одноразового секрета.
/// </summary>
/// <param name="Secret">Секрет, который нужно сохранить.</param>
/// <param name="Passphrase">Кодовая фраза для открытия секрета.</param>
/// <param name="IdempotencyKey">Необязательный ключ идемпотентности из заголовка <c>Idempotency-Key</c>.</param>
public sealed record GenerateSecretCommand(string? Secret, string? Passphrase, string? IdempotencyKey);

/// <summary>
/// Команда чтения одноразового секрета.
/// </summary>
/// <param name="SecretKey">Ключ, полученный при генерации.</param>
/// <param name="Passphrase">Кодовая фраза.</param>
/// <param name="IdempotencyKey">Необязательный ключ идемпотентности из заголовка <c>Idempotency-Key</c>.</param>
public sealed record ReadSecretCommand(string? SecretKey, string? Passphrase, string? IdempotencyKey);

/// <summary>
/// Результат генерации секрета.
/// </summary>
/// <param name="SecretKey">Ключ для однократного чтения секрета.</param>
/// <param name="ExpiresAt">Момент, когда секрет перестанет быть доступен.</param>
/// <param name="IsReplay">Признак того, что ответ повторён по ключу идемпотентности.</param>
public sealed record GenerateSecretResult(string SecretKey, DateTimeOffset ExpiresAt, bool IsReplay);

/// <summary>
/// Результат чтения секрета.
/// </summary>
/// <param name="Secret">Значение секрета.</param>
/// <param name="IsReplay">Признак идемпотентного повтора чтения (тот же <c>Idempotency-Key</c>).</param>
public sealed record ReadSecretResult(string Secret, bool IsReplay = false);

/// <summary>
/// Строка результата SQL-задачи 2: член семьи и потраченная им сумма.
/// </summary>
/// <param name="Id">Идентификатор члена семьи.</param>
/// <param name="Name">Имя члена семьи.</param>
/// <param name="TotalSpent">Сумма покупок за год.</param>
public sealed record FamilySpendingItem(int Id, string Name, long TotalSpent);

/// <summary>
/// Строка результата SQL-задачи 3: полное имя человека из представления <c>People</c>.
/// </summary>
/// <param name="FullName">Имя в формате «Фамилия Имя Отчество» или «Фамилия Имя».</param>
public sealed record PersonItem(string FullName);

/// <summary>
/// Значения по умолчанию и границы для демонстрационных SQL-эндпоинтов.
/// </summary>
public static class SqlDemoDefaults
{
    /// <summary>
    /// Год по умолчанию для SQL-задачи 2.
    /// </summary>
    public const int DefaultYear = 2005;

    /// <summary>
    /// Минимально допустимый год для SQL-эндпоинта.
    /// </summary>
    public const int MinYear = 1900;

    /// <summary>
    /// Максимально допустимый год для SQL-эндпоинта.
    /// </summary>
    public const int MaxYear = 2999;
}
