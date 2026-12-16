using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using OneTimeSecrets.Api;
using OneTimeSecrets.Api.Contracts;
using OneTimeSecrets.Api.Middleware;
using OneTimeSecrets.Api.Options;
using OneTimeSecrets.Application;
using OneTimeSecrets.Application.Exceptions;
using OneTimeSecrets.Infrastructure;
using OneTimeSecrets.Infrastructure.Initialization;
using OneTimeSecrets.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Ограничиваем размер тела запроса и убираем заголовок Server.
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 1024 * 1024; // 1 МБ: с запасом для секрета 64 КБ + JSON
    options.AddServerHeader = false;
});

// Слои приложения.
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);

// Контроллеры и единый формат ошибок валидации модели.
builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Encoder = ApiJson.Options.Encoder);
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Отключаем автоматическое преобразование 4xx-результатов в ProblemDetails,
    // чтобы все ошибки API приходили в едином формате { error, code } (см. UseStatusCodePages).
    options.SuppressMapClientErrors = true;

    options.InvalidModelStateResponseFactory = context =>
    {
        var messages = new List<string>();
        foreach (var pair in context.ModelState)
        {
            if (pair.Value is not { Errors.Count: > 0 })
            {
                continue;
            }

            var isJsonProblem = pair.Key is "$" or "request" or ""
                || pair.Value.Errors.Any(error =>
                    error.ErrorMessage.Contains("JSON", StringComparison.OrdinalIgnoreCase)
                    || error.ErrorMessage.Contains("Path:", StringComparison.OrdinalIgnoreCase));

            messages.Add(isJsonProblem
                ? "Некорректный JSON в теле запроса."
                : $"Некорректное значение параметра «{pair.Key}».");
        }

        var message = messages.Count > 0 ? string.Join(" ", messages.Distinct()) : "Некорректный запрос.";
        return new BadRequestObjectResult(new ErrorResponse(message, SecretErrorCodes.ValidationError));
    };
});

// Swagger/OpenAPI с XML-комментариями (на русском языке).
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc(
        "v1",
        new OpenApiInfo
        {
            Title = "OneTimeSecrets API",
            Version = "v1",
            Description =
                "API одноразовых секретов (тестовое задание): генерация секрета с кодовой фразой, " +
                "однократное чтение и идемпотентность. Дополнительно — SQL-задачи 2 и 3 через эндпоинты /api/sql. " +
                "Режим хранения: InMemory (по умолчанию, без Docker и SQL Server) или SQL Server (docker compose).",
        });

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
    }
});

// Ограничение частоты запросов к API секретов (по IP).
builder.Services.Configure<RateLimitingOptions>(
    builder.Configuration.GetSection(RateLimitingOptions.SectionName));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimitPolicies.PerIp, httpContext =>
    {
        // Настройки читаются из DI в момент запроса, поэтому конфигурация (и тестовые переопределения)
        // применяется целиком.
        var configured = httpContext.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = configured.PermitLimit,
                Window = TimeSpan.FromSeconds(configured.WindowSeconds),
                QueueLimit = configured.QueueLimit,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                AutoReplenishment = true,
            });
    });

    options.OnRejected = async (context, token) =>
    {
        var configured = context.HttpContext.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
        var retryAfter = TimeSpan.FromSeconds(configured.WindowSeconds);
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var leaseRetryAfter))
        {
            retryAfter = leaseRetryAfter;
        }

        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        response.ContentType = "application/json; charset=utf-8";
        response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);

        var body = JsonSerializer.Serialize(
            new ErrorResponse("Слишком много запросов. Повторите позже.", SecretErrorCodes.TooManyRequests),
            ApiJson.Options);
        await response.WriteAsync(body, token);
    };
});

var app = builder.Build();

var rateLimitingOptions = app.Services.GetRequiredService<IOptions<RateLimitingOptions>>().Value;

// Базовая защита и единая обработка ошибок.
app.UseMiddleware<ApiExceptionHandlerMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

// Единый JSON-формат для 404/405/415/413, которые формируются инфраструктурой ASP.NET Core.
app.UseStatusCodePages(async context =>
{
    var response = context.HttpContext.Response;
    string? code = null;
    string? message = null;

    switch (response.StatusCode)
    {
        case StatusCodes.Status404NotFound:
            code = "not_found";
            message = "Маршрут не найден.";
            break;
        case StatusCodes.Status405MethodNotAllowed:
            code = "method_not_allowed";
            message = "HTTP-метод не поддерживается для этого маршрута.";
            break;
        case StatusCodes.Status415UnsupportedMediaType:
            code = "unsupported_media_type";
            message = "Неподдерживаемый тип содержимого. Ожидается application/json.";
            break;
        case StatusCodes.Status413PayloadTooLarge:
            code = "payload_too_large";
            message = "Размер тела запроса превышает допустимый.";
            break;
    }

    if (code is null || message is null)
    {
        return;
    }

    response.ContentType = "application/json; charset=utf-8";
    await response.WriteAsync(JsonSerializer.Serialize(new ErrorResponse(message, code), ApiJson.Options));
});

app.UseRouting();
if (rateLimitingOptions.Enabled)
{
    app.UseRateLimiter();
}

// Swagger UI: http://localhost:5080/swagger
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "OneTimeSecrets API v1");
    options.DocumentTitle = "OneTimeSecrets API — Swagger";
    options.RoutePrefix = "swagger";
});

app.MapControllers();
app.MapGet("/", () => Results.Redirect("/swagger"))
    .WithSummary("Редирект на Swagger UI")
    .WithTags("Служебные");

// Проверки работоспособности.
app.MapGet("/health/live", () => Results.Ok(new { status = "ok" }))
    .WithSummary("Проверка живости процесса")
    .WithTags("Служебные")
    .Produces(StatusCodes.Status200OK);

app.MapGet("/health/ready", async (SecretDbContext db, CancellationToken ct) =>
{
    try
    {
        return await db.Database.CanConnectAsync(ct)
            ? Results.Ok(new { status = "ok" })
            : Results.Json(new { status = "unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (Exception)
    {
        return Results.Json(new { status = "unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
})
    .WithSummary("Проверка готовности: подключение к базе данных")
    .WithTags("Служебные")
    .Produces(StatusCodes.Status200OK)
    .Produces(StatusCodes.Status503ServiceUnavailable);

// Инициализация БД: в режиме SQL Server — миграции и SQL-скрипты (схема, демо-данные, представление People);
// в режиме InMemory — только проверка/создание in-memory хранилища (SQL Server не требуется).
using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
    await initializer.InitializeAsync();
}

app.Run();

/// <summary>
/// Точка входа приложения; объявлена partial, чтобы интеграционные тесты могли использовать <c>WebApplicationFactory&lt;Program&gt;</c>.
/// </summary>
public partial class Program
{
}
