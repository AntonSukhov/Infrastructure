using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Infrastructure.EntityFramework.Tests.Interceptors;

/// <summary>
/// Перехватчик, собирающий тексты SQL-команд, выполняемых контекстом.
/// </summary>
public class SqlCommandCaptureInterceptor : DbCommandInterceptor
{
    /// <summary>
    /// Получает список текстов выполненных SQL-команд.
    /// </summary>
    public List<string> Commands { get; } = [];

    /// <summary>
    /// Очищает список выполненных команд.
    /// </summary>
    public void Clear() => Commands.Clear();

    /// <inheritdoc/>
    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        Commands.Add(command.CommandText);

        return result;
    }

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Commands.Add(command.CommandText);

        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        Commands.Add(command.CommandText);

        return result;
    }

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Commands.Add(command.CommandText);

        return ValueTask.FromResult(result);
    }
}
