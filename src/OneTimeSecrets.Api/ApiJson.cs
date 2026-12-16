using System.Text.Encodings.Web;
using System.Text.Json;

namespace OneTimeSecrets.Api;

/// <summary>
/// Общие настройки сериализации JSON для API.
/// </summary>
public static class ApiJson
{
    /// <summary>
    /// Настройки сериализации по умолчанию.
    /// </summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
