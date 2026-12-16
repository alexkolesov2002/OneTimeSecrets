using System.Text.Json.Serialization;

namespace OneTimeSecrets.Api.Contracts;

/// <summary>
/// Запрос на генерацию одноразового секрета.
/// </summary>
public sealed class GenerateSecretRequest
{
    /// <summary>
    /// Секрет, который нужно сохранить.
    /// </summary>
    [JsonPropertyName("secret")]
    public string? Secret { get; set; }

    /// <summary>
    /// Кодовая фраза для открытия секрета.
    /// </summary>
    [JsonPropertyName("passphrase")]
    public string? Passphrase { get; set; }
}

/// <summary>
/// Запрос на чтение одноразового секрета.
/// </summary>
public sealed class ReadSecretRequest
{
    /// <summary>
    /// Кодовая фраза для открытия секрета.
    /// </summary>
    [JsonPropertyName("passphrase")]
    public string? Passphrase { get; set; }
}

/// <summary>
/// Ответ на генерацию секрета.
/// </summary>
public sealed class GenerateSecretResponse
{
    /// <summary>
    /// Создаёт ответ.
    /// </summary>
    /// <param name="secretKey">Ключ для однократного чтения секрета.</param>
    /// <param name="expiresAt">Момент истечения срока жизни секрета.</param>
    public GenerateSecretResponse(string secretKey, DateTimeOffset expiresAt)
    {
        SecretKey = secretKey;
        ExpiresAt = expiresAt;
    }

    /// <summary>
    /// Ключ для однократного чтения секрета.
    /// </summary>
    [JsonPropertyName("secret_key")]
    public string SecretKey { get; }

    /// <summary>
    /// Момент, после которого секрет перестанет быть доступен (UTC, ISO 8601).
    /// </summary>
    [JsonPropertyName("expires_at")]
    public DateTimeOffset ExpiresAt { get; }
}

/// <summary>
/// Ответ на чтение секрета.
/// </summary>
public sealed class ReadSecretResponse
{
    /// <summary>
    /// Создаёт ответ.
    /// </summary>
    /// <param name="secret">Значение секрета.</param>
    public ReadSecretResponse(string secret)
    {
        Secret = secret;
    }

    /// <summary>
    /// Значение секрета.
    /// </summary>
    [JsonPropertyName("secret")]
    public string Secret { get; }
}

/// <summary>
/// Единый формат ошибки API.
/// </summary>
public sealed class ErrorResponse
{
    /// <summary>
    /// Создаёт описание ошибки.
    /// </summary>
    /// <param name="error">Человекочитаемое описание.</param>
    /// <param name="code">Машиночитаемый код.</param>
    public ErrorResponse(string error, string code)
    {
        Error = error;
        Code = code;
    }

    /// <summary>
    /// Человекочитаемое описание ошибки.
    /// </summary>
    [JsonPropertyName("error")]
    public string Error { get; }

    /// <summary>
    /// Машиночитаемый код ошибки.
    /// </summary>
    [JsonPropertyName("code")]
    public string Code { get; }
}
