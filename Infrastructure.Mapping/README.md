# Infrastructure.Mapping

Contract-first object mapping abstractions for translating data between application layers.

`Infrastructure.Mapping` is a small, dependency-free NuGet package that defines *what* a mapper does
without prescribing *how* it does it. Entities coming from a data layer are turned into models going
to an API or a view through a tiny set of interfaces, so business code depends on the contract rather
than on a concrete mapping library.

## About

The package provides:

- a) a simple `TSource` → `TDestination` mapping contract;
- b) a mapping contract that additionally accepts related data (`TData`) when the transformation
  depends on external context — for example, child entities loaded separately;
- c) extension methods that lift a single-object mapper to a collection and return the result as
  `IReadOnlyCollection<TDestination>`.

Everything is plain C# with no external package references: the package contains contracts and
collection helpers only. A concrete mapping strategy is supplied by the consumer — hand-written
mappers, or an adapter package such as **Infrastructure.Mapping.AutoMapper**.

## Features

| Feature | Type | Why it is useful |
| --- | --- | --- |
| Single-object mapping | `IMapper<TSource, TDestination>` | One-method contract; the simplest seam between layers. |
| Mapping with context | `IDataMapper<TSource, TDestination, TData>` | Passes related entities into the mapper, so no service locator or mutable state is needed. |
| Collection mapping | `CollectionMappingExtensions.Map` | Maps every element of a sequence with one call and returns a read-only result. |
| Collection mapping with context | `CollectionMappingExtensions.Map` | Same, reusing one `data` collection for every element. |

## Class Diagram

The whole public surface of the package: two independent contracts and one static helper class that
extends both.

```mermaid
classDiagram
    direction LR

    class IMapper {
        <<interface>>
        +Map(TSource source) TDestination
    }

    class IDataMapper {
        <<interface>>
        +Map() TDestination
    }

    class CollectionMappingExtensions {
        <<static>>
        +Map() IReadOnlyCollection
    }

    CollectionMappingExtensions ..> IMapper : extends
    CollectionMappingExtensions ..> IDataMapper : extends
```

Generic parameters are omitted on the diagram because Mermaid cannot render a generic argument list
containing a comma. The full signatures are:

- `IMapper<TSource, TDestination>.Map(TSource source) : TDestination`
- `IDataMapper<TSource, TDestination, TData>.Map(TSource source, IEnumerable<TData> data) : TDestination`
- `CollectionMappingExtensions.Map<TSource, TDestination>(this IMapper<TSource, TDestination> mapper, IEnumerable<TSource> sources) : IReadOnlyCollection<TDestination>`
- `CollectionMappingExtensions.Map<TSource, TDestination, TData>(this IDataMapper<TSource, TDestination, TData> mapper, IEnumerable<TSource> sources, IEnumerable<TData> data) : IReadOnlyCollection<TDestination>`

`IMapper` and `IDataMapper` are unrelated: there is no inheritance between them and no base class to
share, so a mapper implements exactly the contract it needs.

## Installation

```bash
dotnet add package Infrastructure.Mapping
```

or in the project file:

```xml
<ItemGroup>
  <PackageReference Include="Infrastructure.Mapping" Version="2.0.0" />
</ItemGroup>
```

## How to Use

### 1. Define entities and models

Entities (data layer):

```csharp
public class DepartmentEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class EmployeeEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DepartmentId { get; set; }
}
```

Models (API layer):

```csharp
using System.Collections.Generic;

public class DepartmentModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public IReadOnlyCollection<EmployeeModel> Employees { get; set; } = new EmployeeModel[0];
}

public class EmployeeModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
```

### 2. Implement a simple mapper

```csharp
using System;
using Infrastructure.Mapping.Interfaces;

public class EmployeeMapper : IMapper<EmployeeEntity, EmployeeModel>
{
    public EmployeeModel Map(EmployeeEntity source)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));

        return new EmployeeModel
        {
            Id = source.Id,
            Name = source.Name
        };
    }
}
```

### 3. Implement a mapper that needs related data

The department model has to embed its employees. Instead of giving the mapper a repository, the
employees are passed in as `TData` — the mapper stays a pure function and needs no DI beyond its
inner mapper:

```csharp
using System.Collections.Generic;
using System.Linq;
using Infrastructure.Mapping.Interfaces;

public class DepartmentMapper : IDataMapper<DepartmentEntity, DepartmentModel, EmployeeEntity>
{
    private readonly IMapper<EmployeeEntity, EmployeeModel> _employeeMapper;

    public DepartmentMapper(IMapper<EmployeeEntity, EmployeeModel> employeeMapper)
    {
        _employeeMapper = employeeMapper;
    }

    public DepartmentModel Map(DepartmentEntity source, IEnumerable<EmployeeEntity> data)
    {
        var employees = _employeeMapper.Map(
            data.Where(e => e.DepartmentId == source.Id));

        return new DepartmentModel
        {
            Id = source.Id,
            Name = source.Name,
            Employees = employees
        };
    }
}
```

