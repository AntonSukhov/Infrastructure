# Infrastructure.MvvmBase

Base classes for loading indicators and background operations in XAML applications.

`Infrastructure.MvvmBase` is a small, cross-platform NuGet package that provides a reusable base class
for view models which need to show a loading state while long-running operations execute on a
background thread. It builds on `Infrastructure.Foundation` so the same base class can be used
with or without a specific architectural pattern.

## About

The package provides:

- a) `LoadingViewModelBase` — a base class that extends `NotifyPropertyChangedValueStoreBase` and
  adds an `IsLoading` indicator and a `RunWithLoading<T>` method for safe background execution;
- b) the `IsLoading` state is set and cleared by the base class itself, so the client code needs no
  `try`/`finally` around a long operation;
- c) the completion callback is posted back to the calling context, so it can touch bound properties
  safely.

Everything targets `.NET Standard 2.0` and has no reference to WPF or any UI framework: the base
class only uses `System.Threading.Tasks` and the binding primitives from `Infrastructure.Foundation`.

## Features

| Feature | Type | Why it is useful |
| --- | --- | --- |
| Loading state | `IsLoading` | Boolean property, backed by the field-free store of `NotifyPropertyChangedValueStoreBase`. |
| Background execution | `RunWithLoading<T>` | Starts `backgroundWork` on a thread pool thread, sets `IsLoading = true` before and `false` after, and invokes `onCompleted` with the result on the calling context. |
| Field-free store | `GetValue<T>()` / `SetValue<T>(value)` | Inherited from `NotifyPropertyChangedValueStoreBase`; properties need no backing fields. |

## Class Diagram

```mermaid
classDiagram
    direction LR

    class NotifyPropertyChangedValueStoreBase {
        #GetValue~T~() T
        #SetValue~T~(T value) bool
    }

    class LoadingViewModelBase {
        +bool IsLoading
        #RunWithLoading~T~()
    }

    NotifyPropertyChangedValueStoreBase <|-- LoadingViewModelBase
```

- `IsLoading` is a field-free property using `GetValue<T>()` / `SetValue<T>(value)` inherited from
  `NotifyPropertyChangedValueStoreBase`; no backing field is needed.
- `RunWithLoading<T>` is a protected method: it starts `backgroundWork` on a thread pool thread,
  sets `IsLoading = true` before and `false` after, and invokes `onCompleted` with the result on
  the calling context. It captures the current `SynchronizationContext` (usually the UI thread) at
  the moment the method is called.
- The method is `async void` — it is intended to be called from a command handler or property setter
  where fire-and-forget semantics are expected. Never `await` the result directly.

## Installation

```bash
dotnet add package Infrastructure.MvvmBase
```

or in the project file:

```xml
<ItemGroup>
  <PackageReference Include="Infrastructure.MvvmBase" Version="1.0.0" />
</ItemGroup>
```

## How to Use

### 1. Inherit from `LoadingViewModelBase`

```csharp
using System.Collections.Generic;
using Infrastructure.Mvvm.ViewModels;

public class DataViewModel : LoadingViewModelBase
{
    private readonly IDataService _dataService;

    public DataViewModel(IDataService dataService)
    {
        _dataService = dataService;
    }

    public string Title
    {
        get => GetValue<string>();
        set => SetValue(value);
    }

    public List<string> Items
    {
        get => GetValue<List<string>>();
        set => SetValue(value);
    }
}
```

The base class already provides `IsLoading` and the field-free `GetValue<T>()` / `SetValue<T>(value)`
store inherited from `NotifyPropertyChangedValueStoreBase`, so bound properties need no backing
fields. Specify the type argument in the getter: C# cannot infer `T` from the property type.

### 2. Run a long operation with a loading indicator

`RunWithLoading<T>` is `protected`, so it is called from inside the derived class — typically from
a command handler:

