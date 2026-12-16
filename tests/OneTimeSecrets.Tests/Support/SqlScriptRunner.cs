using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace OneTimeSecrets.Tests.Support;

/// <summary>
/// Результат выполнения SQL-скрипта: последний набор строк, который вернул скрипт.
/// </summary>
/// <param name="Columns">Имена колонок.</param>
/// <param name="Rows">Строки результата.</param>
public sealed record SqlResultSet(string[] Columns, IReadOnlyList<object?[]> Rows);

/// <summary>
/// Выполняет SQL-скрипты как самостоятельные файлы (с разбиением по <c>GO</c>),
/// чтобы проверять их целостность без участия API.
/// </summary>
public static class SqlScriptRunner
{
    /// <summary>
    /// Путь к SQL-скрипту в выходной папке тестов (<c>Sql/...</c>).
    /// </summary>
    /// <param name="parts">Части пути относительно папки <c>Sql</c>.</param>
    /// <returns>Абсолютный путь к файлу.</returns>
    public static string SqlPath(params string[] parts)
    {
        var segments = new List<string> { AppContext.BaseDirectory, "Sql" };
        segments.AddRange(parts);
        return Path.Combine(segments.ToArray());
    }

    /// <summary>
    /// Разбивает скрипт на батчи по строкам <c>GO</c>.
    /// </summary>
    /// <param name="script">Текст скрипта.</param>
    /// <returns>Непустые батчи в порядке следования.</returns>
    /// <remarks>
    /// Переводы строк нормализуются к LF, BOM в начале отбрасывается: на Windows git
    /// с <c>core.autocrlf=true</c> отдаёт файлы с CRLF, и без нормализации строка <c>GO</c>
    /// не распознавалась бы как разделитель батчей.
    /// </remarks>
    public static string[] SplitBatches(string script)
    {
        ArgumentNullException.ThrowIfNull(script);

        var normalized = script
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .TrimStart('\uFEFF');

        return Regex.Split(normalized, @"^[ \t]*GO[ \t]*(?:--.*)?$", RegexOptions.Multiline | RegexOptions.IgnoreCase)
            .Select(batch => batch.Trim())
            .Where(batch => batch.Length > 0)
            .ToArray();
    }

    /// <summary>
    /// Выполняет скрипт целиком и возвращает последний результат <c>SELECT</c>.
    /// </summary>
    /// <param name="connectionString">Строка подключения к БД, в которой выполняется скрипт.</param>
    /// <param name="script">Текст скрипта.</param>
    /// <returns>Последний набор строк, который вернул скрипт.</returns>
    public static async Task<SqlResultSet> ExecuteScriptAsync(string connectionString, string script)
    {
        SqlResultSet? last = null;
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync().ConfigureAwait(false);

        foreach (var batch in SplitBatches(script))
        {
            await using var command = connection.CreateCommand();
            command.CommandText = batch;
            command.CommandTimeout = 120;

            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
            if (reader.FieldCount > 0)
            {
                var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
                var rows = new List<object?[]>();
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    var values = new object?[reader.FieldCount];
                    for (var i = 0; i < reader.FieldCount; i++)
                    {
                        values[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    }

                    rows.Add(values);
                }

                last = new SqlResultSet(columns, rows);
            }

            while (await reader.NextResultAsync().ConfigureAwait(false))
            {
                // В проверяемых скриптах дополнительные наборы строк не ожидаются.
            }
        }

        return last ?? throw new InvalidOperationException("Скрипт не вернул ни одного результата (SELECT).");
    }

    /// <summary>
    /// Выполняет скрипт без чтения результатов (например, DDL/seed-скрипты API).
    /// </summary>
    /// <param name="connectionString">Строка подключения к БД.</param>
    /// <param name="script">Текст скрипта.</param>
    /// <returns>Задача выполнения.</returns>
    public static async Task ExecuteNonQueryAsync(string connectionString, string script)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync().ConfigureAwait(false);

        foreach (var batch in SplitBatches(script))
        {
            await using var command = connection.CreateCommand();
            command.CommandText = batch;
            command.CommandTimeout = 120;
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }
    }
}
