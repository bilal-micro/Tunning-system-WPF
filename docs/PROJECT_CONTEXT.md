# Project Context — Tunning-system-WPF ("File Express")

> Master index for engineers and AI agents. Every path, symbol, and count below was verified against `main` @ `e3fd4e0`. Deep dives live under [`docs/context/`](context/) and diagrams under [`docs/flows/`](flows/).

## 1. Executive Overview

- **What it is:** an offline-first Windows desktop prototype (branded **"File Express"**) for automotive ECU calibration workflows: DTC (diagnostic trouble code) inspection, tuning solution descriptors, and planned hex / 2D / 3D map views.
- **Target users:** automotive tuners / calibration technicians working with ECU flash binaries.
- **Working today:** a MaterialDesign dark WPF shell with command-driven MVVM navigation, plus a complete **DTC Viewer** wired to a profile-driven binary parsing engine (`Client.DTC`). Callers supply external XML vendor profiles; no OEM addresses, firmware, or proprietary formulas are bundled.
- **Maturity:** offline prototype — backend/auth/persistence and map/hex views remain out of scope. See [`PRE_PUBLISH_AUDIT.md`](PRE_PUBLISH_AUDIT.md) for historical hygiene notes.

## 2. Tech Stack & Runtime Topology

| Component | Technology | Target | Notes |
| --- | --- | --- | --- |
| `Client.WPF` | C# + WPF (XAML), OutputType `WinExe` | `.NET Framework 4.8` | Desktop shell + DTC Viewer |
| `Client.Domain` | SDK-style class library | `net48;net6.0` | Models + service contracts |
| `Client.DTC` | SDK-style class library | `net48;net6.0` | Parser, profile engine, patcher/checksums |
| `Client.Solutions` | SDK-style class library | `net48;net6.0` | 5-item solution catalog stub |
| `Client.API` | SDK-style class library | `net48;net6.0` | Offline API stub |
| `Client.Tests` | xUnit (`17.6.0` test SDK, `xunit 2.4.2`) | `net6.0` | 7 files, 61 `[Fact]` methods |
| UI packages | `MaterialDesignThemes 4.9.0`, `MaterialDesignColors 2.1.4`, `Microsoft.Xaml.Behaviors.Wpf 1.1.39` | `net48` via `packages.config` | Restored into `packages/` |
| Solution | Visual Studio 2022 (`17.6.33815.320`), 6 projects | Debug/Release · Any CPU | `Client.sln` |
| CI | GitHub Actions | `windows-latest` | `.github/workflows/ci.yml` |
| External services | **None** | — | No DB, network calls, or env vars |

**Runtime topology:** single-process desktop app. `Client.WPF.App.OnStartup` creates and shows `Views/MainWindow`; no ports, background workers, or IPC server.

## 3. Repository & Module Map

```text
Client.sln                   # 6 projects, SolutionGuid {74DE4F9B-246A-455F-B630-A43563E4296A}
Client.WPF/                  # net48 WinExe shell
  App.xaml(.cs)              # MaterialDesign dark theme, DataTemplates, startup, exception hooks
  Views/                     # MainWindow, DTC (full), LogIN (empty), Solutions (empty)
  Controls/                  # NavigationBar, SideTab, DTCTable (DataGrid), SolutionTable (empty)
  ViewModels/                # ViewModelBase : ObservableObject; DTC/Login/solutions + MainWindowViewModel
  Commands/                  # UpdateCurrentViewModelCommand (class UpadteCurrentViewModelCommand)
  Models/                    # ObservableObject
  state/Navigator/           # INavigator, Navigator, ViewType
  assets/                    # logo.* + 17 icon PNGs
Client.Domain/               # Models/{Account,Monitor,Solution,EcuFileInfo,DTC/*,ECU/*}, Services/{ITool,IEcu*,IChecksum*,IDtc*}
Client.DTC/                  # Services: Tool, EcuBinaryParser, profile engine, patcher, checksums, XML reader
Client.Solutions/            # Services/Tool.cs (catalog stub, namespace Client.Solutions.Services)
Client.API/                  # Services/API.cs (offline IApiClient stub)
Client.Tests/                # 7 test files + VendorProfileTestData helper
.github/workflows/ci.yml     # Restore, Release build, tests
docs/                        # PROJECT_CONTEXT, context/, flows/, PRE_PUBLISH_AUDIT, assets/*.svg (hero, architecture, pipeline, app-shell, flow-simulation) + assets/badges/*.svg
Plans/                       # Logic, UI, Documentary plans
showcase/                    # portfolio-meta.json + pre-rewrite demo.html/FlowSimulator.tsx
```

Full symbol catalog and project GUIDs: [`context/01_architecture_and_modules.md`](context/01_architecture_and_modules.md).

## 4. Data Models & State Persistence

- **No database, migrations, or durable app state.** UI state lives in memory:
  - `Navigator.CurrentViewModel` (setter guards with `ReferenceEquals` and raises `PropertyChanged`).
  - Static singleton fields in `DTCViewModel`, `LoginViewModel`, `solutionsViewModel`.
