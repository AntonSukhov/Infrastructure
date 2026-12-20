# Infrastructure.EntityFramework

Reusable Entity Framework Core infrastructure: a base `DbContext` with eager add, update and
remove helpers, and query extensions for left joins, paging and asynchronous materialization.

`Infrastructure.EntityFramework` is a small NuGet package that covers the data-access layer side of a
.NET application. Derived contexts get ready-to-use methods that save and detach an entity in one
call, an update helper that compares incoming values with the database and touches only real
changes, and a set of `IQueryable<T>` extensions.

## About

The package provides:

- a) a base `DbContext` with `AddEntityAsync`, `UpdateEntityAsync` and `RemoveEntityAsync` that persist
  an entity and detach it immediately;
- b) `UpdateEntityIfChangedAsync` — compares a detached or tracked entity with the current row in the
  database and marks only properties whose values actually changed (no `UPDATE` when nothing changed);
- c) query extensions: `LeftJoin`, `Page` and `ToListAsync` with optional `PageOptionsModel`;
- d) a recommended way to update only a fixed list of columns of a table without rewriting identical
  values.

## Features

| Feature | Type | Why it is useful |
| --- | --- | --- |
| Add & save | `DbContextBase.AddEntityAsync<TEntity>` | `AddAsync` + `SaveChangesAsync` + detach in one call. |
| Update listed properties | `DbContextBase.UpdateEntityAsync<TEntity>` | Marks only the listed properties as modified; `null` updates all properties. |
| Update only changed properties | `DbContextBase.UpdateEntityIfChangedAsync<TEntity>` | Reads the current row, compares values and skips unchanged columns (and the whole `UPDATE` when nothing changed). |
| Remove & save | `DbContextBase.RemoveEntityAsync<TEntity>` | `Remove` + `SaveChangesAsync` + detach. |
| Left join | `QueryableExtensions.LeftJoin` | Builds a LINQ `LeftJoin` through an expression tree without group-join boilerplate. |
| Paging | `QueryableExtensions.Page<T>` | Applies `Skip`/`Take` from a `PageOptionsModel`. |
| Async list with paging | `QueryableExtensions.ToListAsync<T>` | Materializes a query asynchronously, applying paging when `pageOptions` is supplied. |

## Class Diagram

The public surface of the package: one abstract base context and one static extension class.

```mermaid
classDiagram
    direction LR

    class DbContext {
        <<framework>>
    }

    class DbContextBase {
        <<abstract>>
        +AddEntityAsync() Task
        +UpdateEntityAsync() Task
        +UpdateEntityIfChangedAsync() Task
        +RemoveEntityAsync() Task
    }

    class QueryableExtensions {
        <<static>>
        +LeftJoin() IQueryable
        +Page() IQueryable
        +ToListAsync() Task
    }

    class PageOptionsModel {
        +int PageNumber
        +int PageSize
    }

    DbContext <|-- DbContextBase
    QueryableExtensions ..> PageOptionsModel : uses
```

Generic parameters are omitted on the diagram because Mermaid cannot render a generic argument list
containing a comma. The full signatures are:

- `DbContextBase.AddEntityAsync<TEntity>(TEntity entity) : Task where TEntity : class`
- `DbContextBase.UpdateEntityAsync<TEntity>(TEntity entity, IEnumerable<string>? updatedProperties = null) : Task where TEntity : class`
- `DbContextBase.UpdateEntityIfChangedAsync<TEntity>(TEntity entity, IEnumerable<string>? updatedProperties = null) : Task where TEntity : class`
- `DbContextBase.RemoveEntityAsync<TEntity>(TEntity entity) : Task where TEntity : class`
- `QueryableExtensions.LeftJoin<TOuter, TInner, TKey, TResult>(this IQueryable<TOuter> outer, IQueryable<TInner> inner, Expression<Func<TOuter, TKey>> outerKeySelector, Expression<Func<TInner, TKey>> innerKeySelector, Expression<Func<TOuter, TInner, TResult>> resultSelector) : IQueryable<TResult>`
- `QueryableExtensions.Page<T>(this IQueryable<T> query, PageOptionsModel? pageOptions = null) : IQueryable<T>`
- `QueryableExtensions.ToListAsync<T>(this IQueryable<T> query, PageOptionsModel? pageOptions = null, CancellationToken cancellationToken = default) : Task<List<T>>`

