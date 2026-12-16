using System.Text.Json.Serialization;

namespace OneTimeSecrets.Api.Contracts;

/// <summary>
/// Ответ SQL-эндпоинта по тратам членов семьи за год.
/// </summary>
public sealed class FamilySpendingResponse
{
    /// <summary>
    /// Создаёт ответ.
    /// </summary>
    /// <param name="id">Идентификатор члена семьи.</param>
    /// <param name="name">Имя члена семьи.</param>
    /// <param name="totalSpent">Сумма покупок за год.</param>
    public FamilySpendingResponse(int id, string name, long totalSpent)
    {
        Id = id;
        Name = name;
        TotalSpent = totalSpent;
    }

    /// <summary>
    /// Идентификатор члена семьи.
    /// </summary>
    [JsonPropertyName("id")]
    public int Id { get; }

    /// <summary>
    /// Имя члена семьи.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; }

    /// <summary>
    /// Сумма покупок за год.
    /// </summary>
    [JsonPropertyName("total_spent")]
    public long TotalSpent { get; }
}

/// <summary>
/// Ответ SQL-эндпоинта со списком людей из представления <c>People</c>.
/// </summary>
public sealed class PersonResponse
{
    /// <summary>
    /// Создаёт ответ.
    /// </summary>
    /// <param name="fullName">Полное имя.</param>
    public PersonResponse(string fullName)
    {
        FullName = fullName;
    }

    /// <summary>
    /// Полное имя в формате «Фамилия Имя Отчество» или «Фамилия Имя».
    /// </summary>
    [JsonPropertyName("full_name")]
    public string FullName { get; }
}
