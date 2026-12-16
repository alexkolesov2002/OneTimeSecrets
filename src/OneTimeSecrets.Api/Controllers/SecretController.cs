using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OneTimeSecrets.Api.Contracts;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Application.Models;

namespace OneTimeSecrets.Api.Controllers;
// НЕ БАГ А ФИЧА, ПО ОДНОМУ И ТОМУ ЖЕ КЛЮЧУ Idempotency-Key МОЖНО ПОЛУЧИТЬ СЕКРЕТНОЕ СЛОВО НЕСКОЛЬКО РАЗ.
/// <summary>
/// HTTP API одноразовых секретов.
/// </summary>
[ApiController]
[Route("Secret")]
[Produces("application/json")]
//Атрибут что бы наши ключики не брали боты
[EnableRateLimiting(RateLimitPolicies.PerIp)]
public sealed class SecretController : ControllerBase
{
    private readonly ISecretService _secretService;

    /// <summary>
    /// Создаёт контроллер.
    /// </summary>
    /// <param name="secretService">Сервис секретов.</param>
    public SecretController(ISecretService secretService)
    {
        _secretService = secretService;
    }

    /// <summary>
    /// Создаёт одноразовый секрет и возвращает ключ для его однократного чтения.
    /// </summary>
    /// <param name="request">Секрет и кодовая фраза.</param>
    /// <param name="idempotencyKey">Необязательный ключ идемпотентности.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Ключ доступа и срок жизни секрета.</returns>
    [HttpPost("Generate")]
    [ProducesResponseType(typeof(GenerateSecretResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<GenerateSecretResponse>> Generate(
        [FromBody] GenerateSecretRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var result = await _secretService
            .GenerateAsync(new GenerateSecretCommand(request.Secret, request.Passphrase, idempotencyKey), ct)
            .ConfigureAwait(false);

        if (result.IsReplay)
        {
            Response.Headers["Idempotent-Replayed"] = "true";
        }

        return StatusCode(StatusCodes.Status201Created, new GenerateSecretResponse(result.SecretKey, result.ExpiresAt));
    }

    /// <summary>
    /// Читает секрет по ключу и кодовой фразе. Секрет доступен только один раз.
    /// </summary>
    /// <remarks>
    /// Тело запроса: <c>{ "passphrase": "..." }</c>.
    /// Повторное чтение без <c>Idempotency-Key</c> вернёт 410. Если передать тот же <c>Idempotency-Key</c>,
    /// что и при успешном чтении, — вернётся тот же секрет (безопасный ретрай при сетевом сбое).
    /// </remarks>
    /// <param name="secretKey">Ключ доступа из ответа <c>/Secret/Generate</c>.</param>
    /// <param name="request">Кодовая фраза.</param>
    /// <param name="idempotencyKey">Необязательный ключ идемпотентности.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Значение секрета.</returns>
    [HttpPost("{secretKey}")]
    [ProducesResponseType(typeof(ReadSecretResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ReadSecretResponse>> Read(
        [FromRoute] string secretKey,
        [FromBody] ReadSecretRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var result = await _secretService
            .ReadAsync(new ReadSecretCommand(secretKey, request.Passphrase, idempotencyKey), ct)
            .ConfigureAwait(false);

        if (result.IsReplay)
        {
            Response.Headers["Idempotent-Replayed"] = "true";
        }

        return Ok(new ReadSecretResponse(result.Secret));
    }

    /// <summary>
    /// Читает секрет по ключу и кодовой фразе, переданной в query-параметре.
    /// </summary>
    /// <remarks>
    /// Альтернатива POST-запросу для удобства ручной проверки. Семантика та же: секрет читается один раз;
    /// поддерживается <c>Idempotency-Key</c>. Предпочтительным является POST, так как кодовая фраза
    /// в URL может попасть в логи прокси-серверов.
    /// </remarks>
    /// <param name="secretKey">Ключ доступа из ответа <c>/Secret/Generate</c>.</param>
    /// <param name="passphrase">Кодовая фраза.</param>
    /// <param name="idempotencyKey">Необязательный ключ идемпотентности.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Значение секрета.</returns>
    [HttpGet("{secretKey}")]
    [ProducesResponseType(typeof(ReadSecretResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ReadSecretResponse>> ReadByQuery(
        [FromRoute] string secretKey,
        [FromQuery] string? passphrase,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var result = await _secretService
            .ReadAsync(new ReadSecretCommand(secretKey, passphrase, idempotencyKey), ct)
            .ConfigureAwait(false);

        if (result.IsReplay)
        {
            Response.Headers["Idempotent-Replayed"] = "true";
        }

        return Ok(new ReadSecretResponse(result.Secret));
    }
}
