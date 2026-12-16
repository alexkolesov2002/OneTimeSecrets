namespace OneTimeSecrets.Application.Exceptions;

/// <summary>
/// Машиночитаемые коды ошибок сервиса секретов.
/// </summary>
public static class SecretErrorCodes
{
    /// <summary>Ошибка валидации входных данных.</summary>
    public const string ValidationError = "validation_error";

    /// <summary>Секрет не найден по указанному ключу.</summary>
    public const string SecretNotFound = "secret_not_found";

    /// <summary>Неверная кодовая фраза.</summary>
    public const string InvalidPassphrase = "invalid_passphrase";

    /// <summary>Секрет уже был прочитан.</summary>
    public const string SecretUsed = "secret_used";

    /// <summary>Срок жизни секрета истёк.</summary>
    public const string SecretExpired = "secret_expired";

    /// <summary>Секрет заблокирован после превышения числа попыток.</summary>
    public const string SecretBurned = "secret_burned";

    /// <summary>Исчерпан лимит неверных попыток ввода кодовой фразы.</summary>
    public const string TooManyAttempts = "too_many_attempts";

    /// <summary>Ключ идемпотентности уже использован с другим содержимым запроса.</summary>
    public const string IdempotencyConflict = "idempotency_conflict";

    /// <summary>Внутренняя ошибка сервера.</summary>
    public const string InternalError = "internal_error";

    /// <summary>Слишком много запросов (rate limiting).</summary>
    public const string TooManyRequests = "too_many_requests";
}

/// <summary>
/// Базовое исключение прикладного слоя с машиночитаемым кодом ошибки.
/// </summary>
public abstract class SecretServiceException : Exception
{
    /// <summary>
    /// Создаёт исключение с кодом и сообщением.
    /// </summary>
    /// <param name="code">Машиночитаемый код ошибки.</param>
    /// <param name="message">Человекочитаемое описание для клиента.</param>
    protected SecretServiceException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    /// <summary>
    /// Машиночитаемый код ошибки, который возвращается клиенту вместе с HTTP-статусом.
    /// </summary>
    public string Code { get; }
}

/// <summary>
/// Ошибка валидации входных данных запроса.
/// </summary>
public sealed class RequestValidationException : SecretServiceException
{
    /// <summary>
    /// Создаёт исключение валидации.
    /// </summary>
    /// <param name="message">Описание ошибки для клиента.</param>
    /// <param name="code">Код ошибки; по умолчанию <see cref="SecretErrorCodes.ValidationError"/>.</param>
    public RequestValidationException(string message, string code = SecretErrorCodes.ValidationError)
        : base(code, message)
    {
    }
}

/// <summary>
/// Секрет с указанным ключом не найден.
/// </summary>
public sealed class SecretNotFoundException : SecretServiceException
{
    /// <summary>
    /// Создаёт исключение о ненайденном секрете.
    /// </summary>
    public SecretNotFoundException()
        : base(SecretErrorCodes.SecretNotFound, "Секрет с указанным ключом не найден.")
    {
    }
}

/// <summary>
/// Введена неверная кодовая фраза.
/// </summary>
public sealed class InvalidPassphraseException : SecretServiceException
{
    /// <summary>
    /// Создаёт исключение о неверной кодовой фразе.
    /// </summary>
    public InvalidPassphraseException()
        : base(SecretErrorCodes.InvalidPassphrase, "Неверная кодовая фраза.")
    {
    }
}

/// <summary>
/// Секрет недоступен: прочитан, истёк или сгорел.
/// </summary>
public sealed class SecretUnavailableException : SecretServiceException
{
    /// <summary>
    /// Создаёт исключение о недоступности секрета.
    /// </summary>
    /// <param name="code">Код причины: <see cref="SecretErrorCodes.SecretUsed"/>,
    /// <see cref="SecretErrorCodes.SecretExpired"/>, <see cref="SecretErrorCodes.SecretBurned"/>
    /// или <see cref="SecretErrorCodes.TooManyAttempts"/>.</param>
    /// <param name="message">Описание для клиента.</param>
    public SecretUnavailableException(string code, string message)
        : base(code, message)
    {
    }
}

/// <summary>
/// Ключ идемпотентности уже использован с другим содержимым запроса.
/// </summary>
public sealed class IdempotencyConflictException : SecretServiceException
{
    /// <summary>
    /// Создаёт исключение о конфликте идемпотентности.
    /// </summary>
    public IdempotencyConflictException()
        : base(
            SecretErrorCodes.IdempotencyConflict,
            "Ключ идемпотентности уже использован с другими параметрами запроса.")
    {
    }
}

/// <summary>
/// Нарушение уникальности в хранилище (гонка параллельных запросов).
/// </summary>
/// <remarks>
/// Инфраструктурный слой транслирует исключение уникального индекса SQL Server в этот тип,
/// чтобы прикладной слой мог обработать гонку, не завися от конкретной СУБД.
/// </remarks>
public sealed class DuplicateKeyException : Exception
{
    /// <summary>
    /// Создаёт исключение о нарушении уникальности.
    /// </summary>
    /// <param name="message">Описание ошибки.</param>
    /// <param name="innerException">Исходное исключение.</param>
    public DuplicateKeyException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