`_employeeMapper.Map(...)` is the extension method from
`Infrastructure.Mapping.Extensions`, not a member of `IDataMapper<,,>` — add the
`using Infrastructure.Mapping.Extensions;` directive to make it visible.

### 4. Map a collection

```csharp
using System.Collections.Generic;
using Infrastructure.Mapping.Extensions;

public class Demo
{
    public static void Run()
    {
        var employees = new List<EmployeeEntity>
        {
            new EmployeeEntity { Id = 1, Name = "Employee1", DepartmentId = 1 },
            new EmployeeEntity { Id = 2, Name = "Employee2", DepartmentId = 1 },
        };

        var departments = new List<DepartmentEntity>
        {
            new DepartmentEntity { Id = 1, Name = "Department1" },
            new DepartmentEntity { Id = 2, Name = "Department2" }
        };

        IMapper<EmployeeEntity, EmployeeModel> employeeMapper = new EmployeeMapper();
        var departmentMapper = new DepartmentMapper(employeeMapper);

        IReadOnlyCollection<DepartmentModel> departmentModels =
            departmentMapper.Map(departments, employees);

        IReadOnlyCollection<EmployeeModel> employeeModels =
            employeeMapper.Map(employees);
    }
}
```

`departmentModels` contains one `DepartmentModel` per department, each embedding its own employees;
`employeeModels` contains every employee once.

### 5. Register mappers in a DI container

The contracts are generic, so register the open generic type when many pairs are mapped:

```csharp
using Infrastructure.Mapping.Interfaces;

services.AddSingleton(typeof(IMapper<,>), typeof(EmployeeMapper));
services.AddSingleton(typeof(IDataMapper<,,>), typeof(DepartmentMapper));
```

For a single pair, register the closed type instead:

```csharp
services.AddSingleton<IMapper<EmployeeEntity, EmployeeModel>, EmployeeMapper>();
```

## Main Types

The main types provided by this library are:

- `Infrastructure.Mapping.Interfaces.IMapper<TSource, TDestination>`
  *(contract for mapping a single object from one type to another)*
- `Infrastructure.Mapping.Interfaces.IDataMapper<TSource, TDestination, TData>`
  *(contract for mapping with an additional collection of related data)*
- `Infrastructure.Mapping.Extensions.CollectionMappingExtensions`
  *(static class with `Map` extension methods that map a whole sequence to
  `IReadOnlyCollection<TDestination>`)*

## Target Framework & Compatibility

The library targets **.NET Standard 2.0**, so it can be consumed from .NET Framework 4.6.1+,
.NET Core 2.0+, any modern .NET (5+), and Mono/Xamarin runtimes.

`Nullable` and `ImplicitUsings` are disabled in this project, and each file declares its `using`
directives explicitly; `LangVersion` is set to `latest`, so modern C# syntax remains available.
The package has **no package dependencies**.

## Notes and known behaviors

- The package contains **no implementations** — only interfaces and extension methods. Use
  hand-written mappers or take **Infrastructure.Mapping.AutoMapper** for an AutoMapper-based adapter.
- Both `Map` extension methods throw `ArgumentNullException` when `mapper` or `sources` is `null`.
  `data` is **not** validated: a `null` `data` reaches the mapper implementation as is, and whether it
  fails depends on that implementation.
- Collection mapping is **eager**: the source sequence is enumerated once through `ToList()` and the
  returned `IReadOnlyCollection<TDestination>` is a materialized `List<TDestination>`. Deferred or
  streaming mapping is not provided.
- A `null` element inside `sources` is passed to `Map` as a `null` argument; the single-object mapper
  decides whether to throw or to return `null`.
- An empty `sources` sequence yields an empty collection — `Map` is never called.
- For the `IDataMapper` overload the **same** `data` collection is passed for every source element;
  filtering to the relevant part is the responsibility of the mapper implementation.
- `sources` is enumerated once. If it comes from a lazy `IQueryable` or an iterator with side effects,
  those side effects happen inside the extension method.
- There are no asynchronous members and no `CancellationToken` overloads. Wrap asynchronous access in
  the consuming code.
- Because `Nullable` is disabled, the compiler emits no warnings for passing `null` where a mapper
  expects a non-null value; the runtime checks above are the only guard.

## Package Details

| Property | Value |
| --- | --- |
| Package ID | `Infrastructure.Mapping` |
| Version | `2.0.0` |
| Target framework | `.NETStandard 2.0` |
| License | MIT |
| Authors | Sukhov A.A. |
| Repository | https://github.com/AntonSukhov/Infrastructure |
| Tags | `mapping`, `dotnet` |

## Feedback & Contributing

Infrastructure.Mapping is released as open source under the MIT license.
Bug reports and contributions are welcome at the GitHub repository.

## License

© 2026 Sukhov A.A. All rights reserved. Licensed under the MIT license.