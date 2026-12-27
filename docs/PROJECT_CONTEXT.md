# Project Context — Tunning-system-WPF ("File Express")

> Master index for engineers and AI agents. Every path, symbol, and count below was verified against `main` @ `bbf46e3`. Deep dives live under [`docs/context/`](context/) and diagrams under [`docs/flows/`](flows/).

## 1. Executive Overview

- **What it is:** an early-stage Windows desktop client prototype (internally branded **"File Express"**) for automotive ECU tuning workflows: DTC (diagnostic trouble code) lookup, tuning solutions, and hex / 2D / 3D map views.
- **Target users:** automotive tuners / calibration technicians working with ECU flash files.
- **Primary capability today:** a MaterialDesign-themed WPF shell that demonstrates MVVM command-driven view navigation, singleton ViewModel caching, and global exception trapping.
- **Maturity:** **architecture prototype** — UI kernel implemented, backend/domain layers scaffolded but unlinked. See [`PRE_PUBLISH_AUDIT.md`](PRE_PUBLISH_AUDIT.md) for hygiene findings.

## 2. Tech Stack & Runtime Topology

| Component | Technology | Target | Notes |
| --- | --- | --- | --- |
| `Client.WPF` | C# + WPF (XAML), OutputType `WinExe` | `.NET Framework 4.8` | Active UI shell |
| `Client.Domain` | SDK-style class library | `net6.0` | Stub models + `ITool` |
| `Client.API` | SDK-style class library | `net6.0` | Stub `API` service |
| `Client.DTC` | SDK-style class library | `net6.0` | Stub `Tool` service |
| `Client.Solutions` | SDK-style class library | `net6.0` | Stub `Tool` service |
| UI packages | `MaterialDesignThemes 4.9.0`, `MaterialDesignColors 2.1.4`, `Microsoft.Xaml.Behaviors.Wpf 1.1.39` | `net48` via `packages.config` | Committed under `packages/` |
| Solution | Visual Studio 2022 (`17.6.33815.320`), 5 projects | Debug/Release · Any CPU | `Client.sln` |
| External services | **None** | — | No DB, no network calls, no env vars |

**Runtime topology:** single-process desktop app. Entry `Client.WPF.App.OnStartup` creates and shows `Views/MainWindow` (`1367×650`, `DataContext = {StaticResource main}` from `MainWindowViewModel`). No ports, no background workers, no IPC server.

## 3. Repository & Module Map

```text
Client.sln
Client.WPF/                 # ACTIVE
  App.xaml(.cs)             # Theme, DataTemplates, startup, exception handling
  Views/                    # MainWindow(.xaml/.cs), DTC, LogIN, Solutions
  Controls/                 # NavigationBar, SideTab, DTCTable, SolutionTable
  ViewModels/               # ViewModelBase, MainWindowViewModel, DTC/Login/solutions
  Commands/                 # UpdateCurrentViewModelCommand
  Models/                   # ObservableObject
  state/Navigator/          # INavigator, Navigator (+ ViewType enum)
  Properties/               # AssemblyInfo, empty Settings/Resources
  assets/                   # logo.* + 17 icon PNGs
Client.Domain/              # STUB: Models/{Account,Monitor,Solution,DTC/{DTCItem,DTCName,DTCTable}}, Services/ITool
Client.API/                 # STUB: Services/API
Client.DTC/                 # STUB: Services/Tool
Client.Solutions/           # STUB: Services/Tool (wrong namespace: Client.DTC.Services)
packages/                   # Committed NuGet packages (61 tracked files)
```

Full symbol catalog and solution GUIDs: [`context/01_architecture_and_modules.md`](context/01_architecture_and_modules.md).

## 4. Data Models & State Persistence

- **No database, no file persistence, no migrations.** State lives in memory:
  - `Navigator.CurrentViewModel` (backed by `_CurrentViewModel` setter that raises `OnPropertyChanged`).
  - Static singleton fields `currentView` inside `DTCViewModel`, `LoginViewModel`, `solutionsViewModel`.
- **Domain models are empty placeholders** (`internal class` with no members): `Client.Domain.Models.{Account, Monitor, Solution}`, `Client.Domain.Models.DTC.{DTCItem, DTCName, DTCTable}`. `Client.Domain.Services.ITool` is declared as a class, not an interface.
- **Static UI sample data:** `SideTab.xaml` shows placeholder `Hardware : 125545454554`, `Software : 125545454554`, `MAP PACK PLS`, `ORIGINAUN`.

## 5. API / UI Contracts

No HTTP, WebSocket, RPC, CLI, or MCP surfaces exist. The only contract is the internal MVVM navigation API:

