# Tunning-system-WPF — File Express

**An automotive ECU calibration desktop client prototype exploring a layered, MVVM WPF architecture for DTC lookup, tuning solutions, and hex / 2D / 3D map views.**

[![.NET Framework](https://img.shields.io/badge/.NET_Framework-4.8-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/UI-WPF-512BD4?logo=windows&logoColor=white)](https://learn.microsoft.com/dotnet/desktop/wpf/)
[![.NET 6.0](https://img.shields.io/badge/Libraries-net6.0-512BD4?logo=dotnet&logoColor=white)](#solution-topology)
[![MaterialDesignThemes](https://img.shields.io/badge/MaterialDesignThemes-4.9.0-1976D2)](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit)
[![Visual Studio](https://img.shields.io/badge/Visual_Studio-2022-5C2D91?logo=visualstudio&logoColor=white)](https://visualstudio.microsoft.com/)
[![Status](https://img.shields.io/badge/status-architecture_prototype-orange)](#current-status)

> **Honest status:** this is an early-stage architectural prototype. The active `.NET Framework 4.8` WPF shell demos MVVM command navigation, MaterialDesign dark theming, `DataTemplate` view resolution, and global exception handling. The four `net6.0` class libraries are **scaffolded stubs** and are not yet referenced by `Client.WPF`. No ECU binary parser, database, HTTP client, or authentication logic is implemented yet — see [Current Status](#current-status) and [`docs/PRE_PUBLISH_AUDIT.md`](docs/PRE_PUBLISH_AUDIT.md).

![File Express — Live MVVM Architecture Simulation](docs/assets/flow-simulation.svg)

*Zero-download animated SVG preview (18s seamless loop) of the real navigation, singleton reuse, and failure/recovery wiring. For interactive Play/Pause and scenario stepping, open [`showcase/demo.html`](showcase/demo.html).*

---

## The Problem & Architectural Approach

Tuning workflows mix several distinct concerns: flash/binary inspection (hex, 2D, 3D maps), fault-code diagnostics (DTC), tuning-solution catalogues, and account/API access. Bundling those into one WPF code-behind project makes later iteration expensive.

This repository prototypes a **five-project layered solution** that keeps the WPF UI shell (`Client.WPF`) isolated from the planned backend/domain layers (`Client.Domain`, `Client.API`, `Client.DTC`, `Client.Solutions`), and wires rendering through an **MVVM navigation kernel**:

- `Navigator` owns a `CurrentViewModel` and exposes an `ICommand`.
- `UpadteCurrentViewModelCommand` maps a `ViewType` enum to a lazily-created singleton ViewModel.
- WPF `DataTemplate`s in `App.xaml` resolve the matching view (`DTCViewModel → DTC`, `LoginViewModel → LogIN`, `solutionsViewModel → Solutions`).
- Two global exception hooks (`DispatcherUnhandledException`, `AppDomain.UnhandledException`) funnel errors into `HandleException`.

**Current trade-off:** the shell targets `net48` because WPF is easiest to iterate on there, while the new libraries target SDK-style `net6.0`. Bridging that boundary (multi-targeting or upgrading the shell to `net6.0-windows`) is the next architectural step.

---

## Solution Topology

```mermaid
flowchart TB
    subgraph APP["Client.WPF — .NET Framework 4.8 · ACTIVE"]
        APPC["App.xaml.cs\nOnStartup + exception hooks"]
        MW["Views/MainWindow.xaml\nColumn 0: SideTab / Column 1: empty"]
        NAV["Controls/NavigationBar.xaml"]
        CMD["Commands/\nUpadteCurrentViewModelCommand"]
        NST["state/Navigator/\nNavigator + INavigator"]
        VM["ViewModels\nDTC · Login · solutions singletons"]
        DTP["App.xaml DataTemplates\nVM → View"]
        NAV -->|"CommandParameter: ViewType"| CMD
        CMD -->|"_CurrentViewModel ="| NST
        NST -->|"PropertyChanged"| DTP
        VM -->|"GetInstance()"| CMD
    end

    subgraph STUB["net6.0 SDK libraries — SCAFFOLDED STUBS (not referenced)"]
        DOM["Client.Domain\nModels + ITool stub"]
        API["Client.API\nServices/API stub"]
        DTC["Client.DTC\nServices/Tool stub"]
        SOL["Client.Solutions\nServices/Tool stub (namespace mismatch)"]
    end

    MW -.->|"unused at HEAD"| NAV
    APPC -.->|"shows"| MW
    DTP -.->|"resolves"| MW
    APP -. planned ProjectReference .-> DOM
    APP -. planned ProjectReference .-> API
    APP -. planned ProjectReference .-> DTC
    APP -. planned ProjectReference .-> SOL

    classDef active fill:#d3f9d8,stroke:#2f9e44,color:#1b3b1f
    classDef stub fill:#f1f3f5,stroke:#868e96,stroke-dasharray: 5 5,color:#343a40
    class APPC,MW,NAV,CMD,NST,VM,DTP active
    class DOM,API,DTC,SOL stub
```

---

## Runtime Navigation & Error Flow

```mermaid
sequenceDiagram
    participant OS as Windows
    participant App as App.xaml.cs
    participant MW as MainWindow
    participant NB as NavigationBar
    participant Cmd as UpadteCurrentViewModelCommand
    participant Nav as Navigator
    participant VM as Singleton ViewModel
    participant DT as App.xaml DataTemplate

    OS->>App: OnStartup(e)
    App->>MW: new MainWindow(); window.Show()
    App->>App: AppDomain.UnhandledException += ...
    App->>App: DispatcherUnhandledException += ...
    App->>App: base.OnStartup(e)
    Note over MW: Column 0 mounts SideTab.<br/>NavigationBar is not mounted at HEAD.

    User->>NB: Click DTC / Solutions / Login
    NB->>Cmd: Execute(ViewType parameter)
    alt ViewType.DTC
        Cmd->>VM: DTCViewModel.GetInstance()
    else ViewType.Solution
        Cmd->>VM: solutionsViewModel.GetInstance()
    else ViewType.Login
        Cmd->>VM: LoginViewModel.GetInstance()
    else New / HEXView / Plot / Map
        Note over Cmd: switch has no branch → silent no-op
    end
    VM-->>Cmd: cached or new Base instance
    Cmd->>Nav: _CurrentViewModel = vm
    Nav->>Nav: OnPropertyChanged("CurrentViewModel")
    Nav-->>DT: PropertyChanged binding update
    DT->>DT: DataTemplate resolves DTC / LogIN / Solutions view

    alt Handled UI exception
        OS->>App: DispatcherUnhandledException
        App->>App: HandleException(e.Exception)
        App->>App: MessageBox.Show("An error occurred: ...")
        App->>App: e.Handled = true
    else Unhandled domain exception
        OS->>App: CurrentDomain.UnhandledException
        App->>App: HandleException(exception) → MessageBox.Show
    end
```

---

## Engineering Highlights

- **Command-driven MVVM navigation** — `NavigationBar` buttons pass `x:Static ViewType.*` into `UpadteCurrentViwModelCommand`; no code-behind click handlers (`Client.WPF/Controls/NavigationBar.xaml`, `Commands/UpdateCurrentViewModelCommand.cs`).
- **Lazy singleton ViewModels** — `DTCViewModel.GetInstance()`, `LoginViewModel.GetInstance()`, and `solutionsViewModel.GetInstance()` allocate once and return the cached instance, preserving view state across switches (`Client.WPF/ViewModels/`).
- **Convention-based view resolution** — `App.xaml` declares `DataTemplate` mappings from ViewModel types to `UserControl` views, so swapping `CurrentViewModel` re-renders automatically (`Client.WPF/App.xaml`).
- **Dual-channel exception trapping** — both WPF dispatcher exceptions and `AppDomain` unhandled exceptions route to a single `HandleException` message box; dispatcher exceptions are marked handled (`Client.WPF/App.xaml.cs`).
- **Five-project layered solution** — `Client.sln` separates UI, domain models, API services, DTC, and solutions into five projects, with GUIDs and Debug/Release configurations already committed (`Client.sln`); MaterialDesign dark theme merged at application scope (`App.xaml`).

---

## Annotated Directory Structure

```text
Tunning-system-WPF/
├── Client.sln                     # 5 projects, VS 2022 (v17.6), Debug/Release
├── Client.WPF/                    # ACTIVE WPF shell · net48 (WinExe)
│   ├── App.xaml / App.xaml.cs     # Theme, DataTemplates, startup + exception hooks
│   ├── Views/                     # MainWindow, DTC, LogIN, Solutions
│   ├── Controls/                  # NavigationBar, SideTab, DTCTable, SolutionTable
│   ├── ViewModels/                # MainWindowViewModel, DTC/Login/solutions singletons
│   ├── Commands/                  # UpdateCurrentViewModelCommand
│   ├── Models/                    # ObservableObject (INotifyPropertyChanged)
│   ├── state/Navigator/           # INavigator, Navigator, ViewType enum
│   ├── Properties/                # AssemblyInfo, empty Settings/Resources
│   └── assets/                    # logo + 17 toolbar/icon PNGs (logo.ico)
├── Client.Domain/                 # STUB · net6.0 · Models (Account, Monitor, Solution, DTC/*), ITool
├── Client.API/                    # STUB · net6.0 · Services/API
├── Client.DTC/                    # STUB · net6.0 · Services/Tool
├── Client.Solutions/              # STUB · net6.0 · Services/Tool (declares Client.DTC namespace)
├── packages/                      # Committed NuGet restore output (MaterialDesign 4.9.0)
├── vag_bosch_edc17c74_...bin      # 4 MiB sample firmware dump (see pre-publish audit)
├── showcase/                      # demo.html, FlowSimulator.tsx, portfolio-meta.json
└── docs/                          # PROJECT_CONTEXT.md, context/, flows/, assets/flow-simulation.svg, PRE_PUBLISH_AUDIT.md
```

> Build artifacts (`.vs/`, `*/obj/`, `*/bin/`, `Client.WPF.csproj.user`) are currently tracked in Git. See [`docs/PRE_PUBLISH_AUDIT.md`](docs/PRE_PUBLISH_AUDIT.md) for remediation.

---

## Quick Start

**Requirements:** Windows 10/11, Visual Studio 2022 (workload: *.NET desktop development*), and .NET Framework 4.8 Developer Pack. No environment variables are required.

**Visual Studio:**
1. Clone the repository.
2. Open `Client.sln`.
3. Restore NuGet packages (right-click solution → **Restore NuGet Packages**); `packages.config` pins `MaterialDesignColors 2.1.4`, `MaterialDesignThemes 4.9.0`, and `Microsoft.Xaml.Behaviors.Wpf 1.1.39`.
4. Set `Client.WPF` as the startup project and press **F5**.

**Command line (Developer Command Prompt / MSBuild):**
```powershell
nuget restore Client.sln
msbuild Client.sln /p:Configuration=Debug
.\Client.WPF\bin\Debug\Client.WPF.exe
```

> The WPF project targets `net48` and cannot be built on Linux/macOS. The four `net6.0` libraries build independently (`dotnet build Client.Domain/Client.Domain.csproj`) but are not yet consumed by `Client.WPF`.

---

## Visual Demos

- **`docs/assets/flow-simulation.svg`** — self-contained animated SVG (embedded above) of the real architecture: standard navigation flow, singleton cache reuse, and failure/recovery. Pure SVG/CSS/SMIL — no scripts, downloads, or build step; includes a static fallback for `prefers-reduced-motion`.
- **`showcase/demo.html`** — zero-dependency single-file dark-mode simulator of the same architecture with interactive **Play/Pause** and step-through controls. Open directly in any browser.
- **`showcase/FlowSimulator.tsx`** — React + TypeScript + Tailwind port of the same simulator, ready to drop into [belal-hassan.com](https://belal-hassan.com).
- **`docs/flows/*.excalidraw`** — three Excalidraw v2 diagrams (system architecture, navigation lifecycle, exception/state flow). Open at [excalidraw.com](https://excalidraw.com) or with the VS Code Excalidraw extension; see [`docs/flows/README.md`](docs/flows/README.md).

---

## Current Status

| Layer | State | Notes |
| --- | --- | --- |
| `Client.WPF` shell, controls, ViewModels, navigation | **Implemented (prototype)** | `MainWindow` mounts only `SideTab`; `NavigationBar` and content host are not wired at HEAD |
| `Client.Domain`, `Client.API`, `Client.DTC`, `Client.Solutions` | **Scaffolded stubs** | Empty classes, `net6.0`, no `<ProjectReference>` links |
| ECU parsing, persistence, HTTP, auth | **Planned** | Not implemented |

Detailed context pack: [`docs/PROJECT_CONTEXT.md`](docs/PROJECT_CONTEXT.md) · Architecture: [`docs/context/01_architecture_and_modules.md`](docs/context/01_architecture_and_modules.md) · UI audit: [`docs/context/02_ui_controls_and_gaps.md`](docs/context/02_ui_controls_and_gaps.md)