- **Domain models:**
  - `EcuFileInfo` — path, name, size, SHA-256, format, hardware/software IDs, vendor/family/matched profile ID, `ParsedAtUtc`.
  - `DTCTable` / `DTCItem` / `DTCName` — table aggregate with `FindByCode` and deep `Clone`; item holds code name, offset, raw bytes, `Enabled`, `Masked`.
  - `EcuVendorProfile` — schema version, profile ID, vendor/family/format, optional expected size, signature rules (pattern/mask/exact offset/scan window), hardware/software offset ranges, `DtcTableLayout` (fixed or sentinel entry counts, encodings, endianness, switch/mask tables), checksum regions.
  - `DtcEditRequest` / `DtcPatchOptions` / `DtcPatchResult` / `BinaryPatchRecord` — patching input, fail-closed options, auditable result/patches.
  - `EcuChecksumRegion` / `ChecksumEvaluationResult` — algorithm (`Sum8/16/32`, `Xor8/16/32`, `Crc16`, `Crc32`), width, endianness, word mode, initial/polynomial/final XOR, reflection, final transform, self-exclusion, order.
  - `ProfileLoadResult` / `ProfileValidationResult` / `ProfileValidationError` — structured loader/validator output.
  - `Account`, `Solution`, `Monitor` — offline API/solutions descriptors.
- **File artifacts:** external XML profile files (caller-supplied, loaded into memory), patch output binaries, and optional `.bak` backups on in-place overwrite.

## 5. API / UI Contracts

No HTTP, WebSocket, RPC, or CLI surfaces exist. Contracts are in-process .NET interfaces and MVVM bindings:

| Surface | Location | Contract |
| --- | --- | --- |
| `ViewType` | `state/Navigator/Navigator.cs` | `New, HEXView, Plot, Solution, Map, DTC, Login, Website, View3D` |
| `INavigator` | `state/Navigator/INavigator.cs` | `CurrentViewModel`, `UpadteCurrentViwModelCommand` |
| `UpadteCurrentViewModelCommand.Execute` | `Commands/UpdateCurrentViewModelCommand.cs` | `Solution`/`DTC`/`Login` assign singletons; `New`/`HEXView`/`Plot`/`Map`/`Website`/`View3D` assign `null` |
| DataTemplates | `Client.WPF/App.xaml` | `DTCViewModel→DTC`, `LoginViewModel→LogIN`, `solutionsViewModel→Solutions` |
| `DTCViewModel` | `ViewModels/DTCViewModel.cs` | `LoadFileCommand`, `PreviewStubCommand`, `ToggleEnabledCommand`, `ClearErrorCommand`; exposes profile metadata and selection properties |
| `IEcuFileParser` / `IDtcService` | `Client.Domain/Services/IEcuContracts.cs` | Async parse/toggle plus stub-table fallback |
| `IEcuVendorProfileProvider` | `Client.Domain/Services/IVendorEcuContracts.cs` | `GetProfiles()`, `FindById(profileId)` |
| `IEcuVendorProfileLoader` | `Client.Domain/Services/IEcuPatchContracts.cs` | `LoadFromFileAsync`, `LoadFromStreamAsync`, `LoadFromDirectoryAsync` with optional SHA-256 |
| `IDtcBinaryPatcher` | `Client.Domain/Services/IEcuPatchContracts.cs` | `PatchAsync(stream…)`, `PatchFileAsync(path…)` with `DtcPatchOptions` |
| `IChecksumCalculator` | `Client.Domain/Services/IEcuPatchContracts.cs` | `Compute`, `Verify`, `VerifyAll` |
| XML profile schema | `Client.DTC/Services/XmlVendorProfileReader.cs` | Root `<EcuProfiles>` (one+ `<EcuVendorProfile>`) or single `<EcuVendorProfile>`; strict elements/attributes |
| Global error surface | `App.xaml.cs::HandleException` | Modal `MessageBox` with `exception.Message` |

UI control/asset mapping: [`context/02_ui_controls_and_gaps.md`](context/02_ui_controls_and_gaps.md).

## 6. Core Execution Flows

**A. Startup & navigation** — `App.OnStartup` → `new Views.MainWindow()` → `Show()` → hook `CurrentDomain.UnhandledException` and `DispatcherUnhandledException` → `base.OnStartup(e)`. `MainWindow` binds `DataContext="{StaticResource main}"` (`MainWindowViewModel`), mounts `SideTab`, `NavigationBar` (`DataContext="{Binding Navigator}"`), and `<ContentControl Content="{Binding Navigator.CurrentViewModel}"/>` with a logo `DataTrigger` fallback. Button click → `UpadteCurrentViewModelCommand.Execute(ViewType)` → singleton `GetInstance()` → `Navigator.CurrentViewModel` setter → `OnPropertyChanged` → `DataTemplate` renders `DTC` / `Solutions` / `LogIN`. Unimplemented view types assign `null`.