```csharp
using System.Collections.Generic;
using Infrastructure.Foundation.Commands;
using Infrastructure.Mvvm.ViewModels;

public class DataViewModel : LoadingViewModelBase
{
    private readonly IDataService _dataService;

    public RelayCommand LoadCommand { get; }

    public DataViewModel(IDataService dataService)
    {
        _dataService = dataService;
        LoadCommand = new RelayCommand(_ => LoadData());
    }

    public List<string> Items
    {
        get => GetValue<List<string>>();
        private set => SetValue(value);
    }

    private void LoadData()
    {
        RunWithLoading(
            backgroundWork: () => _dataService.GetAllItems(),
            onCompleted: items => Items = items);
    }
}
```

The `IsLoading` property is `true` while `_dataService.GetAllItems()` executes and becomes `false`
when `onCompleted` finishes. Bind it to a busy indicator, an overlay, or the `IsEnabled` state of a
control:

```xml
<ProgressBar IsIndeterminate="True"
             Visibility="{Binding IsLoading, Converter={StaticResource BooleanToVisibilityConverter}}" />
```

## Main Types

The main types provided by this library are:

- `Infrastructure.Mvvm.ViewModels.LoadingViewModelBase`
  *(base class extending `NotifyPropertyChangedValueStoreBase` with `IsLoading` property and
  `RunWithLoading<T>` method for background operations)*

## Target Framework & Compatibility

The library targets **.NET Standard 2.0**, so it can be consumed from .NET Framework 4.6.1+,
.NET Core 2.0+, any modern .NET (5+), and Mono/Xamarin runtimes.

`Nullable` and `ImplicitUsings` are disabled in this project, and each file declares its `using`
directives explicitly. The package depends on **Infrastructure.Foundation** (which itself has no
NuGet dependencies).

## Notes and known behaviors

- `RunWithLoading<T>` is `async void` — it is designed to be called from command handlers or
  event callbacks where fire-and-forget is appropriate. Do not `await` the method directly.
- The method captures the current `SynchronizationContext` at the call site. If a context exists
  (typical in WPF/WinForms/UWP), `onCompleted` is posted back to the UI thread. If no context
  exists, `onCompleted` runs on the thread pool thread.
- Because `RunWithLoading<T>` is `async void`, exceptions thrown inside `backgroundWork` or
  `onCompleted` cannot be caught by the caller. They are raised on the captured `SynchronizationContext`
  (in WPF, they go to `Dispatcher.UnhandledException`). If you need error handling, wrap the code
  inside the delegate lambdas:

```csharp
public void LoadData()
{
    RunWithLoading(
        backgroundWork: () =>
        {
            try { return _dataService.GetAllItems(); }
            catch (Exception ex) { /* handle */ throw; }
        },
        onCompleted: items => { /* handle result */ });
}
```

- The method does not cancel ongoing work. If `LoadData` is called twice before the first
  operation completes, two concurrent operations run in parallel. Callers should manage
  concurrency explicitly (for example, by checking `IsLoading` before starting a new operation).
- `IsLoading` follows the same change-notification semantics as any field-free property:
  setting it to the same value it already holds raises no `PropertyChanged` event.
- No marshalling to the UI thread is performed outside of `RunWithLoading<T>`. Set bound
  properties from the UI thread or dispatch in the consuming application.

## Package Details

| Property | Value |
| --- | --- |
| Package ID | `Infrastructure.MvvmBase` |
| Version | `1.0.0` |
| Target framework | `.NETStandard 2.0` |
| License | MIT |
| Authors | Sukhov A.A. |
| Repository | https://github.com/AntonSukhov/Infrastructure |
| Tags | `wpf`, `background`, `loading`, `dotnet` |

## Feedback & Contributing

Infrastructure.MvvmBase is released as open source under the MIT license.
Bug reports and contributions are welcome at the GitHub repository.

## License

© 2026 Sukhov A.A. All rights reserved. Licensed under the MIT license.
