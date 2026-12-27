# File Express — Tunning-system-WPF

A layered, offline-first Windows desktop prototype for automotive ECU calibration workflows: a MaterialDesign WPF shell with a working DTC Viewer backed by a profile-driven binary parsing, XML profile loading, patching, and checksum engine.

[![.NET Framework 4.8](https://img.shields.io/badge/UI-.NET_Framework_4.8-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Libraries net48;net6.0](https://img.shields.io/badge/Libraries-net48%3Bnet6.0-512BD4?logo=dotnet&logoColor=white)](#architecture--solution-map)
[![xUnit](https://img.shields.io/badge/Tests-xUnit-512BD4)](#quick-start)
[![CI](https://img.shields.io/badge/CI-GitHub_Actions-2f9e44)](.github/workflows/ci.yml)

> **Scope:** offline desktop prototype only. No remote backend, OEM map addresses, bundled vendor profiles, or proprietary checksum formulas are included. Binary parsing and patching run strictly on caller-supplied profiles and standard parameterized algorithms.

## What Actually Works Today

### Working (UI + Logic)

- **WPF shell** — `MainWindow` mounts `SideTab`, `NavigationBar`, and a `ContentControl` content host with a logo fallback when `CurrentViewModel == null`; `App.xaml` supplies the MaterialDesign dark theme and `DataTemplate` mappings; `App.xaml.cs` installs dual global exception hooks.
- **Full DTC Viewer** — `DTC.xaml` + virtualized `DTCTable.xaml` + `DTCViewModel` are wired to `IDtcService` (`Client.DTC.Services.Tool`) and `IEcuFileParser` (`EcuBinaryParser`). It supports file loading via `OpenFileDialog`, deterministic stub preview, profile metadata card, summary counters, row selection inspector, and per-row `Enabled` toggling.
- **Navigation kernel** — `Navigator.CurrentViewModel` (with a `ReferenceEquals` guard and a single cached command instance), `UpadteCurrentViewModelCommand`, and lazy singleton ViewModels (`DTCViewModel`, `LoginViewModel`, `solutionsViewModel`).

### Working (Library + xUnit Tested, Not Yet Wired to UI)

- **`Client.DTC` profile engine** — `ExternalVendorProfileLoader`, `XmlVendorProfileReader`, `EcuVendorProfileValidator`, `VendorProfileMatcher`, `EcuBinaryParser`, `DtcTableBinaryParser`, `DtcBinaryDecoder`, `BinaryDtcPatcher`, `ChecksumCalculator`, and `AtomicFileWriter`.
- **`Client.Solutions`** — deterministic 5-item catalog stub (`STAGE1`, `STAGE2`, `REVLIMIT`, `SPEEDLIMIT`, `IDLE`) with preview/apply `Monitor` results.
- **`Client.API`** — offline `IApiClient` stub (no network calls; returns deterministic account/job responses).
- **`Client.Tests`** — 7 xUnit files containing 61 `[Fact]` tests covering ECU/DTC parsing, vendor profile parsing/matching/XML loading, checksums, binary patching, Solutions, and API stubs.

### Placeholder / Out of Scope

- `LogIN.xaml` / `LoginViewModel` and `Solutions.xaml` / `SolutionTable.xaml` / `solutionsViewModel` are empty or minimal singletons.
- `SideTab.xaml` still shows static mock fields (`Hardware : 125545454554`, `MAP PACK PLS`, `ORIGINAUN`).
- `New`, `HEXView`, `Plot` (2D), `Map`, `Website`, and `View3D` navigation values reset `CurrentViewModel` to `null` (logo fallback); no 2D/3D map or hex views exist yet.
- Real HTTP backend, authentication, persistence, and bundled OEM profiles are not implemented.

## Architecture & Solution Map

```mermaid
flowchart TB
    subgraph WPF["Client.WPF — net48 (WinExe)"]
        APP["App.xaml.cs\nStartup + exception hooks"]
        MW["MainWindow.xaml\nSideTab + NavigationBar + ContentControl"]
        NAV["Navigator\nCurrentViewModel + command"]
        CMD["UpadteCurrentViewModelCommand"]
        DTCVM["DTCViewModel\nloads/stubs/toggles DTCs"]
        OTHERVM["LoginViewModel / solutionsViewModel\nminimal singletons"]
        DTCV["Views/DTC.xaml\n+ Controls/DTCTable.xaml"]
        APP --> MW
        MW --> NAV
        NAV --> CMD
        CMD --> DTCVM
        CMD --> OTHERVM
        DTCVM --> DTCV
    end

    subgraph LIBS["Libraries — net48;net6.0 SDK projects"]
        DOM["Client.Domain\nmodels + service contracts"]
        DTC["Client.DTC\nEcuBinaryParser + Tool\nprofile engine + patcher"]
        SOL["Client.Solutions\nTool catalog stub"]
        API["Client.API\nAPI offline stub"]
    end

    TESTS["Client.Tests — net6.0\n7 files · 61 xUnit facts"]
    CI[".github/workflows/ci.yml\nwindows-latest · Release build + tests"]

    WPF -->|"ProjectReference (net48)"| DOM
    WPF -->|"ProjectReference (net48)"| DTC
    WPF -->|"ProjectReference (net48)"| SOL
    WPF -->|"ProjectReference (net48)"| API
    DTC --> DOM
    SOL --> DOM
    API --> DOM
    TESTS -->|"net6.0 ProjectReference"| DOM
    TESTS --> DTC
    TESTS --> SOL
    TESTS --> API
    CI -->|"msbuild Client.sln"| WPF
    CI -->|"dotnet test"| TESTS
```

| Project | Target(s) | Key entry symbols | Status |
| --- | --- | --- | --- |
| `Client.WPF` | `net48` (`WinExe`) | `App.OnStartup`, `MainWindow`, `Navigator`, `DTCViewModel` | Working shell + DTC Viewer; other views placeholder |
| `Client.Domain` | `net48;net6.0` | Models (`EcuFileInfo`, `DTCTable`, `EcuVendorProfile`, `DtcPatchOptions`), `IEcuFileParser`, `IDtcService`, `IEcuVendorProfileLoader`, `IDtcBinaryPatcher`, `IChecksumCalculator` | Implemented contracts/models |
| `Client.DTC` | `net48;net6.0` | `EcuBinaryParser`, `Tool`, `ExternalVendorProfileLoader`, `DtcTableBinaryParser`, `BinaryDtcPatcher`, `ChecksumCalculator` | Implemented + tested (UI uses `Tool` + `EcuBinaryParser`) |
| `Client.Solutions` | `net48;net6.0` | `Client.Solutions.Services.Tool` | Catalog stub, tested |
| `Client.API` | `net48;net6.0` | `Client.API.Services.API` | Offline stub, tested |
| `Client.Tests` | `net6.0` | 7 xUnit test classes / 61 `[Fact]` methods | Passing suite (run locally or via CI) |

> Existing identifiers preserve original spelling: `UpadteCurrentViewModelCommand` (class), `UpadteCurrentViwModelCommand` (`INavigator`), and `solutionsViewModel` (class).

## Key Engineering Capabilities

- **WPF shell & navigation** — MaterialDesign dark theme (`MaterialDesignThemes 4.9.0`), `ViewModelBase : ObservableObject`, `Navigator.CurrentViewModel` change-guarded setter, `DataTemplate` view resolution, and dual exception trapping (`DispatcherUnhandledException` + `AppDomain.UnhandledException` → `HandleException`).
- **Profile-driven ECU parsing** — `EcuBinaryParser` streams a 64 KiB prefix + SHA-256, scans printable metadata (or reads profile-declared offsets), and matches caller-supplied profiles via `VendorProfileMatcher`. `DtcTableBinaryParser` + `DtcBinaryDecoder` support `UInt16Iso15031`, `UInt16RawHex`, and `Ascii5Char` codes with fixed-count or sentinel-terminated tables, optional switch/mask tables, and `checked` bounds. No profile match falls back to the 3-row stub table (`P0001`, `C0035`, `U0100`).
- **Hardened external XML profiles** — `ExternalVendorProfileLoader` enforces a 1 MiB default file cap, optional SHA-256 verification, cross-file duplicate-ID rejection, and structured `ProfileLoadResult` errors. `XmlVendorProfileReader` sets `DtdProcessing.Prohibit`, `XmlResolver = null`, an 8 MiB document cap, and a 1024-character entity cap, and rejects strict unknown elements/attributes. `EcuVendorProfileValidator` shares validation across loader and patcher.
- **Fail-closed binary patching** — `BinaryDtcPatcher` caps inputs at 64 MiB by default, supports `DryRun`, `VerifyExistingChecksums`, `VerifyOriginalState`, `RequireKnownSwitchMaskValues`, and `ChecksumPolicy.RequireRegions`/`AllowUnchecksummed`. In-place overwrite is refused unless `AllowInPlaceOverwrite = true`; overwrite creates a non-clobbering `.bak` backup, and writes use a sibling temp file + atomic replace (`AtomicFileWriter`).
- **Checksum engine** — `ChecksumCalculator` implements `Sum8/16/32`, `Xor8/16/32`, parameterized `Crc16`/`Crc32`, `Byte`/`Word` accumulation, `OnesComplement`/`TwosComplement` transforms, `ExcludeChecksumField`, and ordered chaining.

## Quick Start

### Cross-platform tests (`net6.0` libraries + tests)

Requires the .NET 6 SDK:

```bash
dotnet test Client.Tests/Client.Tests.csproj
```

### Windows desktop build (`net48` WPF shell)

Requires Windows 10/11, Visual Studio 2022 with the *.NET desktop development* workload, and the .NET Framework 4.8 Developer Pack.

```powershell
nuget restore Client.sln
msbuild Client.sln /p:Configuration=Debug
.\Client.WPF\bin\Debug\Client.WPF.exe
```

Or open `Client.sln` in Visual Studio, restore NuGet packages, set `Client.WPF` as startup, and press F5. WPF pins `MaterialDesignColors 2.1.4`, `MaterialDesignThemes 4.9.0`, and `Microsoft.Xaml.Behaviors.Wpf 1.1.39` in `Client.WPF/packages.config`.

**CI:** `.github/workflows/ci.yml` runs on `windows-latest` for pushes to `main` and pull requests — restore, `msbuild Client.sln /p:Configuration=Release /m`, then `dotnet test Client.Tests/Client.Tests.csproj`.

## Using the `Client.DTC` Engine

```csharp
using Client.DTC.Services;
using Client.Domain.Models;
using Client.Domain.Models.DTC;
using Client.Domain.Models.ECU;

var loader = new ExternalVendorProfileLoader();
ProfileLoadResult loaded = await loader.LoadFromFileAsync("profiles/my-ecu.xml");
if (loaded.HasErrors)
{
    foreach (var error in loaded.Errors)
    {
        Console.Error.WriteLine(error);
    }
    return;
}

var provider = InMemoryVendorProfileProvider.FromLoadResult(loaded);
var parser = new EcuBinaryParser(provider);
var dtcTool = new Tool(provider);

EcuFileInfo info = await parser.ParseAsync("firmware.bin");
DTCTable table = await dtcTool.ParseAsync(info);

EcuVendorProfile? profile = provider.FindById(info.MatchedProfileId);
if (profile == null)
{
    return; // no matching caller-supplied profile; table falls back to the stub
}

var patcher = new BinaryDtcPatcher();
DtcPatchResult result = await patcher.PatchFileAsync(
    "firmware.bin",
    "firmware.patched.bin",
    profile,
    new[] { new DtcEditRequest { Code = "P0300", Enabled = false } },
    new DtcPatchOptions { DryRun = true });
```

`DryRun = true` validates edits and checksums without writing `firmware.patched.bin`; remove it (or set `false`) to write output atomically.

## Repository Layout

```text
Tunning-system-WPF/
├── Client.sln                     # 6 projects (VS 2022, Debug/Release)
├── Client.WPF/                    # net48 WPF shell (WinExe)
│   ├── App.xaml / App.xaml.cs     # Theme, DataTemplates, startup + exception hooks
│   ├── Views/                     # MainWindow, DTC (full), LogIN/Solutions (placeholders)
│   ├── Controls/                  # NavigationBar, SideTab, DTCTable (DataGrid), SolutionTable
│   ├── ViewModels/                # DTCViewModel (wired), Login/solutions singletons
│   ├── Commands/                  # UpdateCurrentViewModelCommand
│   ├── state/Navigator/           # INavigator, Navigator, ViewType
│   ├── Models/                    # ObservableObject
│   └── assets/                    # logo + toolbar/icon PNGs
├── Client.Domain/                 # net48;net6.0 models + service contracts
├── Client.DTC/                    # net48;net6.0 parser + profile engine + patcher/checksums
├── Client.Solutions/              # net48;net6.0 solutions catalog stub
├── Client.API/                    # net48;net6.0 offline API stub
├── Client.Tests/                  # net6.0 xUnit tests (7 files, 61 facts)
├── .github/workflows/ci.yml       # windows-latest Release build + tests
├── docs/                          # context pack, flows, pre-publish audit
├── Plans/                         # implementation + documentary plans
└── showcase/                      # portfolio-meta.json + pre-rewrite simulator assets
```

Build artifacts, `packages/`, and firmware `.bin` files are ignored via `.gitignore`.

## Further Documentation

- [Project Context Pack](docs/PROJECT_CONTEXT.md) — master index for engineers and AI agents.
- [Architecture & Modules](docs/context/01_architecture_and_modules.md) — project map, symbols, runtime flows.
- [UI Controls, DTC Viewer & Gaps](docs/context/02_ui_controls_and_gaps.md) — control/asset map and remaining placeholders.
- [Flow Diagrams](docs/flows/README.md) — Excalidraw v2 architecture, navigation, and DTC pipeline diagrams.
- [Pre-Publish Audit](docs/PRE_PUBLISH_AUDIT.md) — historical hygiene findings and remediation status.
- [Portfolio Metadata](showcase/portfolio-meta.json) — portfolio description and tags. (`showcase/demo.html` and `showcase/FlowSimulator.tsx` are pre-rewrite simulator assets from `bbf46e3`.)

**License:** no `LICENSE` file is currently present in this repository.
