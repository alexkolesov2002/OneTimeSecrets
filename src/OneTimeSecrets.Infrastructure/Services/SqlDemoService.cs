using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Application.Exceptions;
using OneTimeSecrets.Application.Models;
using OneTimeSecrets.Infrastructure.Persistence;

namespace OneTimeSecrets.Infrastructure.Services;

/// <summary>
/// Выполняет SQL-задачи тестового задания: траты семьи за год и представление <c>People</c>.
/// </summary>
public sealed class SqlDemoService : ISqlDemoService
{
    private readonly SecretDbContext _db;
    private readonly ILogger<SqlDemoService> _logger;

    /// <summary>
    /// Создаёт сервис SQL-демонстраций.
    /// </summary>
    /// <param name="db">Контекст EF Core.</param>
    /// <param name="logger">Логгер.</param>
    public SqlDemoService(SecretDbContext db, ILogger<SqlDemoService> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FamilySpendingItem>> GetFamilySpendingAsync(int year, CancellationToken ct = default)
    {
        if (year is < SqlDemoDefaults.MinYear or > SqlDemoDefaults.MaxYear)
        {
            throw new RequestValidationException($"Год должен быть в диапазоне {SqlDemoDefaults.MinYear}..{SqlDemoDefaults.MaxYear}.");
        }

        if (!_db.Database.IsRelational())
        {
            var inMemory = GetFamilySpendingInMemory(year);
            _logger.LogInformation("Расчёт трат выполнен в InMemory-режиме. Year={Year}, Rows={Rows}", year, inMemory.Count);
            return inMemory;
        }

        var start = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var end = start.AddYears(1);
        var result = new List<FamilySpendingItem>();

        var connection = _db.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(ct).ConfigureAwait(false);
        }

        try
        {
            //По хорошему вынести в константу, но это допом
            await using var command = connection.CreateCommand();
            command.CommandText =
                """
                SELECT fm.[Id] AS [Id],
                       fm.[Name] AS [Name],
                       SUM(CAST(p.[Amount] AS BIGINT) * p.[UnitPrice]) AS [TotalSpent]
                FROM [dbo].[FamilyMembers] AS fm
                INNER JOIN [dbo].[Payments] AS p ON p.[FamilyMemberId] = fm.[Id]
                WHERE p.[Date] >= @startDate AND p.[Date] < @endDate
                GROUP BY fm.[Id], fm.[Name]
                HAVING SUM(CAST(p.[Amount] AS BIGINT) * p.[UnitPrice]) > 0
                ORDER BY fm.[Name];
                """;

            var startParameter = command.CreateParameter();
            startParameter.ParameterName = "@startDate";
            startParameter.DbType = DbType.DateTime;
            startParameter.Value = start;
            command.Parameters.Add(startParameter);

            var endParameter = command.CreateParameter();
            endParameter.ParameterName = "@endDate";
            endParameter.DbType = DbType.DateTime;
            endParameter.Value = end;
            command.Parameters.Add(endParameter);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                result.Add(new FamilySpendingItem(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetInt64(2)));
            }
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync().ConfigureAwait(false);
            }
        }

        _logger.LogInformation("SQL-запрос трат выполнен. Year={Year}, Rows={Rows}", year, result.Count);
        return result;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PersonItem>> GetPeopleAsync(CancellationToken ct = default)
    {
        if (!_db.Database.IsRelational())
        {
            var inMemory = InMemoryDemoData.Teachers
                .Concat(InMemoryDemoData.Students)
                .Select(InMemoryDemoData.FormatFullName)
                .OrderBy(fullName => fullName, InMemoryDemoData.NameComparer)
                .Select(fullName => new PersonItem(fullName))
                .ToList();

            _logger.LogInformation("Список людей сформирован в InMemory-режиме. Rows={Rows}", inMemory.Count);
            return inMemory;
        }

        // Представление People сортируем на стороне SQL Server с русской коллокацией.
        var rows = await _db.People
            .AsNoTracking()
            .OrderBy(p => EF.Functions.Collate(p.FullName, "Cyrillic_General_CI_AS"))
            .Select(p => p.FullName)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        return rows.Select(fullName => new PersonItem(fullName)).ToList();
    }

    /// <summary>
    /// Считает траты за год по демонстрационному набору в памяти.
    /// </summary>
    private static List<FamilySpendingItem> GetFamilySpendingInMemory(int year)
    {
        var start = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var end = start.AddYears(1);

        return InMemoryDemoData.Payments
            .Where(p => p.Date >= start && p.Date < end)
            .GroupBy(p => p.FamilyMemberId)
            .Select(group => new
            {
                FamilyMemberId = group.Key,
                TotalSpent = group.Sum(p => (long)p.Amount * p.UnitPrice),
            })
            .Where(row => row.TotalSpent > 0)
            .Join(
                InMemoryDemoData.Members,
                row => row.FamilyMemberId,
                member => member.Id,
                (row, member) => new FamilySpendingItem(member.Id, member.Name, row.TotalSpent))
            .OrderBy(item => item.Name, InMemoryDemoData.NameComparer)
            .ToList();
    }
}
