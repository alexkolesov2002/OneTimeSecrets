using Microsoft.Data.SqlClient;

namespace OneTimeSecrets.Infrastructure.Persistence;

/// <summary>
/// Распознавание ошибок SQL Server, которые приложение обрабатывает особым образом.
/// </summary>
internal static class SqlErrorHelper
{
    /// <summary>
    /// Проверяет, является ли исключение нарушением уникальности (ошибки 2601/2627).
    /// </summary>
    /// <param name="exception">Исключение EF Core или ADO.NET.</param>
    /// <returns><see langword="true"/>, если причина — дубликат ключа.</returns>
    public static bool IsUniqueViolation(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql && (sql.Number == 2601 || sql.Number == 2627))
            {
                return true;
            }
        }

        return false;
    }
}
