namespace Infrastructure.EntityFramework.Tests.Entities;

/// <summary>
/// Тестовая сущность для проверки методов контекста базы данных.
/// </summary>
public class TestPerformerEntity
{
    /// <summary>
    /// Получает или задаёт идентификатор сущности.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Получает или задаёт имя.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Получает или задаёт пол.
    /// </summary>
    public int Gender { get; set; }

    /// <summary>
    /// Получает или задаёт редактора.
    /// </summary>
    public string? Editor { get; set; }

    /// <summary>
    /// Получает или задаёт дату редактирования.
    /// </summary>
    public DateTimeOffset? EditDate { get; set; }
}
