using Infrastructure.EntityFramework.Tests.DbContexts;
using Infrastructure.EntityFramework.Tests.Entities;
using Infrastructure.EntityFramework.Tests.Interceptors;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.EntityFramework.Tests.Fixtures;

/// <summary>
/// Изолированная база данных SQLite в памяти для одного теста.
/// </summary>
/// <remarks>
/// Соединение открыто на всё время жизни экземпляра, поэтому база данных существует, пока
/// не будет освобождён экземпляр. Каждый тест создаёт собственную базу данных, что позволяет
/// повторять тесты неограниченное количество раз и не затрагивает внешние базы данных.
/// </remarks>
public class TestDatabase : IAsyncDisposable
{
    #region Свойства

    /// <summary>
    /// Получает соединение с базой данных.
    /// </summary>
    public SqliteConnection Connection { get; }

    /// <summary>
    /// Получает контекст базы данных.
    /// </summary>
    public TestDbContext Context { get; }

    /// <summary>
    /// Получает перехватчик SQL-команд.
    /// </summary>
    public SqlCommandCaptureInterceptor Interceptor { get; }

    /// <summary>
    /// Получает тексты выполненных команд обновления (UPDATE).
    /// </summary>
    public IReadOnlyList<string> UpdateCommands => Interceptor.Commands
        .Where(c => c.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase))
        .ToList();

    #endregion

    #region Конструктор

    private TestDatabase(SqliteConnection connection,
        TestDbContext context,
        SqlCommandCaptureInterceptor interceptor)
    {
        Connection = connection;
        Context = context;
        Interceptor = interceptor;
    }

    #endregion

    #region Методы

    /// <summary>
    /// Создаёт базу данных в памяти, создаёт схему и добавляет исходную сущность.
    /// </summary>
    /// <param name="seed">Исходная сущность.</param>
    /// <returns>Экземпляр тестовой базы данных.</returns>
    public static async Task<TestDatabase> CreateAsync(TestPerformerEntity seed)
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var interceptor = new SqlCommandCaptureInterceptor();

        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(interceptor)
            .Options;

        var context = new TestDbContext(options);

        await context.Database.EnsureCreatedAsync();
        await context.AddEntityAsync(seed);

        interceptor.Clear();

        return new TestDatabase(connection, context, interceptor);
    }

    /// <summary>
    /// Очищает список зафиксированных SQL-команд.
    /// </summary>
    public void ClearCommands() => Interceptor.Clear();

    #endregion

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await Context.DisposeAsync();
        await Connection.DisposeAsync();
    }

    #endregion
}
