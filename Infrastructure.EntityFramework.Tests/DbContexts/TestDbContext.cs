using Infrastructure.EntityFramework.DbContexts;
using Infrastructure.EntityFramework.Tests.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.EntityFramework.Tests.DbContexts;

/// <summary>
/// Тестовый контекст базы данных.
/// </summary>
public class TestDbContext : DbContextBase
{
    /// <summary>
    /// Инициализирует экземпляр <see cref="TestDbContext"/>.
    /// </summary>
    /// <param name="options">Опции контекста базы данных.</param>
    public TestDbContext(DbContextOptions options) : base(options)
    {
    }

    /// <summary>
    /// Получает или задаёт сущности исполнителей.
    /// </summary>
    public DbSet<TestPerformerEntity> Performers { get; set; }
}
