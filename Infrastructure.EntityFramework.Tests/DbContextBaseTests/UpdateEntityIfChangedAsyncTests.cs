using FluentAssertions;
using Infrastructure.EntityFramework.DbContexts;
using Infrastructure.EntityFramework.Tests.Entities;
using Infrastructure.EntityFramework.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.EntityFramework.Tests.DbContextBaseTests;

/// <summary>
/// Тесты для проверки метода обновления сущности с предварительным сравнением значений
/// <see cref="DbContextBase.UpdateEntityIfChangedAsync{TEntity}"/>.
/// </summary>
public class UpdateEntityIfChangedAsyncTests
{
    #region Константы

    private static readonly DateTimeOffset InitialEditDate =
        new(2024, 1, 1, 12, 0, 0, TimeSpan.Zero);

    #endregion

    #region Методы

    /// <summary>
    /// Проверяет, что при отсутствии изменений команда обновления не выполняется.
    /// </summary>
    [Fact]
    public async Task ForUnchangedEntity_DoNotUpdate()
    {
        // Arrange:
        var seed = CreateSeed();
        await using var database = await TestDatabase.CreateAsync(seed);

        var entity = CreateSameCopy(seed);

        IEnumerable<string> updatedProperties =
        [
            nameof(TestPerformerEntity.Name),
            nameof(TestPerformerEntity.Gender),
            nameof(TestPerformerEntity.Editor),
            nameof(TestPerformerEntity.EditDate)
        ];

        // Act:
        await database.Context.UpdateEntityIfChangedAsync(entity, updatedProperties);

        // Assert:
        database.UpdateCommands.Should().BeEmpty();
    }

    /// <summary>
    /// Проверяет, что в команду обновления попадают только реально изменённые свойства.
    /// </summary>
    [Fact]
    public async Task ForPartiallyChangedEntity_UpdateOnlyChangedProperties()
    {
        // Arrange:
        var seed = CreateSeed();
        await using var database = await TestDatabase.CreateAsync(seed);

        var entity = CreateSameCopy(seed);
        entity.Name = "Petrov";

        IEnumerable<string> updatedProperties =
        [
            nameof(TestPerformerEntity.Name),
            nameof(TestPerformerEntity.Gender),
            nameof(TestPerformerEntity.Editor),
            nameof(TestPerformerEntity.EditDate)
        ];

        // Act:
        await database.Context.UpdateEntityIfChangedAsync(entity, updatedProperties);

        // Assert:
        database.UpdateCommands.Should().ContainSingle();

        var updateCommand = database.UpdateCommands.Single();
        updateCommand.Should().Contain("\"Name\"");
        updateCommand.Should().NotContain("\"Gender\"");
        updateCommand.Should().NotContain("\"Editor\"");
        updateCommand.Should().NotContain("\"EditDate\"");

        var actualEntity = await database.Context.Performers
            .AsNoTracking()
            .SingleAsync(p => p.Id == seed.Id);

        actualEntity.Name.Should().Be("Petrov");
        actualEntity.Gender.Should().Be(seed.Gender);
    }

    /// <summary>
    /// Проверяет, что при <c>null</c> в перечне свойств сравниваются все свойства сущности.
    /// </summary>
    [Fact]
    public async Task ForNullUpdatedProperties_CompareAllProperties()
    {
        // Arrange:
        var seed = CreateSeed();
        await using var database = await TestDatabase.CreateAsync(seed);

        var entity = CreateSameCopy(seed);
        entity.Gender = 2;

        // Act:
        await database.Context.UpdateEntityIfChangedAsync(entity, updatedProperties: null);

        // Assert:
        database.UpdateCommands.Should().ContainSingle();

        var updateCommand = database.UpdateCommands.Single();
        updateCommand.Should().Contain("\"Gender\"");
        updateCommand.Should().NotContain("\"Name\"");
        updateCommand.Should().NotContain("\"Editor\"");
        updateCommand.Should().NotContain("\"EditDate\"");
    }

    /// <summary>
    /// Проверяет, что для отслеживаемой сущности значения сравниваются с исходными значениями трекера изменений.
    /// </summary>
    [Fact]
    public async Task ForTrackedEntity_CompareWithOriginalValues()
    {
        // Arrange:
        var seed = CreateSeed();
        await using var database = await TestDatabase.CreateAsync(seed);

        var trackedEntity = await database.Context.Performers
            .SingleAsync(p => p.Id == seed.Id);

        database.ClearCommands();

        trackedEntity.Name = "Petrov";

        IEnumerable<string> updatedProperties =
        [
            nameof(TestPerformerEntity.Name),
            nameof(TestPerformerEntity.Gender)
        ];

        // Act:
        await database.Context.UpdateEntityIfChangedAsync(trackedEntity, updatedProperties);

        // Assert:
        database.UpdateCommands.Should().ContainSingle();

        var updateCommand = database.UpdateCommands.Single();
        updateCommand.Should().Contain("\"Name\"");
        updateCommand.Should().NotContain("\"Gender\"");
    }