`PageOptionsModel` belongs to **Infrastructure.Shared** (`Infrastructure.Shared.Models`); the
extensions accept it as a parameter.

## Installation

```bash
dotnet add package Infrastructure.EntityFramework
```

or in the project file:

```xml
<ItemGroup>
  <PackageReference Include="Infrastructure.EntityFramework" Version="1.1.0" />
</ItemGroup>
```

## How to Use

### 1. Define an entity and a context

```csharp
using Infrastructure.EntityFramework.DbContexts;
using Microsoft.EntityFrameworkCore;

public class PerformerEntity
{
    public Guid Id { get; set; }
    public string Surname { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Gender { get; set; }
    public string? Editor { get; set; }
    public DateTimeOffset? EditDate { get; set; }
}

public class AppDbContext : DbContextBase
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<PerformerEntity> Performers { get; set; }
}
```

### 2. Add, update and remove entities

```csharp
var performer = new PerformerEntity
{
    Id = Guid.NewGuid(),
    Surname = "Ivanov",
    Name = "Ivan",
    Gender = 1
};

await dbContext.AddEntityAsync(performer);

IEnumerable<string> updatedProperties =
[
    nameof(PerformerEntity.Surname),
    nameof(PerformerEntity.Name),
    nameof(PerformerEntity.Gender)
];

performer.Name = "Petr";

// Updates all listed columns, even if some values did not change.
await dbContext.UpdateEntityAsync(performer, updatedProperties);

await dbContext.RemoveEntityAsync(performer);
```

Every method saves changes immediately and detaches the entity in a `finally` block.

### 3. Update only properties that actually changed

Pass the same list of allowed columns to `UpdateEntityIfChangedAsync`. The method reads the current
row by primary key, compares the values and sends an `UPDATE` only for columns whose values differ:

```csharp
using Infrastructure.EntityFramework.DbContexts;

public class PerformerRepository
{
    private readonly AppDbContext _dbContext;

    public PerformerRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task UpdateAsync(PerformerEntity performer)
    {
        IEnumerable<string> updatedProperties =
        [
            nameof(PerformerEntity.EditDate),
            nameof(PerformerEntity.Editor),
            nameof(PerformerEntity.Surname),
            nameof(PerformerEntity.Name),
            nameof(PerformerEntity.Gender)
        ];

        await _dbContext.UpdateEntityIfChangedAsync(performer, updatedProperties);
    }
}
```

If only `Name` changed, the generated `UPDATE` contains `Name` and does not contain unchanged
columns (`Surname`, `Gender`, and so on). If none of the listed values changed, no `UPDATE` is issued
at all (only the lookup `SELECT` is executed).

Calling `UpdateEntityIfChangedAsync(performer)` without a property list compares all mapped scalar
properties of the entity.

### 4. Query with a left join

```csharp
using Infrastructure.EntityFramework.Extensions;

var workTypes = await dbContext.WorkTypes
    .AsNoTracking()
    .LeftJoin(
        dbContext.WorkUnits.AsNoTracking(),
        wt => wt.WorkUnitId,
        wu => wu.Id,
        (wt, wu) => new WorkTypeModel
        {
            Id = wt.Id,
            Name = wt.Name,
            WorkUnitId = wt.WorkUnitId,
            WorkUnit = wu
        })
    .OrderBy(p => p.Id)
    .ToListAsync();
```

### 5. Page a query

```csharp
using Infrastructure.EntityFramework.Extensions;
using Infrastructure.Shared.Models;

var pageOptions = new PageOptionsModel
{
    PageNumber = 1,
    PageSize = 20
};

var performers = await dbContext.Performers
    .AsNoTracking()
    .OrderBy(p => p.Id)
    .ToListAsync(pageOptions);
```

`Page` and `ToListAsync` return the query unchanged when `pageOptions` is `null`.