| Surface | Location | Contract |
| --- | --- | --- |
| `ViewType` enum | `Client.WPF/state/Navigator/Navigator.cs` | `New, HEXView, Plot, Solution, Map, DTC, Login` |
| `INavigator` | `state/Navigator/INavigator.cs` | `CurrentViewModel`, `_CurrentViewModel`, `UpadteCurrentViwModelCommand` |
| `UpadteCurrentViewModelCommand.Execute(object)` | `Commands/UpdateCurrentViewModelCommand.cs` | Accepts `ViewType`; handles `Solution`, `DTC`, `Login`; other values are no-ops |
| DataTemplates | `Client.WPF/App.xaml` | `DTCViewModel→DTC`, `LoginViewModel→LogIN`, `solutionsViewModel→Solutions` |
| Global error surface | `App.xaml.cs::HandleException` | Shows modal `MessageBox` with `exception.Message` |
| `NavigationBar` buttons | `Controls/NavigationBar.xaml` | `New`, `HEXView`, `DTC`, `Solution`, `Plot` (2D), `Plot` (Website), `New` (3D) |

Controls/asset mapping and XAML defects: [`context/02_ui_controls_and_gaps.md`](context/02_ui_controls_and_gaps.md).

## 6. Core Execution Flows

**A. Startup** — `App.OnStartup` (`App.xaml.cs`) → `new Views.MainWindow()` → `InitializeComponent()` (resolves `DataContext` `main` = `MainWindowViewModel` with `Navigator = new Navigator()`) → `window.Show()` → subscribe `CurrentDomain_UnhandledException` and `Current_DispatcherUnhandledException` → `base.OnStartup(e)`.

**B. Navigation** — `NavigationBar` button `Command="{Binding UpadteCurrentViwModelCommand}"` + `CommandParameter="{x:Static Navi:ViewType.X}"` → `UpadteCurrentViewModelCommand.Execute` → `switch (viewType)` → `DTCViewModel.GetInstance()` / `solutionsViewModel.GetInstance()` / `LoginViewModel.GetInstance()` → returns cached singleton or allocates on first call → `Navigator._CurrentViewModel = vm` → `ObservableObject.OnPropertyChanged(nameof(CurrentViewModel))` → WPF binding resolves `DataTemplate` in `App.xaml` → renders `DTC` / `Solutions` / `LogIN` UserControl. Unhandled `ViewType` values (`New`, `HEXView`, `Plot`, `Map`) silently do nothing.

**C. Error handling** — UI thread exception → `Application.Current.DispatcherUnhandledException` → `Current_DispatcherUnhandledException` → `HandleException(e.Exception)` → `MessageBox.Show(...)` → `e.Handled = true`. Non-UI/domain exception → `AppDomain.CurrentDomain.UnhandledException` → `CurrentDomain_UnhandledException` → if `e.ExceptionObject is Exception`, `HandleException(exception)` (no `e.Handled` concept; process may still terminate).

> **Important:** at HEAD (`bbf46e3`), `MainWindow.xaml` only mounts `SideTab` in column 0; `NavigationBar` and a content host are not mounted, so flows B/C are wired in code but not reachable through the current window layout.

## 7. Configuration, Testing & Extension

- **Configuration:** none. `App.config` only sets `supportedRuntime v4.0 sku=.NETFramework,Version=v4.8`; `Settings.settings` is empty; `Resources.resx` has no resources. Zero environment variables.
- **Testing:** no test projects, no test runner, no CI workflows.
- **Build:** Windows + Visual Studio 2022 + .NET Framework 4.8 Developer Pack; `nuget restore Client.sln` then `msbuild Client.sln`.
- **Safe extension points:**
  1. Multi-target `Client.Domain`/etc. or migrate `Client.WPF` to `net6.0-windows` and add `<ProjectReference>`s.
  2. Re-mount `NavigationBar` + a `<ContentControl Content="{Binding Navigator.CurrentViewModel}"/>` in `MainWindow.xaml` column 1.
  3. Add `case ViewType.New/HEXView/Plot/Map` + DataTemplates for the remaining views.
  4. Implement real models in `Client.Domain.Models.*` and services in `Client.API`/`Client.DTC`/`Client.Solutions`.
- **Diagrams:** [`flows/01_system_architecture.excalidraw`](flows/01_system_architecture.excalidraw), [`flows/02_core_navigation_lifecycle.excalidraw`](flows/02_core_navigation_lifecycle.excalidraw), [`flows/03_exception_and_state_flow.excalidraw`](flows/03_exception_and_state_flow.excalidraw).
