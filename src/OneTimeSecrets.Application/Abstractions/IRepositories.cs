using OneTimeSecrets.Domain.Entities;

namespace OneTimeSecrets.Application.Abstractions;

/// <summary>
/// Доступ к хранилищу одноразовых секретов.
/// </summary>
public interface ISecretRepository
{
    /// <summary>
    /// Находит секрет по хэшу ключа доступа без отслеживания изменений.
    /// </summary>
    /// <param name="keyHash">SHA-256-хэш ключа доступа.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Запись секрета или <see langword="null"/>.</returns>
    Task<Secret?> FindByKeyHashAsync(string keyHash, CancellationToken ct);

    /// <summary>
    /// Находит секрет по хэшу ключа доступа с отслеживанием изменений (для обновления записи).
    /// </summary>
    /// <param name="keyHash">SHA-256-хэш ключа доступа.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Отслеживаемая запись секрета или <see langword="null"/>.</returns>
    Task<Secret?> FindTrackedByKeyHashAsync(string keyHash, CancellationToken ct);

    /// <summary>
    /// Добавляет новую запись секрета.
    /// </summary>
    /// <param name="secret">Запись секрета.</param>
    /// <param name="ct">Токен отмены.</param>
    Task AddAsync(Secret secret, CancellationToken ct);

    /// <summary>
    /// Сохраняет изменения существующей записи секрета.
    /// </summary>
    /// <param name="ct">Токен отмены.</param>
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>
    /// Атомарно переводит активный секрет в состояние «прочитан».
    /// </summary>
    /// <param name="keyHash">SHA-256-хэш ключа доступа.</param>
    /// <param name="consumedAt">Момент чтения (UTC).</param>
    /// <param name="idempotencyKeyHash">Хэш ключа идемпотентности, если он передан.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns><see langword="true"/>, если именно этот вызов прочитал секрет.</returns>
    Task<bool> TryConsumeAsync(string keyHash, DateTimeOffset consumedAt, string? idempotencyKeyHash, CancellationToken ct);

    /// <summary>
    /// Атомарно увеличивает счётчик неудачных попыток и при достижении лимита «сжигает» секрет.
    /// </summary>
    /// <param name="keyHash">SHA-256-хэш ключа доступа.</param>
    /// <param name="maxAttempts">Максимум неудачных попыток.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns><see langword="true"/>, если счётчик был увеличен.</returns>
    Task<bool> RegisterFailedAttemptAsync(string keyHash, int maxAttempts, CancellationToken ct);

    /// <summary>
    /// Удаляет записи секретов, срок жизни которых истёк не позже указанного момента.
    /// </summary>
    /// <param name="cutoff">Граница удаления: удаляются записи с <c>ExpiresAt &lt;= cutoff</c>.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Количество удалённых записей.</returns>
    Task<int> DeleteExpiredAsync(DateTimeOffset cutoff, CancellationToken ct);
}

/// <summary>
/// Доступ к записям ключей идемпотентности генерации.
/// </summary>
public interface IIdempotencyRepository
{
    /// <summary>
    /// Находит запись по хэшу ключа идемпотентности без отслеживания изменений.
    /// </summary>
    /// <param name="keyHash">SHA-256-хэш ключа идемпотентности.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Запись или <see langword="null"/>.</returns>
    Task<IdempotencyRecord?> FindAsync(string keyHash, CancellationToken ct);

    /// <summary>
    /// Находит запись по хэшу ключа идемпотентности с отслеживанием изменений (для обновления).
    /// </summary>
    /// <param name="keyHash">SHA-256-хэш ключа идемпотентности.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Отслеживаемая запись или <see langword="null"/>.</returns>
    Task<IdempotencyRecord?> FindTrackedAsync(string keyHash, CancellationToken ct);

    /// <summary>
    /// Добавляет новую запись.
    /// </summary>
    /// <param name="record">Запись.</param>
    /// <param name="ct">Токен отмены.</param>
    Task AddAsync(IdempotencyRecord record, CancellationToken ct);

    /// <summary>
    /// Сохраняет изменения существующей записи.
    /// </summary>
    /// <param name="ct">Токен отмены.</param>
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>
    /// Удаляет устаревшие записи.
    /// </summary>
    /// <param name="now">Текущий момент (UTC).</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Количество удалённых записей.</returns>
    Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken ct);
}

/// <summary>
/// Доступ к служебным настройкам сервера.
/// </summary>
public interface IServerSettingsRepository
{
    /// <summary>
    /// Возвращает серверный «перец» для HMAC, создавая его при первом обращении.
    /// </summary>
    /// <returns>32 случайных байта, которые переживают перезапуск сервера.</returns>
    Task<byte[]> GetOrCreatePepperAsync(CancellationToken ct);
}

/// <summary>
/// Выполняет несколько операций хранилища в одной транзакции.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Выполняет операцию в транзакции базы данных.
    /// </summary>
    /// <typeparam name="T">Тип результата.</typeparam>
    /// <param name="operation">Операция, использующая репозитории в рамках текущей транзакции.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Результат операции.</returns>
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct);
}