    /// <summary>
    /// Проверяет, что для отслеживаемой сущности без изменений команда обновления не выполняется.
    /// </summary>
    [Fact]
    public async Task ForTrackedUnchangedEntity_DoNotUpdate()
    {
        // Arrange:
        var seed = CreateSeed();
        await using var database = await TestDatabase.CreateAsync(seed);

        var trackedEntity = await database.Context.Performers
            .SingleAsync(p => p.Id == seed.Id);

        database.ClearCommands();

        IEnumerable<string> updatedProperties =
        [
            nameof(TestPerformerEntity.Name),
            nameof(TestPerformerEntity.Gender)
        ];

        // Act:
        await database.Context.UpdateEntityIfChangedAsync(trackedEntity, updatedProperties);

        // Assert:
        database.UpdateCommands.Should().BeEmpty();
    }

    /// <summary>
    /// Проверяет, что для отслеживаемой сущности обновляются только перечисленные свойства,
    /// даже если в трекере изменены и другие свойства.
    /// </summary>
    [Fact]
    public async Task ForTrackedEntityWithNonListedChange_UpdateOnlyListed()
    {
        // Arrange:
        var seed = CreateSeed();
        await using var database = await TestDatabase.CreateAsync(seed);

        var trackedEntity = await database.Context.Performers
            .SingleAsync(p => p.Id == seed.Id);

        database.ClearCommands();

        trackedEntity.Name = "Petrov";
        trackedEntity.Gender = 2;

        IEnumerable<string> updatedProperties =
        [
            nameof(TestPerformerEntity.Name)
        ];

        // Act:
        await database.Context.UpdateEntityIfChangedAsync(trackedEntity, updatedProperties);

        // Assert:
        database.UpdateCommands.Should().ContainSingle();

        var updateCommand = database.UpdateCommands.Single();
        updateCommand.Should().Contain("\"Name\"");
        updateCommand.Should().NotContain("\"Gender\"");

        var actualEntity = await database.Context.Performers
            .AsNoTracking()
            .SingleAsync(p => p.Id == seed.Id);

        actualEntity.Name.Should().Be("Petrov");
        actualEntity.Gender.Should().Be(seed.Gender);
    }

    /// <summary>
    /// Проверяет, что при изменении только даты редактирования в команду обновления попадает только она.
    /// </summary>
    [Fact]
    public async Task ForChangedOnlyEditDate_UpdateOnlyEditDate()
    {
        // Arrange:
        var seed = CreateSeed();
        await using var database = await TestDatabase.CreateAsync(seed);

        var entity = CreateSameCopy(seed);
        entity.EditDate = InitialEditDate.AddDays(1);

        IEnumerable<string> updatedProperties =
        [
            nameof(TestPerformerEntity.Name),
            nameof(TestPerformerEntity.Gender),
            nameof(TestPerformerEntity.Editor),
            nameof(TestPerformerEntity.EditDate)
        ];

        // Act:
        await database.Context.UpdateEntityIfChangedAsync(entity, updatedProperties);

        // Assert:
        database.UpdateCommands.Should().ContainSingle();

        var updateCommand = database.UpdateCommands.Single();
        updateCommand.Should().Contain("\"EditDate\"");
        updateCommand.Should().NotContain("\"Name\"");
        updateCommand.Should().NotContain("\"Gender\"");
        updateCommand.Should().NotContain("\"Editor\"");
    }

    /// <summary>
    /// Проверяет, что для отсутствующей в базе данных записи выполняется стандартное обновление.
    /// </summary>
    [Fact]
    public async Task ForNotExistedEntity_FallbackToUpdate()
    {
        // Arrange:
        var seed = CreateSeed();
        await using var database = await TestDatabase.CreateAsync(seed);

        var entity = CreateSeed();
        entity.Id = Guid.NewGuid();

        IEnumerable<string> updatedProperties =
        [
            nameof(TestPerformerEntity.Name)
        ];

        // Act:
        var action = () => database.Context.UpdateEntityIfChangedAsync(entity, updatedProperties);

        // Assert:
        // Стандартное обновление не находит запись и завершается ошибкой параллелизма.
        await action.Should().ThrowAsync<DbUpdateConcurrencyException>();
        database.UpdateCommands.Should().ContainSingle();
    }

    /// <summary>
    /// Проверяет, что при передаче <c>null</c> в качестве сущности выбрасывается исключение.
    /// </summary>
    [Fact]
    public async Task ForNullEntity_ThrowArgumentNullException()
    {
        // Arrange:
        var seed = CreateSeed();
        await using var database = await TestDatabase.CreateAsync(seed);

        // Act:
        var action = () => database.Context.UpdateEntityIfChangedAsync<TestPerformerEntity>(null!);

        // Assert:
        await action.Should().ThrowAsync<ArgumentNullException>();
    }

    private static TestPerformerEntity CreateSeed() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Ivanov",
        Gender = 1,
        Editor = "admin",
        EditDate = InitialEditDate
    };

    private static TestPerformerEntity CreateSameCopy(TestPerformerEntity source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        Gender = source.Gender,
        Editor = source.Editor,
        EditDate = source.EditDate
    };

    #endregion
}
