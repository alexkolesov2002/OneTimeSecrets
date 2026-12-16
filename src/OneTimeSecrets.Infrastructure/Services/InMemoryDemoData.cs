using System.Globalization;

namespace OneTimeSecrets.Infrastructure.Services;

/// <summary>
/// Демонстрационный набор данных SQL-задач для InMemory-режима (без SQL Server).
/// </summary>
/// <remarks>
/// Повторяет данные <c>sql/demo/02_seed.sql</c> (а также самодостаточных скриптов
/// <c>sql/task2_family_spending.sql</c> и <c>sql/task3_people.sql</c>) и используется только тогда,
/// когда приложение запущено без SQL Server (<c>Database:Provider = InMemory</c>).
/// В режиме SQL Server данные берутся из таблиц, созданных SQL-скриптами.
/// </remarks>
internal static class InMemoryDemoData
{
    /// <summary>
    /// Сравнение имён, соответствующее русской алфавитной сортировке (аналог Cyrillic_General_CI_AS).
    /// </summary>
    public static readonly StringComparer NameComparer =
        StringComparer.Create(new CultureInfo("ru-RU"), ignoreCase: true);

    /// <summary>
    /// Члены семьи (как в <c>dbo.FamilyMembers</c>).
    /// </summary>
    public static readonly IReadOnlyList<Member> Members =
    [
        new(1, "Иванов Иван Петрович"),
        new(2, "Петрова Мария Сергеевна"),
        new(3, "Сидоров Пётр Андреевич"),
        new(4, "Кузнецова Ольга Дмитриевна"),
        new(5, "Смирнов Алексей Николаевич"),
    ];

    /// <summary>
    /// Покупки (как в <c>dbo.Payments</c>).
    /// </summary>
    public static readonly IReadOnlyList<Payment> Payments =
    [
        // Иванов: 3 * 1200 + 2 * 850 + 1 * 200 = 5500 (границы 2005 года включены)
        new(1, 1, 3, 1200, new DateTime(2005, 1, 1, 0, 0, 0)),
        new(2, 1, 2, 850, new DateTime(2005, 7, 22, 12, 30, 0)),
        new(3, 1, 1, 200, new DateTime(2005, 12, 31, 23, 59, 59)),
        // Петрова: 5 * 300 + 1 * 4500 = 6000
        new(4, 2, 5, 300, new DateTime(2005, 3, 5, 10, 15, 0)),
        new(5, 2, 1, 4500, new DateTime(2005, 11, 30, 18, 45, 0)),
        // Сидоров: только 2004 и 2006, в 2005 ничего
        new(6, 3, 2, 700, new DateTime(2004, 12, 31, 23, 59, 59)),
        new(7, 3, 4, 1000, new DateTime(2006, 1, 1, 0, 0, 0)),
        // Кузнецова: покупка 2005 года с Amount = 0, итог 0 и в выборку не попадает
        new(8, 4, 0, 1000, new DateTime(2005, 5, 5, 9, 0, 0)),
        // Смирнов: покупок нет вообще
    ];

    /// <summary>
    /// Преподаватели (как в <c>dbo.Teachers</c>): FirstName — имя, MiddleName — фамилия, LastName — отчество.
    /// </summary>
    public static readonly IReadOnlyList<Person> Teachers =
    [
        new("Анна", "Абрамова", "Сергеевна"),
        new("Борис", "Борисов", "Петрович"),
        new("Виктор", "Ветров", null),
    ];

    /// <summary>
    /// Студенты (как в <c>dbo.Students</c>); у Егоровой отчество — строка из пробелов.
    /// </summary>
    public static readonly IReadOnlyList<Person> Students =
    [
        new("Галина", "Дроздова", "Ивановна"),
        new("Елена", "Егорова", "   "),
        new("Жанна", "Жукова", "Олеговна"),
        new("Захар", "Зайцев", "Дмитриевич"),
    ];

    /// <summary>
    /// Собирает ФИО в формате «Фамилия Имя Отчество» или «Фамилия Имя», если отчества нет.
    /// Повторяет логику представления <c>dbo.People</c>.
    /// </summary>
    /// <param name="person">Человек (имя, фамилия, отчество по комментариям ТЗ).</param>
    /// <returns>Отформатированное ФИО.</returns>
    public static string FormatFullName(Person person)
    {
        ArgumentNullException.ThrowIfNull(person);

        var firstName = person.FirstName.Trim();
        var middleName = person.MiddleName.Trim();
        var lastName = person.LastName?.Trim();
        return string.IsNullOrEmpty(lastName)
            ? $"{middleName} {firstName}"
            : $"{middleName} {firstName} {lastName}";
    }

    /// <summary>
    /// Член семьи.
    /// </summary>
    /// <param name="Id">Идентификатор.</param>
    /// <param name="Name">Имя.</param>
    public sealed record Member(int Id, string Name);

    /// <summary>
    /// Покупка.
    /// </summary>
    /// <param name="Id">Идентификатор.</param>
    /// <param name="FamilyMemberId">Идентификатор члена семьи.</param>
    /// <param name="Amount">Количество товара.</param>
    /// <param name="UnitPrice">Цена за единицу.</param>
    /// <param name="Date">Дата покупки.</param>
    public sealed record Payment(int Id, int FamilyMemberId, int Amount, int UnitPrice, DateTime Date);

    /// <summary>
    /// Человек (преподаватель или студент).
    /// </summary>
    /// <param name="FirstName">Имя (по комментариям ТЗ).</param>
    /// <param name="MiddleName">Фамилия (по комментариям ТЗ).</param>
    /// <param name="LastName">Отчество (по комментариям ТЗ), может отсутствовать.</param>
    public sealed record Person(string FirstName, string MiddleName, string? LastName);
}
