using Microsoft.EntityFrameworkCore;

namespace Infrastructure.EntityFramework.DbContexts;

/// <summary>
/// Базовый контекст работы с базой данных.
/// </summary>
/// <remarks>
/// Предоставляет общие методы для добавления, обновления и удаления сущностей в базе данных,
/// а также управляет состоянием сущностей. Он наследуется от <see cref="DbContext"/> 
/// и предназначен для использования в производных классах, которые реализуют конкретные контексты базы данных.
/// </remarks>
public abstract class DbContextBase : DbContext
{

    /// <summary>
    /// Инициализирует экземпляр <see cref="DbContextBase"/>.
    /// </summary>
    /// <param name="options">
    /// Опции контекста работы с базой данных, которые определяют конфигурацию подключения и поведение.
    /// </param>
    public DbContextBase(DbContextOptions options): base(options) {}

    /// <summary>
    /// Добавляет сущность в базу данных.
    /// </summary>
    /// <typeparam name="TEntity">Тип данных добавляемой сущности.</typeparam>
    /// <param name="entity">Добавляемая сущность.</param>
    /// <returns>Задача, представляющая асинхронную операцию.</returns>
    public virtual async Task AddEntityAsync<TEntity>(TEntity entity) where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        await AddAsync(entity);

        try
        {
            await SaveChangesAsync();
        }
        finally
        {
            Entry(entity).State = EntityState.Detached;
        }
    }

    /// <summary>
    /// Обновляет сущность в базе данных.
    /// </summary>
    /// <typeparam name="TEntity">Тип данных обновляемой сущности.</typeparam>
    /// <param name="entity">Обновляемая сущность.</param>
    /// <param name="updatedProperties">Перечень обновляемых свойств сущности. Если <c>null</c>, обновляются все свойства.</param>
    /// <returns>Задача, представляющая асинхронную операцию.</returns>
    public virtual async Task UpdateEntityAsync<TEntity>(TEntity entity, 
        IEnumerable<string>? updatedProperties = null) 
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        if (updatedProperties is null || !updatedProperties.Any())
        {
            Update(entity);
        }
        else
        {
            foreach (var propertyName in updatedProperties)
            {
               Entry(entity).Property(propertyName).IsModified = true;
            }
        }

        try
        {
            await SaveChangesAsync();
        }
        finally
        {
            Entry(entity).State = EntityState.Detached;
        }
    }

    /// <summary>
    /// Обновляет сущность в базе данных, помечая как изменяемые только те свойства из указанного перечня,
    /// значения которых реально отличаются от текущих значений в базе данных.
    /// </summary>
    /// <remarks>
    /// Поведение метода не зависит от того, отслеживается ли сущность контекстом: сущность
    /// отсоединяется, из базы данных по первичному ключу запрашивается текущая строка и значения
    /// перечисленных свойств сравниваются с ней. Если ни одно из перечисленных свойств не изменилось,
    /// обновление не выполняется. Если сущность не найдена в базе данных, выполняется стандартное
    /// обновление методом <see cref="UpdateEntityAsync{TEntity}(TEntity, IEnumerable{string})"/>.
    /// Если перечень свойств не задан, сравниваются все свойства сущности.
    /// </remarks>
    /// <typeparam name="TEntity">Тип данных обновляемой сущности.</typeparam>
    /// <param name="entity">Обновляемая сущность.</param>
    /// <param name="updatedProperties">Перечень свойств сущности для проверки изменений. Если <c>null</c> или пуст, проверяются все свойства.</param>
    /// <returns>Задача, представляющая асинхронную операцию.</returns>
    public virtual async Task UpdateEntityIfChangedAsync<TEntity>(TEntity entity,
        IEnumerable<string>? updatedProperties = null)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        var entry = Entry(entity);

        if (entry.State != EntityState.Detached)
        {
            entry.State = EntityState.Detached;
        }

        var propertiesToCheck = updatedProperties is null || !updatedProperties.Any()
            ? entry.Metadata.GetProperties().Select(p => p.Name).ToList()
            : updatedProperties.ToList();

        var keyProperties = entry.Metadata.FindPrimaryKey()?.Properties
            ?? throw new InvalidOperationException(
                $"Тип '{typeof(TEntity)}' не содержит первичный ключ, сравнение с базой данных невозможно.");

        var keyValues = keyProperties.Select(k => entry.Property(k.Name).CurrentValue).ToArray();

        var dbEntity = await Set<TEntity>().FindAsync(keyValues);

        if (dbEntity is null)
        {
            // В базе данных нет записи для сравнения: выполняем стандартное обновление.
            await UpdateEntityAsync(entity, updatedProperties);
            return;
        }

        var dbEntry = Entry(dbEntity);

        var changedProperties = new List<string>();

        foreach (var propertyName in propertiesToCheck)
        {
            if (!Equals(entry.Property(propertyName).CurrentValue, dbEntry.Property(propertyName).CurrentValue))
            {
                changedProperties.Add(propertyName);
            }
        }

        // Отсоединяем полученную из базы сущность, чтобы она не конфликтовала с обновляемой по ключу.
        dbEntry.State = EntityState.Detached;

        if (changedProperties.Count == 0) return;

        await UpdateEntityAsync(entity, changedProperties);
    }

    /// <summary>
    /// Удаляет сущность из базы данных.
    /// </summary>
    /// <typeparam name="TEntity">Тип данных удаляемой сущности.</typeparam>
    /// <param name="entity">Удаляемая сущность.</param>
    /// <returns/>
    public virtual async Task RemoveEntityAsync<TEntity>(TEntity entity) where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        Remove(entity);

        try
        {
            await SaveChangesAsync();
        }
        finally
        {
            Entry(entity).State = EntityState.Detached;
        }
    }
}
