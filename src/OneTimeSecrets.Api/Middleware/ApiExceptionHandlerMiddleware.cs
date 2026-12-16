using System.Text.Json;
using OneTimeSecrets.Api.Contracts;
using OneTimeSecrets.Application.Exceptions;

namespace OneTimeSecrets.Api.Middleware;

/// <summary>
/// Преобразует исключения прикладного слоя в единый JSON-ответ об ошибке с корректным HTTP-статусом.
/// </summary>
public sealed class ApiExceptionHandlerMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = ApiJson.Options;
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiExceptionHandlerMiddleware> _logger;

    /// <summary>
    /// Создаёт middleware.
    /// </summary>
    /// <param name="next">Следующий обработчик конвейера.</param>
    /// <param name="logger">Логгер.</param>
    public ApiExceptionHandlerMiddleware(RequestDelegate next, ILogger<ApiExceptionHandlerMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    /// <summary>
    /// Обрабатывает запрос и перехватывает исключения.
    /// </summary>
    /// <param name="context">Контекст HTTP-запроса.</param>
    /// <returns>Задача обработки запроса.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            await _next(context).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Клиент разорвал соединение — отвечать некому.
        }
        catch (BadHttpRequestException exception)
        {
            var isPayloadTooLarge = exception.StatusCode == StatusCodes.Status413PayloadTooLarge;
            _logger.LogDebug(
                "Некорректный HTTP-запрос {Method} {Path}: статус {StatusCode}.",
                context.Request.Method,
                SafePath(context),
                exception.StatusCode);
            await WriteErrorAsync(
                context,
                exception.StatusCode,
                isPayloadTooLarge ? "payload_too_large" : "bad_request",
                isPayloadTooLarge ? "Размер тела запроса превышает допустимый." : "Некорректный запрос.").ConfigureAwait(false);
        }
        catch (SecretServiceException exception)
        {
            var statusCode = MapStatusCode(exception);
            if (statusCode >= StatusCodes.Status500InternalServerError)
            {
                _logger.LogError(
                    exception,
                    "Ошибка при обработке {Method} {Path}: код {Code}, статус {StatusCode}.",
                    context.Request.Method,
                    SafePath(context),
                    exception.Code,
                    statusCode);
            }
            else
            {
                _logger.LogDebug(
                    "Ошибка запроса {Method} {Path}: код {Code}, статус {StatusCode}.",
                    context.Request.Method,
                    SafePath(context),
                    exception.Code,
                    statusCode);
            }

            await WriteErrorAsync(context, statusCode, exception.Code, exception.Message).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Необработанная ошибка при обработке {Method} {Path}.",
                context.Request.Method,
                SafePath(context));
            await WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                SecretErrorCodes.InternalError,
                "Внутренняя ошибка сервера.").ConfigureAwait(false);
        }
    }

    private static int MapStatusCode(SecretServiceException exception) => exception switch
    {
        RequestValidationException => StatusCodes.Status400BadRequest,
        InvalidPassphraseException => StatusCodes.Status401Unauthorized,
        SecretNotFoundException => StatusCodes.Status404NotFound,
        IdempotencyConflictException => StatusCodes.Status409Conflict,
        SecretUnavailableException => StatusCodes.Status410Gone,
        _ => StatusCodes.Status500InternalServerError,
    };

    /// <summary>
    /// Возвращает безопасное для логирования представление пути: ключ секрета заменяется шаблоном.
    /// </summary>
    private static string SafePath(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        const string secretPrefix = "/Secret/";
        if (!path.StartsWith(secretPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        var tail = path[secretPrefix.Length..];
        return tail.Equals("Generate", StringComparison.OrdinalIgnoreCase)
            ? "/Secret/Generate"
            : "/Secret/{secretKey}";
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        var body = JsonSerializer.Serialize(new ErrorResponse(message, code), JsonOptions);
        await context.Response.WriteAsync(body).ConfigureAwait(false);
    }
}