**B. DTC file load (UI)** — `DTCViewModel.LoadFileCommand` → `PickFile()` (`OpenFileDialog`, `*.bin`) → `LoadFileAsync` with `CancellationTokenSource` → `EcuBinaryParser.ParseAsync(path, token)` → `Tool.ParseAsync(info, token)` → `ApplyTable` populates `FileInfo`, `Table`, `Items`, counters, and selects first/preferred row. `PreviewStubCommand` calls `Tool.BuildStubTable`. `ToggleEnabledCommand` calls `Tool.SetEnabled` and re-selects the same code. Operations are guarded by `IsLoading`, with error banner state on failure.

**C. Profile parsing** — `EcuBinaryParser` streams the binary once (SHA-256 + 64 KiB ASCII prefix), extracts metadata heuristically, and when a provider has profiles and the stream is seekable calls `VendorProfileMatcher.MatchAsync`. A match fills vendor/family/profile ID/format and reads hardware/software IDs from declared offsets. `Tool.ParseAsync(stream, info, profileId)` matches a profile, returns stub table when none matches or profile has no `DtcTable`, else delegates to `DtcTableBinaryParser` → `DtcBinaryDecoder` (`UInt16Iso15031`, `UInt16RawHex`, `Ascii5Char`), reading optional switch/mask tables.

**D. External XML profile load** — `ExternalVendorProfileLoader.LoadFromFileAsync` → reads file up to 1 MiB → computes SHA-256 and checks optional expected hash → `XmlVendorProfileReader.Read` (XXE-hardened `XmlReaderSettings`, 8 MiB doc cap, 1024 entity cap, strict unknown element/attribute rejection) → `EcuVendorProfileValidator.Validate` per profile → deduplicates `ProfileId` → returns `ProfileLoadResult` (`Profiles`, `Errors`, `LoadedSources`, `RejectedSources`). `InMemoryVendorProfileProvider.FromLoadResult` builds a registry for the parser.

**E. Binary DTC patching** — `BinaryDtcPatcher.PatchFileAsync` rejects same-path overwrite unless `AllowInPlaceOverwrite`, reads up to 64 MiB, then `ExecuteAsync`: validates profile (`EcuVendorProfileValidator`), verifies `ExpectedInputSha256`, validates existing checksums (`VerifyExistingChecksums`), resolves edits via `DtcEditResolver` (original-state and known switch/mask value checks), recalculates declared checksum regions in `Order` via `ChecksumCalculator`, and returns `DtcPatchResult`. Unless `DryRun`, `AtomicFileWriter` writes to a sibling temp file and atomically moves/replaces; in-place overwrite copies a `.bak` backup first.

**F. Error handling** — UI thread exception → `Current_DispatcherUnhandledException` → `HandleException(e.Exception)` → `MessageBox.Show(...)` → `e.Handled = true`. Non-UI exception → `CurrentDomain_UnhandledException` → `HandleException(exception)` if `ExceptionObject` is an `Exception`.

## 7. Configuration, Testing & Extension

- **Configuration:** none required. `App.config` sets `supportedRuntime v4.0 sku=.NETFramework,Version=v4.8`; `Settings.settings`/`Resources.resx` are empty. Zero environment-variable reads.
- **Testing:** `Client.Tests` (`net6.0`, xUnit) references all four libraries; 61 `[Fact]` methods across 7 files (`BinaryDtcPatcherTests` 7, `ChecksumCalculatorTests` 8, `DtcTableParsingTests` 12, `EcuAndDtcTests` 6, `SolutionsAndApiTests` 8, `VendorProfileLoaderTests` 10, `VendorProfileParsingTests` 10). Run cross-platform via `dotnet test Client.Tests/Client.Tests.csproj`.
- **Build:** Windows + VS 2022 / .NET Framework 4.8 Developer Pack for `Client.WPF`; `.NET 6 SDK` for libraries/tests. CI (`windows-latest`) restores via NuGet, builds Release with `msbuild`, and runs tests.
- **Safe extension points:**
  1. Replace `LoginViewModel` / `solutionsViewModel` placeholders and empty `LogIN.xaml` / `Solutions.xaml` with wired views; `DTCTable` pattern shows the intended binding style.
  2. Implement `New` / `HEXView` / `Plot` / `Map` / `View3D` views and `DataTemplate`s; command cases currently assign `null`.
  3. Feed caller-supplied XML profiles through `ExternalVendorProfileLoader` + `InMemoryVendorProfileProvider` into `DTCViewModel` (constructor already accepts `IDtcService`/`IEcuFileParser`).
  4. Replace offline `Client.API.Services.API` and `Client.Solutions.Services.Tool` with real implementations behind existing interfaces.
  5. Expose patching/in-place options through a future UI surface while preserving fail-closed default (`DtcPatchOptions`).
- **Diagrams:** [`flows/01_system_architecture.excalidraw`](flows/01_system_architecture.excalidraw), [`flows/02_navigation_and_exception_lifecycle.excalidraw`](flows/02_navigation_and_exception_lifecycle.excalidraw), [`flows/03_dtc_parse_and_patch_pipeline.excalidraw`](flows/03_dtc_parse_and_patch_pipeline.excalidraw).
