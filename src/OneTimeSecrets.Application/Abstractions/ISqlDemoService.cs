using OneTimeSecrets.Application.Models;

namespace OneTimeSecrets.Application.Abstractions;

/// <summary>
/// Демонстрационные SQL-сценарии тестового задания: сумма трат за год и список людей.
/// </summary>
public interface ISqlDemoService
{
    /// <summary>
    /// Возвращает суммы покупок членов семьи за указанный год (SQL-задача 2).
    /// </summary>
    /// <param name="year">Год; по умолчанию 2005.</param>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Члены семьи, потратившие в году ненулевую сумму, по одному на строку.</returns>
    Task<IReadOnlyList<FamilySpendingItem>> GetFamilySpendingAsync(int year, CancellationToken ct = default);

    /// <summary>
    /// Возвращает всех студентов и преподавателей из представления <c>dbo.People</c> по алфавиту (SQL-задача 3).
    /// </summary>
    /// <param name="ct">Токен отмены.</param>
    /// <returns>Полные имена в алфавитном порядке.</returns>
    Task<IReadOnlyList<PersonItem>> GetPeopleAsync(CancellationToken ct = default);
}
