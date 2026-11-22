# Infrastructure.Mapping.AutoMapper

An AutoMapper adapter that plugs the AutoMapper engine into the `Infrastructure.Mapping` contracts.

`Infrastructure.Mapping.AutoMapper` is a small NuGet package that exposes a single generic class
implementing `IMapper<TSource, TDestination>` on top of AutoMapper's own `IMapper`. It lets an
application keep its mapping contracts free of AutoMapper while still delegating the actual work to
the AutoMapper engine.

## About

The package provides:

- a) `Mapper<TSource, TDestination>` — an `IMapper<TSource, TDestination>` implementation backed by
  AutoMapper;
- b) a single point of contact with AutoMapper, so the rest of the solution depends on
  `Infrastructure.Mapping` instead of `AutoMapper`;
- c) constructor-level registration in a DI container via the open generic type definition.

Everything targets `.NET Standard 2.0`. The package references **AutoMapper** and
**Infrastructure.Mapping** and adds no other dependencies.

## Features

| Feature | Type | Why it is useful |
| --- | --- | --- |
| AutoMapper adapter | `Mapper<TSource, TDestination>` | Implements the `Infrastructure.Mapping` contract over `AutoMapper.IMapper.Map<TDestination>`. |
| Contract isolation | `IMapper<TSource, TDestination>` | Consumers inject the project contract, not `AutoMapper.IMapper`. |
| Open generic registration | `typeof(IMapper<,>)` / `typeof(Mapper<,>)` | One registration serves every source/destination pair. |

## Class Diagram

The whole public surface of the package: one adapter class that implements the project contract and
delegates to AutoMapper.

```mermaid
classDiagram
    direction LR

    class IMapper {
        <<interface>>
        +Map(TSource source) TDestination
    }

    class AutoMapperIMapper["AutoMapper.IMapper"] {
        <<interface>>
        +Map()
    }

    class Mapper {
        +Map(TSource source) TDestination
    }

    Mapper ..|> IMapper
    Mapper ..> AutoMapperIMapper : delegates to
```

Generic parameters are omitted on the diagram because Mermaid cannot render a generic argument list
containing a comma; the node named `Mapper` is `Mapper<TSource, TDestination>`, and `IMapper` is
`Infrastructure.Mapping.Interfaces.IMapper<TSource, TDestination>`. The full member list is:

- `Mapper<TSource, TDestination>.Mapper(AutoMapper.IMapper mapper)` — constructor
- `Mapper<TSource, TDestination>.Map(TSource source) : TDestination`

