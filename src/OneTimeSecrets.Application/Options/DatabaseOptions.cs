namespace OneTimeSecrets.Application.Options;

/// <summary>
/// Настройки выбора хранилища данных приложения.
/// </summary>
/// <remarks>
/// Поддерживаются два режима:
/// <list type="bullet">
/// <item><description><c>InMemory</c> — данные в памяти процесса (EF Core InMemory), SQL Server и Docker не нужны;
/// используется по умолчанию при локальном запуске <c>dotnet run</c>;</description></item>
/// <item><description><c>SqlServer</c> — «честный» SQL Server (EF Core SQL Server, миграции, SQL-скрипты);
/// включается в docker compose и при локальном запуске с реальным SQL Server.</description></item>
/// </list>
/// </remarks>
public sealed class DatabaseOptions
{
    /// <summary>
    /// Имя секции конфигурации.
    /// </summary>
    public const string SectionName = "Database";

    /// <summary>
    /// Значение <see cref="Provider"/> для хранения в памяти.
    /// </summary>
    public const string InMemoryProvider = "InMemory";

    /// <summary>
    /// Значение <see cref="Provider"/> для SQL Server.
    /// </summary>
    public const string SqlServerProvider = "SqlServer";

    /// <summary>
    /// Провайдер хранения: <c>InMemory</c> (по умолчанию) или <c>SqlServer</c>.
    /// </summary>
    public string Provider { get; set; } = InMemoryProvider;

    /// <summary>
    /// Имя in-memory хранилища (используется только при <see cref="Provider"/> = <c>InMemory</c>).
    /// </summary>
    public string InMemoryName { get; set; } = "OneTimeSecrets";

    /// <summary>
    /// Признак режима «в памяти» (без SQL Server).
    /// </summary>
    public bool IsInMemory => string.Equals(Provider, InMemoryProvider, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Признак режима SQL Server.
    /// </summary>
    public bool IsSqlServer => string.Equals(Provider, SqlServerProvider, StringComparison.OrdinalIgnoreCase);
}
