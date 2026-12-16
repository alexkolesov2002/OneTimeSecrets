namespace OneTimeSecrets.Infrastructure.Persistence.Entities;

/// <summary>
/// Строка представления <c>dbo.People</c>: полное имя студента или преподавателя.
/// </summary>
internal sealed class PersonName
{
    /// <summary>
    /// Полное имя в формате «Фамилия Имя Отчество» или «Фамилия Имя».
    /// </summary>
    public string FullName { get; set; } = string.Empty;
}
