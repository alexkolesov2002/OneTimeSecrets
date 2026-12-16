namespace OneTimeSecrets.Api;

/// <summary>
/// Имена политик ограничения частоты запросов.
/// </summary>
public static class RateLimitPolicies
{
    /// <summary>
    /// Политика «не более N запросов в минуту с одного IP».
    /// </summary>
    public const string PerIp = "per-ip";
}
