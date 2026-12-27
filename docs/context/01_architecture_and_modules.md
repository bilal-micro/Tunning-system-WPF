# 01 — Architecture & Modules

> **Historical baseline notice:** this document describes the pre-rewrite `main` @ `bbf46e3` snapshot and is kept for historical reference only. The repository has since been remediated and is now **paused at the offline stub layer (no real backend planned)** — libraries multi-target `net48;net6.0`, are referenced by `Client.WPF`, `ITool` is a public interface, `Client.Solutions.Services.Tool` namespace is fixed, and `Client.Tests` exists. For the current state see [`README.md`](../../README.md) and [`docs/PRE_PUBLISH_AUDIT.md`](../PRE_PUBLISH_AUDIT.md).

Verified against `main` @ `bbf46e3`. Solution format: Visual Studio 2022 (`17.6.33815.320`), `SolutionGuid = {74DE4F9B-246A-455F-B630-A43563E4296A}`.

## Solution Projects

| Project | csproj | ProjectGuid | Target | Output | State |
| --- | --- | --- | --- | --- | --- |
| `Client.WPF` | `Client.WPF/Client.WPF.csproj` (legacy MSBuild, ToolsVersion 15.0) | `{49C7B68A-2CAE-4AA5-8D62-783AB3DAFE96}` | `net48` (`TargetFrameworkVersion v4.8`) | `WinExe`, `Client.WPF.exe` | **Active** |
| `Client.Domain` | `Client.Domain/Client.Domain.csproj` (SDK-style) | `{B7264A6F-8124-42F4-AFD7-C5E346D3B97B}` | `net6.0` | Library | Scaffolded stub |
| `Client.API` | `Client.API/Client.API.csproj` (SDK-style) | `{0E863DBC-E6B1-49A9-A79E-08379C53B79C}` | `net6.0` | Library | Scaffolded stub |
| `Client.DTC` | `Client.DTC/Client.DTC.csproj` (SDK-style) | `{18023B50-C8FF-4FC2-A9DF-9D6905DD1B55}` | `net6.0` | Library | Scaffolded stub |
| `Client.Solutions` | `Client.Solutions/Client.Solutions.csproj` (SDK-style) | `{EB88A69E-48BB-424C-BF7B-7E77120DDEDA}` | `net6.0` | Library | Scaffolded stub |

- All five projects have `Debug|Any CPU` and `Release|Any CPU` configurations in `Client.sln`.
- **No `<ProjectReference>` exists** in any csproj; the libraries are not consumed by `Client.WPF` and there are no NuGet references inside the `net6.0` libraries.
- `Client.WPF.csproj` references MaterialDesign via HintPaths into `..\packages\` and imports `MaterialDesignThemes.targets` with an `EnsureNuGetPackageBuildImports` guard (`Client.WPF.csproj:203-209`).

## Active Shell — `Client.WPF`

### Composition root (`App.xaml` / `App.xaml.cs`)

- Merged theme dictionaries: `MaterialDesignTheme.Dark.xaml`, `MaterialDesignTheme.Defaults.xaml`, `MaterialDesignColor.Blue.xaml` (Primary), `MaterialDesignColor.LightBlue.xaml` (Accent).
- Global resource `main` = `MainWindowViewModel` (`App.xaml`), consumed by `MainWindow.xaml` via `DataContext="{StaticResource main}"`.
- Implicit styles for `UserControl` (background `#FEFBF6`), `TextBox` (outlined, width 400, height 50), `TextBlock` (`MaterialDesignBody1TextBlock`), and `Button` (`MaterialDesignFlatAccentBgButton`, width 120).
- `OnStartup` order: create + `Show()` `MainWindow` → subscribe `AppDomain.CurrentDomain.UnhandledException` and `Application.Current.DispatcherUnhandledException` → `base.OnStartup(e)`.
- `HandleException(Exception)` shows `MessageBox.Show($"An error occurred: {exception.Message}", "Error", OK, Error)`.

### MVVM kernel