## Main Types

The main types provided by this library are:

- `Infrastructure.EntityFramework.DbContexts.DbContextBase`
  *(abstract `DbContext` with `AddEntityAsync`, `UpdateEntityAsync`, `UpdateEntityIfChangedAsync`
  and `RemoveEntityAsync`)*
- `Infrastructure.EntityFramework.Extensions.QueryableExtensions`
  *(static extension class with `LeftJoin`, `Page` and `ToListAsync` for `IQueryable<T>`)*

## Target Framework & Compatibility

The library targets **.NET 9.0** (`net9.0`). `Nullable` and `ImplicitUsings` are enabled in the
project.

Package dependencies:

- `Microsoft.EntityFrameworkCore` `9.0.23`
- `Infrastructure.Shared` (project reference; provides `PageOptionsModel`)

## Notes and known behaviors

- `AddEntityAsync`, `UpdateEntityAsync` and `RemoveEntityAsync` call `SaveChangesAsync` inside the
  method and detach the entity in a `finally` block. If saving fails, the entity is still detached.
- `UpdateEntityAsync` with a `null` or empty `updatedProperties` list calls `Update(entity)`, which
  marks **all** properties as modified. With a non-empty list only the listed properties are marked
  as modified; an unknown property name throws `InvalidOperationException` coming from EF Core.
- `UpdateEntityIfChangedAsync` requires a primary key on the entity type; otherwise it throws
  `InvalidOperationException`. The current row is loaded by `FindAsync` using the entity's key
  values.
- The behavior of `UpdateEntityIfChangedAsync` does **not** depend on whether the entity is tracked
  or not: the entity is detached first, the current row is loaded from the database by primary
  key and the listed properties are compared with it using `object.Equals`. The method therefore
  always executes one lookup `SELECT` by primary key.
- If the passed entity was tracked, detaching also guarantees that only the listed properties are
  updated: modifications to other properties that the change tracker had already noticed are not
  saved.
- If no listed property changed, `UpdateEntityIfChangedAsync` returns without calling
  `SaveChangesAsync` and without issuing an `UPDATE`. An entity with all identical values therefore
  produces no write command.
- Only properties whose values changed are passed to `UpdateEntityAsync`; the entity is detached
  after the operation as usual.
- If no row with the entity's primary key exists in the database, the method falls back to the
  standard `UpdateEntityAsync`. On a relational provider the `UPDATE` affects zero rows and EF Core
  throws `DbUpdateConcurrencyException` (the same behavior as a plain update of a non-existent row).
- With `updatedProperties` set to `null` or empty, all mapped scalar properties are compared; the
  primary key column itself is not included in the `UPDATE` because it does not change.
- Comparison is done on CLR values (`object.Equals`), not through EF Core value converters. Custom
  converters or value types with reference equality (for example arrays or some JSON-backed types)
  are compared by that default equality.
- `QueryableExtensions.LeftJoin` builds the expression tree through `GroupJoin` + `SelectMany`; the
  result selector parameters keep their original order `(outer, inner)`.
- `Page` computes the offset as `(PageNumber - 1) * PageSize` and performs no validation; invalid
  page options are passed to the query as is.
- `ToListAsync` applies paging only when `pageOptions` is not `null` and honors the supplied
  `CancellationToken`.

## Package Details

| Property | Value |
| --- | --- |
| Package ID | `Infrastructure.EntityFramework` |
| Version | `1.1.0` |
| Target framework | `.NET 9.0` |
| License | MIT |
| Authors | Sukhov A.A. |
| Repository | https://github.com/AntonSukhov/Infrastructure |
| Tags | `entity-framework`, `efcore`, `database`, `dotnet` |

## Related Packages

- **Infrastructure.Shared** — provides `PageOptionsModel` used by `Page` and `ToListAsync`.

## Feedback & Contributing

Infrastructure.EntityFramework is released as open source under the MIT license.
Bug reports and contributions are welcome at the GitHub repository.

## License

© 2026 Sukhov A.A. All rights reserved. Licensed under the MIT license.
