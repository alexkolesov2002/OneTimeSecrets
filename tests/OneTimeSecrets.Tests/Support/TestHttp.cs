using System.Net;
using System.Text;
using System.Text.Json;

namespace OneTimeSecrets.Tests.Support;

/// <summary>
/// Ответ API в тестах: статус, тело и заголовки.
/// </summary>
/// <param name="Status">HTTP-статус.</param>
/// <param name="Body">Тело ответа.</param>
/// <param name="Headers">Заголовки ответа.</param>
public sealed record ApiResponse(HttpStatusCode Status, string Body, IReadOnlyDictionary<string, string> Headers)
{
    /// <summary>
    /// JSON-представление тела ответа.
    /// </summary>
    public JsonElement Json => JsonDocument.Parse(Body).RootElement.Clone();

    /// <summary>
    /// Машиночитаемый код ошибки, если он есть в ответе.
    /// </summary>
    public string? Code => Json.ValueKind == JsonValueKind.Object && Json.TryGetProperty("code", out var value)
        ? value.GetString()
        : null;
}

/// <summary>
/// Вспомогательные методы отправки HTTP-запросов в тестах.
/// </summary>
public static class TestHttp
{
    /// <summary>
    /// Отправляет POST-запрос с JSON-телом.
    /// </summary>
    /// <param name="client">HTTP-клиент.</param>
    /// <param name="url">Относительный URL.</param>
    /// <param name="body">Тело запроса (сериализуется в JSON).</param>
    /// <param name="idempotencyKey">Необязательный заголовок <c>Idempotency-Key</c>.</param>
    /// <returns>Ответ API.</returns>
    public static Task<ApiResponse> PostAsync(HttpClient client, string url, object? body = null, string? idempotencyKey = null)
    {
        return SendAsync(client, HttpMethod.Post, url, body, idempotencyKey);
    }

    /// <summary>
    /// Отправляет GET-запрос.
    /// </summary>
    /// <param name="client">HTTP-клиент.</param>
    /// <param name="url">Относительный URL.</param>
    /// <param name="idempotencyKey">Необязательный заголовок <c>Idempotency-Key</c>.</param>
    /// <returns>Ответ API.</returns>
    public static Task<ApiResponse> GetAsync(HttpClient client, string url, string? idempotencyKey = null)
    {
        return SendAsync(client, HttpMethod.Get, url, null, idempotencyKey);
    }

    /// <summary>
    /// Отправляет запрос и читает ответ.
    /// </summary>
    /// <param name="client">HTTP-клиент.</param>
    /// <param name="method">HTTP-метод.</param>
    /// <param name="url">Относительный URL.</param>
    /// <param name="body">Тело запроса или <see langword="null"/>.</param>
    /// <param name="idempotencyKey">Необязательный заголовок <c>Idempotency-Key</c>.</param>
    /// <param name="rawBody">Необработанное тело (для проверки некорректного JSON).</param>
    /// <returns>Ответ API.</returns>
    public static async Task<ApiResponse> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        object? body = null,
        string? idempotencyKey = null,
        string? rawBody = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (rawBody is not null)
        {
            request.Content = new StringContent(rawBody, Encoding.UTF8, "application/json");
        }
        else if (body is not null)
        {
            request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        }

        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        using var response = await client.SendAsync(request).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        var headers = response.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);

        return new ApiResponse(response.StatusCode, text, headers);
    }
}