| Symbol | File | Responsibility |
| --- | --- | --- |
| `ObservableObject` | `Models/ObservableObject.cs` | Implements `INotifyPropertyChanged`; protected `OnPropertyChanged(string)` |
| `ViewModelBase` | `ViewModels/ViewModelBase.cs` | Empty marker class (does **not** inherit `ObservableObject`) |
| `MainWindowViewModel` | `ViewModels/MainWindowViewModel.cs` | Exposes `INavigator Navigator { get; set; } = new Navigator();` |
| `ViewType` | `state/Navigator/Navigator.cs` | Enum: `New, HEXView, Plot, Solution, Map, DTC, Login` |
| `INavigator` | `state/Navigator/INavigator.cs` | `CurrentViewModel { get; set; }`, `_CurrentViewModel { get; set; }`, `UpadteCurrentViwModelCommand { get; }` (typo preserved) |
| `Navigator` | `state/Navigator/Navigator.cs` | `ObservableObject` + `INavigator`; `_CurrentViewModel` setter assigns `CurrentViewModel` then `OnPropertyChanged(nameof(CurrentViewModel))`; getter returns new `UpadteCurrentViewModelCommand(this)` per access |
| `UpadteCurrentViewModelCommand` | `Commands/UpdateCurrentViewModelCommand.cs` | `CanExecute` always true; `Execute` switches on `ViewType` (`Solution`, `DTC`, `Login` only) assigning `GetInstance()` singletons to `_navigator._CurrentViewModel` |
| `DTCViewModel`, `LoginViewModel`, `solutionsViewModel` | `ViewModels/*.cs` | Each has `private static` instance + `GetInstance()` lazy singleton |
| `DataTemplate`s | `App.xaml` | Map the three ViewModel types to `Views/DTC`, `Views/LogIN`, `Views/Solutions` |

Note: `INavigator.CurrentViewModel` / `_CurrentViewModel` are plain properties (no own `PropertyChanged`); notification occurs because `Navigator` derives from `ObservableObject`. `NavigationBar` binds `UpadteCurrentViwModelCommand` and `CommandParameter` to `ViewType` static values, which requires a `Navigator`/`MainWindowViewModel` in the DataContext of the mounted control.

### UI Views & Controls

| Element | File | State |
| --- | --- | --- |
| `MainWindow` | `Views/MainWindow.xaml(.cs)` | `1367×650`, two-column grid: `0.3*` + `*`; only `SideTab` mounted in column 0 (`Border` margin 7); column 1 blank |
| `DTC` | `Views/DTC.xaml(.cs)` | Empty `Grid` |
| `LogIN` | `Views/LogIN.xaml(.cs)` | Empty `Grid` |
| `Solutions` | `Views/Solutions.xaml(.cs)` | Empty `Grid` |
| `NavigationBar` | `Controls/NavigationBar.xaml(.cs)` | Horizontal `StackPanel`, brand image + "File Express", 7 buttons bound to `UpadteCurrentViwModelCommand` |
| `SideTab` | `Controls/SideTab.xaml(.cs)` | 7-row grid: logo, search box+button, Brand combo, Model combo, hardware/software `ListView`, placeholder labels (row 10) |
| `DTCTable` | `Controls/DTCTable.xaml(.cs)` | Empty `Grid` |
| `SolutionTable` | `Controls/SolutionTable.xaml(.cs)` | Empty `Grid` |

## Scaffolded Libraries — `net6.0` Stubs

All are `internal class` placeholders with no members, `ImplicitUsings=enable`, `Nullable=enable`.

| Project | Files | Namespace(s) |
| --- | --- | --- |
| `Client.Domain` | `Models/Account.cs`, `Models/Monitor.cs`, `Models/Solution.cs`, `Models/DTC/DTCItem.cs`, `Models/DTC/DTCName.cs`, `Models/DTC/DTCTable.cs`, `Services/ITool.cs` | `Client.Domain.Models`, `Client.Domain.Models.DTC`, `Client.Domain.Services` |
| `Client.API` | `Services/API.cs` | `Client.API.Services` |
| `Client.DTC` | `Services/Tool.cs` | `Client.DTC.Services` |
| `Client.Solutions` | `Services/Tool.cs` | **`Client.DTC.Services`** (namespace mismatch) |

> `ITool` is declared `internal class ITool` rather than an interface. `Client.Solutions.Services.Tool` declares `namespace Client.DTC.Services`, which would collide with `Client.DTC.Services.Tool` if both projects were referenced together.

## Git Evolution

| Commit | Date | Subject | Milestone |
| --- | --- | --- | --- |
| `3bd9e21` | 2024-04-06 | Initial commit | Repo scaffold |
| `20eb6f5` | 2024-04-06 | initail commit | Early layout |
| `9cf5eb5` | 2024-04-18 | initial pattern | Initial MVVM pattern |
| `a79e5f3` | 2024-04-19 | starter code | Starter shell + libraries |
| `064fb2c` | 2024-04-21 | SOMETHINGS | `NavigationBar` + content host mounted (per prior plan analysis) |
| `2ef4d08` | 2024-06-24 | establish new design and finish sidebar | `MainWindow` reduced to `SideTab` layout |
| `bbf46e3` | 2024-07-04 | `.` | HEAD |

## Build & Runtime Notes

- `Client.WPF` is Windows-only (`net48`); packages restored via `packages.config`.
- No `App.xaml` resource key/dictionary for views beyond the three `DataTemplate`s.
- No `ProjectReference` bridging `net48` ↔ `net6.0`; the `net6.0` projects currently build standalone (`dotnet build`).
- Repo hygiene issue: `packages/`, `.vs/`, `*/obj/`, `*/bin/` are tracked. See `docs/PRE_PUBLISH_AUDIT.md`.
