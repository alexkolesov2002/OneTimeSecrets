using Microsoft.AspNetCore.Mvc;
using OneTimeSecrets.Api.Contracts;
using OneTimeSecrets.Application.Abstractions;
using OneTimeSecrets.Application.Models;

namespace OneTimeSecrets.Api.Controllers;

/// <summary>
/// Демонстрационные эндпоинты SQL-задач тестового задания: выдают данные из представления <c>People</c>
/// и результат запроса о тратах членов семьи.
/// </summary>
[ApiController]
[Route("api/sql")]
[Produces("application/json")]
public sealed class SqlDemoController : ControllerBase
{
    private readonly ISqlDemoService _sqlDemoService;

    /// <summary>
    /// Создаёт контроллер.
    /// </summary>
    /// <param name="sqlDemoService">Сервис SQL-демонстраций.</param>
    public SqlDemoController(ISqlDemoService sqlDemoService)
    {
        _sqlDemoService = sqlDemoService;
    }

    /// <summary>
    /// Возвращает суммы покупок членов семьи за указанный год (SQL-задача 2).
    /// </summary>
    /// <remarks>
    /// Члены семьи, ничего не потратившие в году, в ответ не попадают. По умолчанию год — 2005.
    /// </remarks>
    /// <param name="year">Год (по умолчанию 2005).</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Список «член семьи — потраченная сумма».</returns>
    [HttpGet("family-spending")]
    [ProducesResponseType(typeof(IReadOnlyList<FamilySpendingResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<FamilySpendingResponse>>> GetFamilySpending(
        [FromQuery] int year = SqlDemoDefaults.DefaultYear,
        CancellationToken ct = default)
    {
        var items = await _sqlDemoService.GetFamilySpendingAsync(year, ct).ConfigureAwait(false);
        var response = items
            .Select(item => new FamilySpendingResponse(item.Id, item.Name, item.TotalSpent))
            .ToList();

        return Ok(response);
    }

    /// <summary>
    /// Возвращает всех студентов и преподавателей из представления <c>People</c> в алфавитном порядке (SQL-задача 3).
    /// </summary>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Список полных имён.</returns>
    [HttpGet("people")]
    [ProducesResponseType(typeof(IReadOnlyList<PersonResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PersonResponse>>> GetPeople(CancellationToken ct = default)
    {
        var items = await _sqlDemoService.GetPeopleAsync(ct).ConfigureAwait(false);
        var response = items.Select(item => new PersonResponse(item.FullName)).ToList();
        return Ok(response);
    }
}
