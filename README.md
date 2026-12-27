# Tunning-system-WPF — File Express

**An automotive ECU calibration desktop client prototype exploring a layered, MVVM WPF architecture for DTC lookup, tuning solutions, and hex / 2D / 3D map views.**

[![.NET Framework](https://img.shields.io/badge/.NET_Framework-4.8-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/UI-WPF-512BD4?logo=windows&logoColor=white)](https://learn.microsoft.com/dotnet/desktop/wpf/)
[![.NET 6.0](https://img.shields.io/badge/Libraries-net48%3Bnet6.0-512BD4?logo=dotnet&logoColor=white)](#solution-topology)
[![MaterialDesignThemes](https://img.shields.io/badge/MaterialDesignThemes-4.9.0-1976D2)](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit)
[![Visual Studio](https://img.shields.io/badge/Visual_Studio-2022-5C2D91?logo=visualstudio&logoColor=white)](https://visualstudio.microsoft.com/)
[![Status](https://img.shields.io/badge/status-paused_backend_%C2%B7_external_profiles_%2B_opt--in_patcher-orange)](#current-status)

> **Honest status:** the backend is **paused at the offline stub layer — no real backend is planned.** The `.NET Framework 4.8` WPF shell demos MVVM command navigation, MaterialDesign dark theming, `DataTemplate` view resolution, and global exception handling. The four class libraries (`Client.Domain`, `Client.DTC`, `Client.Solutions`, `Client.API`) are multi-targeted `net48;net6.0`, referenced by `Client.WPF`, and contain **deterministic offline stubs** (hash/prefix ECU parser, 3-row DTC stub table, 5-item solutions catalog, offline API client) with **no network calls, database, authentication, or bundled OEM map/offset/checksum logic**. `Client.DTC` additionally ships a **`net48`-safe, profile-driven ECU binary engine**: callers supply verified `EcuVendorProfile` definitions via `IEcuVendorProfileProvider` (the default registry is empty and no OEM addresses are bundled), the **XXE-hardened `ExternalVendorProfileLoader`** validates external XML profile files (size cap, optional SHA-256, duplicate/invalid rejection; no OEM data or proprietary formulas bundled), unprofiled files still fall back to the read-only stub table, and the **opt-in `BinaryDtcPatcher`** rewrites declared switch/mask table bytes then recalculates profile-declared standard checksums (`Sum8/16/32`, `Xor8/16/32`, parameterized `Crc16`/`Crc32`) with fail-closed guards, dry-run preview, atomic output, and backup on explicit in-place overwrite. The WPF ViewModels remain minimal singletons and are not wired to the stub services (a UI handoff prompt plan is prepared under `Plans/Logic/`). See [Current Status](#current-status) and [`docs/PRE_PUBLISH_AUDIT.md`](docs/PRE_PUBLISH_AUDIT.md).

![File Express — Live MVVM Architecture Simulation](docs/assets/flow-simulation.svg)

*Zero-download animated SVG preview (18s seamless loop) of the real navigation, singleton reuse, and failure/recovery wiring. For interactive Play/Pause and scenario stepping, open [`showcase/demo.html`](showcase/demo.html).*

---

## The Problem & Architectural Approach

Tuning workflows mix several distinct concerns: flash/binary inspection (hex, 2D, 3D maps), fault-code diagnostics (DTC), tuning-solution catalogues, and account/API access. Bundling those into one WPF code-behind project makes later iteration expensive.

This repository prototypes a **six-project layered solution** that keeps the WPF UI shell (`Client.WPF`) isolated from the domain/service layers (`Client.Domain`, `Client.API`, `Client.DTC`, `Client.Solutions`) plus xUnit tests (`Client.Tests`), and wires rendering through an **MVVM navigation kernel**:

- `Navigator` owns a `CurrentViewModel` and exposes an `ICommand`.
- `UpadteCurrentViewModelCommand` maps a `ViewType` enum to a lazily-created singleton ViewModel (or `null` fallback for views without a template).
- WPF `DataTemplate`s in `App.xaml` resolve the matching view (`DTCViewModel → DTC`, `LoginViewModel → LogIN`, `solutionsViewModel → Solutions`).
- Two global exception hooks (`DispatcherUnhandledException`, `AppDomain.UnhandledException`) funnel errors into `HandleException`.

**Framework bridge:** all four class libraries multi-target `net48;net6.0`, and `Client.WPF` (`net48`) references them with `<ProjectReference>` + `<SetTargetFramework>TargetFramework=net48</SetTargetFramework>`, so they compile into the WPF app.

---

## Solution Topology

```mermaid
flowchart TB
    subgraph APP["Client.WPF — .NET Framework 4.8 · ACTIVE"]
        APPC["App.xaml.cs\nOnStartup + exception hooks"]
        MW["Views/MainWindow.xaml\nColumn 0: SideTab / Column 1: NavigationBar + content host"]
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

    subgraph LIBS["Multi-targeted net48;net6.0 SDK libraries — OFFLINE STUBS (referenced by WPF)"]
        DOM["Client.Domain\nModels + ITool + contracts"]
        API["Client.API\nServices/API offline stub"]
        DTC["Client.DTC\nEcuBinaryParser + Services/Tool stub"]
        SOL["Client.Solutions\nServices/Tool catalog stub"]
    end

    APPC -->|"shows"| MW
    MW -->|"mounts"| NAV
    DTP -->|"resolves"| MW
    APP -->|"ProjectReference (net48)"| DOM
    APP -->|"ProjectReference (net48)"| API
    APP -->|"ProjectReference (net48)"| DTC
    APP -->|"ProjectReference (net48)"| SOL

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
    Note over MW: Column 0 mounts SideTab.<br/>Column 1 mounts NavigationBar + ContentControl host.

    User->>NB: Click DTC / Solutions / Login
    NB->>Cmd: Execute(ViewType parameter)
    alt ViewType.DTC
        Cmd->>VM: DTCViewModel.GetInstance()
    else ViewType.Solution
        Cmd->>VM: solutionsViewModel.GetInstance()
    else ViewType.Login
        Cmd->>VM: LoginViewModel.GetInstance()
    else Website / View3D / New / HEXView / Plot / Map
        Note over Cmd: no template → ViewModel null → fallback logo shown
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
- **Six-project layered solution** — `Client.sln` separates UI, domain models, API, DTC, Solutions, and xUnit tests; the four libraries multi-target `net48;net6.0` and are referenced by the WPF shell (`Client.sln`); MaterialDesign dark theme merged at application scope (`App.xaml`).
- **Offline stubs with tests** — `EcuBinaryParser` (SHA-256 + 64 KiB prefix scan), `IDtcService`/`ISolutionService`/`IApiClient` deterministic stubs, and synthetic-byte unit tests in `Client.Tests` (`dotnet test` on any OS).
- **Profile-driven ECU binary engine (external profiles only)** — `EcuVendorProfile` + `InMemoryVendorProfileProvider` + `VendorProfileMatcher` select a caller-supplied profile (signature mask + optional exact size); `DtcTableBinaryParser` + `DtcBinaryDecoder` read fixed-count or sentinel-terminated code/switch/mask tables using ISO 15031-6 / SAE J2012 decoding with `checked` bounds. `ExternalVendorProfileLoader` + XXE-safe `XmlVendorProfileReader` + shared `EcuVendorProfileValidator` load and validate external XML profiles (1 MiB cap, optional SHA-256, strict unknown element rejection, no bundled OEM addresses). Opt-in `BinaryDtcPatcher` + `ChecksumCalculator` rewrite switch/mask bytes, recalculate profile-declared parameterized standard checksums (`Sum`, `Xor`, `Crc16`, `Crc32`; self-exclusion and ordered chaining), support dry-run previews, write outputs atomically, refuse in-place overwrite by default (`.bak` backup when explicitly enabled), and never bundle proprietary OEM formulas. Zero new NuGet dependencies; CI verifies `net48;net6.0` compilation and tests on `windows-latest` (`.github/workflows/ci.yml`).

---

## Annotated Directory Structure

```text
Tunning-system-WPF/
├── Client.sln                     # 6 projects, VS 2022 (v17.6), Debug/Release
├── Client.WPF/                    # ACTIVE WPF shell · net48 (WinExe)
│   ├── App.xaml / App.xaml.cs     # Theme, DataTemplates, startup + exception hooks
│   ├── Views/                     # MainWindow (SideTab + NavigationBar + content host), DTC, LogIN, Solutions
│   ├── Controls/                  # NavigationBar, SideTab, DTCTable, SolutionTable
│   ├── ViewModels/                # MainWindowViewModel, DTC/Login/solutions singletons (minimal, not service-wired)
│   ├── Commands/                  # UpdateCurrentViewModelCommand
│   ├── Models/                    # ObservableObject (INotifyPropertyChanged)
│   ├── state/Navigator/           # INavigator, Navigator, ViewType enum (incl. Website, View3D)
│   ├── Properties/                # AssemblyInfo, empty Settings/Resources
│   └── assets/                    # logo + 17 toolbar/icon PNGs (logo.ico)
├── Client.Domain/                 # STUB · net48;net6.0 · Models, ITool + interfaces/contracts
├── Client.API/                    # STUB · net48;net6.0 · Services/API offline stub (no network)
├── Client.DTC/                    # STUB + profiled parser + external loader + opt-in patcher/checksums · net48;net6.0
├── Client.Solutions/              # STUB · net48;net6.0 · Services/Tool catalog stub (Client.Solutions.Services)
├── Client.Tests/                  # xUnit synthetic-byte tests (parser, DTC, profiles/XML loader, checksums, patcher, Solutions, API)
├── showcase/                      # demo.html, FlowSimulator.tsx, portfolio-meta.json
└── docs/                          # PROJECT_CONTEXT.md, context/, flows/, assets/flow-simulation.svg, PRE_PUBLISH_AUDIT.md
```

> Build artifacts (`.vs/`, `*/obj/`, `*/bin/`), `packages/`, and firmware `.bin` dumps are ignored via `.gitignore` and no longer tracked. See [`docs/PRE_PUBLISH_AUDIT.md`](docs/PRE_PUBLISH_AUDIT.md).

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
dotnet test Client.Tests/Client.Tests.csproj
msbuild Client.sln /p:Configuration=Debug
.\Client.WPF\bin\Debug\Client.WPF.exe
```

> The WPF shell targets `net48` and cannot be built on Linux/macOS. The four class libraries multi-target `net48;net6.0` and are referenced by `Client.WPF`; `Client.Tests` runs cross-platform via `dotnet test`.
>
> **CI:** `.github/workflows/ci.yml` runs on `windows-latest` for pushes to `main` and pull requests — `nuget restore Client.sln`, `msbuild Client.sln /p:Configuration=Release` (validates the `net48;net6.0` libraries and WPF shell), and `dotnet test Client.Tests/Client.Tests.csproj`.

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
| `Client.WPF` shell, controls, ViewModels, navigation | **Implemented (prototype)** | `MainWindow` mounts `SideTab` + `NavigationBar` + content host with `CurrentViewModel == null` logo fallback; ViewModels remain minimal singletons (not wired to services) |
| `Client.Domain`, `Client.API`, `Client.DTC`, `Client.Solutions` | **Offline stubs (frozen) + profiled parser + external XML loader + opt-in DTC patcher** | Multi-targeted `net48;net6.0`, referenced by `Client.WPF`; no network calls, DB, auth, or bundled OEM offsets/formulas; caller-supplied `EcuVendorProfile` contracts drive binary DTC/metadata parsing (default registry empty, stub fallback); external XML profiles are validated on load; opt-in patching recalculates profile-declared standard checksums only |
| `Client.Tests` | **Implemented** | Synthetic-byte xUnit tests for parser, DTC, vendor profile decoding/matching/table parsing, external XML loader/validator (XXE/hash/size), standard checksum vectors, DTC patching/guards/atomic file output, Solutions, and API stubs |
| Real HTTP backend, persistence, auth, proprietary OEM map/checksum logic | **Paused / not planned** | Intentionally out of scope — backend paused at offline stubs; parsing/patching require caller-supplied external profiles and standard parameterized checksum definitions only |

Detailed context pack: [`docs/PROJECT_CONTEXT.md`](docs/PROJECT_CONTEXT.md) · Architecture: [`docs/context/01_architecture_and_modules.md`](docs/context/01_architecture_and_modules.md) · UI audit: [`docs/context/02_ui_controls_and_gaps.md`](docs/context/02_ui_controls_and_gaps.md)