Both interfaces are named `IMapper`, which is why the diagram labels the AutoMapper one explicitly.
See [Notes and known behaviors](#notes-and-known-behaviors) for how to disambiguate them in code.

## Installation

```bash
dotnet add package Infrastructure.Mapping.AutoMapper
```

or in the project file:

```xml
<ItemGroup>
  <PackageReference Include="Infrastructure.Mapping.AutoMapper" Version="2.0.0" />
</ItemGroup>
```

## How to Use

### 1. Define entities and models

Entities (data access layer):

```csharp
public class DepartmentEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
```

Models (business layer):

```csharp
public class DepartmentModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
```

### 2. Describe the mapping with an AutoMapper profile

```csharp
using AutoMapper;

public class DepartmentMappingProfile : Profile
{
    public DepartmentMappingProfile()
    {
        CreateMap<DepartmentEntity, DepartmentModel>();
    }
}
```

### 3. Register AutoMapper and the adapter in the DI container

In `Startup.ConfigureServices` or `Program.cs`:

```csharp
using AutoMapper;
using Infrastructure.Mapping.AutoMapper;
using Infrastructure.Mapping.Interfaces;

services.AddAutoMapper(config => { }, typeof(DepartmentMappingProfile));

services.AddSingleton(typeof(IMapper<,>), typeof(Mapper<,>));
```

The second line maps the **project** contract `IMapper<TSource, TDestination>` to the adapter. Because
both this package and AutoMapper expose an `IMapper`, qualify the ambiguous name explicitly if the
file imports both namespaces:

```csharp
using ProjectMapper = Infrastructure.Mapping.Interfaces.IMapper<,>;
using AutoMapperMapper = AutoMapper.IMapper;
```

### 4. Consume the contract from a service

```csharp
using Infrastructure.Mapping.Interfaces;

public class DepartmentService : IDepartmentService
{
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IMapper<DepartmentEntity, DepartmentModel> _departmentMapper;

    public DepartmentService(
        IDepartmentRepository departmentRepository,
        IMapper<DepartmentEntity, DepartmentModel> departmentMapper)
    {
        _departmentRepository = departmentRepository;
        _departmentMapper = departmentMapper;
    }

    public DepartmentModel GetDepartmentById(int departmentId)
    {
        var departmentEntity = _departmentRepository.GetDepartmentById(departmentId);

        return _departmentMapper.Map(departmentEntity);
    }
}
```

The service knows nothing about AutoMapper: it only sees `IMapper<TSource, TDestination>`.

### 5. Map a collection through the extension methods

`Infrastructure.Mapping` provides collection overloads for the same contract:

```csharp
using System.Collections.Generic;
using Infrastructure.Mapping.Extensions;
using Infrastructure.Mapping.Interfaces;

public IEnumerable<DepartmentModel> GetAllDepartments(
    IEnumerable<DepartmentEntity> entities,
    IMapper<DepartmentEntity, DepartmentModel> mapper)
{
    IReadOnlyCollection<DepartmentModel> models = mapper.Map(entities);

    return models;
}
```

## Main Types

The main types provided by this library are:

- `Infrastructure.Mapping.AutoMapper.Mapper<TSource, TDestination>`
  *(implementation of `IMapper<TSource, TDestination>` that delegates to `AutoMapper.IMapper`)*

## Target Framework & Compatibility

The library targets **.NET Standard 2.0**, so it can be consumed from .NET Framework 4.6.1+,
.NET Core 2.0+, any modern .NET (5+), and Mono/Xamarin runtimes.

`Nullable` and `ImplicitUsings` are disabled in this project, and each file declares its `using`
directives explicitly; `LangVersion` is set to `latest`. The package depends on
**Infrastructure.Mapping 2.0.0** and **AutoMapper 17.0.0**.

## Notes and known behaviors

- The adapter is a thin wrapper: `Map(source)` is a direct call to
  `AutoMapper.IMapper.Map<TDestination>(source)`. No caching, no additional transformation and no
  collection handling are added — use `CollectionMappingExtensions` from `Infrastructure.Mapping`
  for collections.
- `ArgumentNullException` is thrown from the constructor when the AutoMapper `IMapper` instance is
  `null`. `source` is **not** validated by the adapter; AutoMapper handles a `null` source according
  to its own rules.
- Two `IMapper` types are in scope in typical consumer code: `AutoMapper.IMapper` (non-generic) and
  `Infrastructure.Mapping.Interfaces.IMapper<,>` (generic). They do not conflict as long as only one
  namespace is imported; otherwise use a `using` alias or a fully qualified name.
- Register the adapter as an **open generic** (`typeof(IMapper<,>)` / `typeof(Mapper<,>)`). A closed
  registration is required per pair and is easy to forget.
- The adapter implements only `IMapper<TSource, TDestination>`. There is no `IDataMapper<,,>`
  implementation in this package — implement it manually when mapping needs related data.
- AutoMapper is licensed under Lucky Penny's commercial licensing terms from version 16 onward. A
  license key must be supplied for production use, either through the `AUTOMAPPER_LICENSE_KEY` (or
  `LUCKYPENNY_LICENSE_KEY`) environment variable or via `cfg.LicenseKey` during registration.
- AutoMapper 17.0.0 includes the `MaxDepth` fixes for constructor-parameter, polymorphic, dictionary
  and dynamic mapping paths (GHSA-6vhm-j9h7-f9gh, GHSA-gpwp-5797-mjff). Mapping deeply nested,
  attacker-controlled input no longer terminates the process with `StackOverflowException`; an
  insufficient-execution-stack condition surfaces as a catchable exception instead. Keep the
  dependency at 17.0.0 or newer, and note that a consumer project referencing an older AutoMapper
  directly wins by NuGet's highest-version rule only if it raises its own version too.
- Because `Nullable` is disabled, the compiler emits no warnings for passing `null` to `Map`; AutoMapper
  behavior for a `null` source is the only guard.
- No marshalling to a UI thread is performed. Call `Map` from whatever thread the surrounding
  operation uses.

## Package Details

| Property | Value |
| --- | --- |
| Package ID | `Infrastructure.Mapping.AutoMapper` |
| Version | `2.0.0` |
| Target framework | `.NETStandard 2.0` |
| License | MIT |
| Authors | Sukhov A.A. |
| Repository | https://github.com/AntonSukhov/Infrastructure |
| Tags | `mapping`, `dotnet` |

## Related Packages

- **Infrastructure.Mapping** — the contracts (`IMapper<,>`, `IDataMapper<,,>`) and collection
  extension methods this package implements.

## Feedback & Contributing

Infrastructure.Mapping.AutoMapper is released as open source under the MIT license.
Bug reports and contributions are welcome at the GitHub repository.

## License

© 2026 Sukhov A.A. All rights reserved. Licensed under the MIT license.
