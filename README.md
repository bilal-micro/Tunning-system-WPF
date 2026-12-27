# File Express — Tunning-system-WPF

<p align="center">
  <img src="docs/assets/hero-banner.svg" alt="File Express — Tunning-system-WPF: offline-first automotive ECU calibration shell and profile-driven DTC binary engine" width="1200" />
</p>

<p align="center">
  <a href="https://dotnet.microsoft.com/"><img src="docs/assets/badges/dotnet-wpf.svg" alt=".NET Framework 4.8 WPF UI" /></a>
  <img src="docs/assets/badges/targets.svg" alt="Libraries target net48 and net6.0" />
  <img src="docs/assets/badges/tests.svg" alt="61 xUnit facts" />
  <img src="docs/assets/badges/material-design.svg" alt="MaterialDesignThemes 4.9.0" />
  <img src="docs/assets/badges/offline-first.svg" alt="Offline-first runtime" />
  <a href=".github/workflows/ci.yml"><img src="docs/assets/badges/ci.svg" alt="CI workflow on windows-latest" /></a>
</p>

<p align="center">
  <a href="#overview">Overview</a> ·
  <a href="#ui-preview-and-navigation-readiness">UI Preview</a> ·
  <a href="#architecture--project-structure">Architecture</a> ·
  <a href="#tuning-solutions-clientsolutions">Solutions</a> ·
  <a href="#dtc-parse-and-fail-closed-patch-pipeline">DTC Engine</a> ·
  <a href="#technical-capability-matrices">Engine Specs</a> ·
  <a href="#quick-start">Quick Start</a> ·
  <a href="#code-and-xml-examples">Examples</a> ·
  <a href="#test-suite-breakdown">Tests</a>
</p>

> [!IMPORTANT]
> **Scope and safety:** this is an offline Windows desktop prototype. No remote backend, OEM map addresses, bundled vendor profiles, firmware binaries, or proprietary checksum formulas are included. Binary parsing and patching run strictly on caller-supplied XML profiles and standard parameterized algorithms.

## Overview

A layered, offline-first Windows desktop prototype for automotive ECU calibration workflows: a MaterialDesign WPF shell with a working **DTC Viewer** backed by a profile-driven binary parsing, XML profile loading, patching, and checksum engine.

### Problem → Project Solution

| Challenge in ECU calibration tooling | How this repository addresses it |
| --- | --- |
| Binary inspection, DTC diagnostics, tuning solutions, and account/API access commonly sit in one WPF code-behind project, coupling the UI to parser and backend details. | Split into **6 projects**: `Client.WPF` shell (MVVM) plus `Client.Domain`, `Client.DTC`, `Client.Solutions`, `Client.API`, and `Client.Tests`; the shell consumes contracts only. |
| Shipping OEM offsets, firmware, or proprietary checksum formulas creates licensing and safety risk. | **Zero OEM data bundled**: parsing is driven by caller-supplied XML vendor profiles and checksums use parameterized standard `Sum`/`Xor`/`CRC` algorithms. |
| Writing a byte offset in the wrong place can corrupt an ECU binary. | **Fail-closed patching**: `BinaryDtcPatcher` verifies SHA-256, original state, and existing checksums, supports `DryRun`, and writes atomically with a `.bak` backup. |

| Surface | What is implemented today |
| --- | --- |
| **WPF shell** | `MainWindow` mounts `SideTab`, `NavigationBar`, and a `ContentControl` host with a `logo.png` fallback when `CurrentViewModel == null`. `App.xaml.cs` installs dual global exception hooks. |
| **DTC Viewer** | `DTC.xaml` + virtualized `DTCTable.xaml` + `DTCViewModel` are wired to `IDtcService` (`Tool`) and `IEcuFileParser` (`EcuBinaryParser`): file loading, deterministic stub preview, profile metadata card, counters, row selection inspector, and per-row `Enabled` toggling. |
| **Profile & patch engine** | `Client.DTC` implements XXE-hardened XML profile loading, signature matching, binary DTC table decoding, fail-closed binary patching, checksum recalculation, and atomic file writes. Covered by 61 xUnit facts. |
| **Placeholders** | `LogIN` / `Solutions` views and their singleton ViewModels are minimal. `SideTab` fields are static sample strings. Six `ViewType` values reset the content host to `null`. |

## UI Preview and Navigation Readiness

<p align="center">
  <img src="docs/assets/app-shell-mockup.svg" alt="Vector UI blueprint of the Client.WPF shell: SideTab placeholders, seven-button NavigationBar with DTC highlighted, and DTC Viewer with three stub rows" width="1200" />
</p>

> **Note:** `app-shell-mockup.svg` is a vector representation of the XAML layout (`MainWindow.xaml`, `NavigationBar.xaml`, `SideTab.xaml`, `DTC.xaml`), not a live Windows screenshot.

`ViewType` has **9 enum values**. Three map to singleton ViewModels (only `DTC` has a working UI); the other six reset the content host to `null`, which shows the centered logo fallback in `MainWindow.xaml`.

| `ViewType` | Icon | Toolbar button | Target ViewModel | View / behavior | Status |
| --- | --- | --- | --- | --- | --- |
| `DTC` | <img src="Client.WPF/assets/dtc.png" alt="DTC icon" width="20" height="20" /> | **DTC** | `DTCViewModel.GetInstance()` | `Views/DTC.xaml` + `DTCTable` | **Working** — full DTC Viewer |
| `Solution` | <img src="Client.WPF/assets/setting.png" alt="Solutions icon" width="20" height="20" /> | **Solutions** | `solutionsViewModel.GetInstance()` | `Views/Solutions.xaml` (empty `Grid`) | **Placeholder** — ViewModel singleton has no members |
| `Login` | — | *(none)* | `LoginViewModel.GetInstance()` | `Views/LogIN.xaml` (empty `Grid`) | **Placeholder** — not reachable from toolbar |
| `New` | <img src="Client.WPF/assets/new.png" alt="New icon" width="20" height="20" /> | **New** | `null` | Logo fallback | **Placeholder** |
| `HEXView` | <img src="Client.WPF/assets/hex-view.png" alt="Hex View icon" width="20" height="20" /> | **Hex View** | `null` | Logo fallback | **Placeholder** |
| `Plot` | <img src="Client.WPF/assets/map-view.png" alt="2D View icon" width="20" height="20" /> | **2D View** | `null` | Logo fallback | **Placeholder** |
| `Map` | — | *(none)* | `null` | Logo fallback | **Not wired to toolbar** |
| `Website` | <img src="Client.WPF/assets/website.png" alt="Website icon" width="20" height="20" /> | **Website** | `null` | Logo fallback | **Placeholder** |
| `View3D` | <img src="Client.WPF/assets/3d-view.png" alt="3D View icon" width="20" height="20" /> | **3D View** | `null` | Logo fallback | **Placeholder** |

`NavigationBar` renders **7 buttons** in a horizontal `ScrollViewer`: `New`, `Hex View`, `DTC`, `Solutions`, `2D View`, `Website`, `3D View`. `SideTab` still displays static sample values (`Hardware : 125545454554`, `Software : 125545454554`, `MAP PACK PLS`, `ORIGINAUN`) with no bindings.

## Architecture & Project Structure

<p align="center">
  <img src="docs/assets/architecture-overview.svg" alt="Layered architecture of the six-project solution: Client.WPF, four multi-target libraries, Client.Tests with 61 xUnit facts, and GitHub Actions CI" width="1200" />
</p>

| Project | Target(s) | Key entry symbols | Status |
| --- | --- | --- | --- |
| `Client.WPF` | `net48` (`WinExe`) | `App.OnStartup`, `MainWindow`, `Navigator`, `DTCViewModel`, `SideTab` | Working shell + DTC Viewer; other views placeholder |
| `Client.Domain` | `net48;net6.0` | `EcuFileInfo`, `DTCTable`, `EcuVendorProfile`, `EcuChecksumRegion`, `DtcPatchOptions`, `IEcuFileParser`, `IDtcService`, `IEcuVendorProfileLoader`, `IDtcBinaryPatcher`, `IChecksumCalculator` | Implemented contracts/models |
| `Client.DTC` | `net48;net6.0` | `EcuBinaryParser`, `Tool`, `ExternalVendorProfileLoader`, `XmlVendorProfileReader`, `EcuVendorProfileValidator`, `VendorProfileMatcher`, `DtcTableBinaryParser`, `DtcBinaryDecoder`, `BinaryDtcPatcher`, `ChecksumCalculator`, `AtomicFileWriter` | Implemented + tested (UI uses `Tool` + `EcuBinaryParser`) |
| `Client.Solutions` | `net48;net6.0` | `Client.Solutions.Services.Tool` | Deterministic 5-item catalog (`STAGE1`, `STAGE2`, `REVLIMIT`, `SPEEDLIMIT`, `IDLE`), tested |
| `Client.API` | `net48;net6.0` | `Client.API.Services.API` | Offline `IApiClient` stub, tested |
| `Client.Tests` | `net6.0` | 7 xUnit test classes / 61 `[Fact]` methods | Suite runs locally or in CI |

- `Client.WPF` references all four `net48;net6.0` libraries with `<ProjectReference>` and `<SetTargetFramework>TargetFramework=net48</SetTargetFramework>`.
- `Client.DTC`, `Client.Solutions`, and `Client.API` reference `Client.Domain`; `Client.Tests` references all four libraries.
- `Client.WPF` uses `packages.config` with `MaterialDesignColors 2.1.4`, `MaterialDesignThemes 4.9.0`, and `Microsoft.Xaml.Behaviors.Wpf 1.1.39`.
- `Client.Domain` / `Client.DTC` / `Client.Solutions` / `Client.API` are SDK-style projects with `LangVersion=latest` and `Nullable=enable`.
- `Client.WPF` uses `DataTemplate` mappings: `DTCViewModel → DTC`, `LoginViewModel → LogIN`, `solutionsViewModel → Solutions`.

> Existing identifiers preserve original spelling: `UpadteCurrentViewModelCommand` (class), `UpadteCurrentViwModelCommand` (`INavigator`), and `solutionsViewModel` (class).

## DTC Parse and Fail-Closed Patch Pipeline

<p align="center">
  <img src="docs/assets/dtc-pipeline.svg" alt="Two-lane DTC pipeline: profile-driven XML parsing and table decoding above, fail-closed patching with checksum recalculation and atomic writes below" width="1200" />
</p>

**Lane A — profile-driven read & view:** `XML Profile` → `XmlVendorProfileReader` / `ExternalVendorProfileLoader` → `EcuVendorProfileValidator` → `EcuBinaryParser` (SHA-256 + 64 KiB ASCII scan + `VendorProfileMatcher`) → `DtcTableBinaryParser` (`UInt16Iso15031` / `UInt16RawHex` / `Ascii5Char`) → `DTCViewModel` / `DTCTable`. If no caller-supplied profile matches, `Tool` falls back to the deterministic three-row stub table (`P0001`, `C0035`, `U0100`).

**Lane B — fail-closed patch & checksum:** `DtcEditRequest[]` → `BinaryDtcPatcher` (SHA-256 + original-state verification, existing-checksum verification) → `DtcEditResolver` (known switch/mask values, checked bounds) → `ChecksumCalculator` (ordered `Sum`/`Xor`/`CRC` regions) → `DryRun?` → preview only, or `AtomicFileWriter` with sibling temp file and `.bak` backup.

### Animated MVVM and Lifecycle Flow

<p align="center">
  <img src="docs/assets/flow-simulation.svg" alt="Animated runtime flow simulation covering navigation, DTC loading, fail-closed patching, solution map, runtime guarantees, and ViewType readiness" width="1200" />
</p>

The 15-second loop walks through the navigation kernel, the DTC Viewer load path, and the fail-closed patch pipeline. It is pure SVG CSS/SMIL with no scripts and disables motion under `prefers-reduced-motion: reduce`.

- **Startup:** `App.OnStartup` creates and shows `MainWindow`, then subscribes `AppDomain.CurrentDomain.UnhandledException` and `DispatcherUnhandledException`. `HandleException` shows a modal `MessageBox`; the dispatcher handler sets `e.Handled = true`.
- **Navigation:** `Navigator.CurrentViewModel` uses a `ReferenceEquals` guard before raising `PropertyChanged`; `UpadteCurrentViewModelCommand` is a single cached command instance created in the `Navigator` constructor.
- **DTC load in the UI:** `DTCViewModel.LoadFileCommand` picks a `*.bin` file, calls `EcuBinaryParser.ParseAsync(path)` to populate profile metadata, then calls `Tool.ParseAsync(info)` to build the table. `PreviewStubCommand` uses `Tool.BuildStubTable`.

## Tuning Solutions (`Client.Solutions`)

`Client.Solutions.Services.Tool` implements `ITool` and `ISolutionService` and exposes a deterministic, read-only **5-item catalog** of tuning solution descriptors. It is the only production source of solution metadata today; the desktop Solutions view is not wired yet.

| ID | Code | Display Name | Category | Description | Current Behavior |
| --- | --- | --- | --- | --- | --- |
| `1` | `STAGE1` | Stage 1 Tune | Performance | Baseline performance calibration descriptor. | Descriptor only (`Enabled` / `Supported = true`) |
| `2` | `STAGE2` | Stage 2 Tune | Performance | Hardware-matched performance calibration descriptor. | Descriptor only (`Enabled` / `Supported = true`) |
| `3` | `REVLIMIT` | Rev Limiter | Protection | Engine speed limit descriptor. | Descriptor only (`Enabled` / `Supported = true`) |
| `4` | `SPEEDLIMIT` | Speed Limiter | Protection | Vehicle speed limit descriptor. | Descriptor only (`Enabled` / `Supported = true`) |
| `5` | `IDLE` | Idle Adjustment | Comfort | Idle speed descriptor. | Descriptor only (`Enabled` / `Supported = true`) |

### `ISolutionService` Contract and Fail-Safe Execution

| Member | Behavior |
| --- | --- |
| `GetCatalog()` | Returns a read-only `IReadOnlyList<Solution>` with the 5 descriptors above. |
| `FindByCode(code)` | Trims input and compares with `StringComparison.OrdinalIgnoreCase`; returns `null` for blank or unknown codes. |
| `PreviewApply(code)` | Returns `Monitor` with `Status = "Ready"`, `ProgressPercent = 100`, `Level = Info` for supported codes; unknown codes return `Failed` / `0%` / `Error` (*"Unknown solution code."*). Never mutates a binary. |
| `Apply(code, fileInfo)` | Rejects `null` `EcuFileInfo` (*"ECU file metadata is required."*) and unknown codes (`Failed` / `Error`); otherwise returns `Stub` / `100%` / `Info` with *"Stub apply complete; no ECU binary was modified."* |

`Solution` (`Client.Domain.Models.Solution`) carries `Id`, `Code`, `DisplayName`, `Category`, `Description`, `Enabled`, and `Supported`. `Monitor` (`Client.Domain.Models.Monitor`) carries `Operation`, `Status`, `ProgressPercent`, `Message`, `Level` (`Info` / `Warning` / `Error`), and `TimestampUtc`.

### How It Connects to the Desktop App

- **Today:** `Client.Tests/SolutionsAndApiTests.cs` covers the catalog and fail-safe behavior (4 of its 8 `[Fact]` methods exercise `Client.Solutions`, the other 4 cover `Client.API`). `Client.WPF/Views/Solutions.xaml` and `Client.WPF/Controls/SolutionTable.xaml` are empty `Grid` containers, `solutionsViewModel` is an unwired singleton with no members, and `Client.API.Services.API.GetSolutionsAsync` returns an empty list after honoring cancellation.
- **Target flow:** `EcuFileInfo` (from `EcuBinaryParser`) + a selected `Solution` → `ISolutionService.PreviewApply` / `Apply` → `Monitor` progress and status in the Solutions view → a future real patch backend alongside `BinaryDtcPatcher` and the checksum engine.

<details>
<summary><strong>C# usage — read the catalog, preview, and stub-apply a solution</strong></summary>

```csharp
using Client.Domain.Models;
using Client.Domain.Services;
using Client.Solutions.Services;

ISolutionService solutions = new Tool();

IReadOnlyList<Solution> catalog = solutions.GetCatalog();       // 5 descriptors
Solution? stage1 = solutions.FindByCode("stage1");              // case-insensitive

Monitor preview = solutions.PreviewApply("STAGE1");
// Status = "Ready", ProgressPercent = 100, Level = Info

var info = new EcuFileInfo { FileName = "firmware.bin" };
Monitor applied = solutions.Apply("STAGE1", info);
// Status = "Stub", ProgressPercent = 100,
// Message = "Stub apply complete; no ECU binary was modified."
```

</details>

## Technical Capability Matrices

### DTC Decoding and Table Layout

| Capability | Supported values / defaults | Behavior |
| --- | --- | --- |
| Code encodings | `UInt16Iso15031`, `UInt16RawHex`, `Ascii5Char` | ISO 15031-6 / SAE J2012 16-bit layout (e.g. `0x0300 → P0300`), four-digit uppercase hex, or five-character ASCII matching `^[PCBU][0-3][0-9A-F]{3}$` |
| Byte order | `LittleEndian`, `BigEndian` | `BinaryEndianHelper` reads multi-byte fields according to profile layout |
| Table termination | Fixed `EntryCount` or sentinel values (`0x0000`, `0xFFFF` by default) | Sentinel mode stops at the first configured terminator; `MaxEntries = 4096` guards runaway tables |
| Entry layout | `CodeTableOffset`, `EntryStrideBytes = 2`, `CodeFieldOffsetBytes = 0`, `CodeWidthBytes = 2` | All offsets and widths come from the caller-supplied profile |
| Sidecar tables | Optional switch and mask tables | Switch defaults `0x01` enabled / `0x00` disabled; mask defaults `0x01` masked / `0x00` unmasked; strides configurable |
| Profile matching | Signature rules + optional `ExpectedSizeBytes` | Rules support byte `Pattern`, optional `Mask`, `ExactOffset`, or bounded `ScanStart`/`ScanLength` (default `4096`); confidence tiers are `SignatureOnly`, `SizeAndSignature`, `ExplicitOverride` |
| No-match fallback | 3-row stub: `P0001`, `C0035`, `U0100` | Stub rows have no offsets, empty raw bytes, `Enabled = true`, `Masked = false`. A matched profile without a `DtcTable` yields an empty table |

### Checksum Engine

| Category | Values | Parameters / notes |
| --- | --- | --- |
| Sum family | `Sum8`, `Sum16`, `Sum32` | Width, endianness, word mode, initial value, final transform |
| Xor family | `Xor8`, `Xor16`, `Xor32` | Width, endianness, word mode, initial value, final transform |
| CRC family | `Crc16`, `Crc32` | Parameterized `InitialValue`, `Polynomial`, `FinalXor`, `ReflectInput`, `ReflectOutput` — no OEM formulas bundled |
| Accumulation mode | `ChecksumWordMode.Byte`, `ChecksumWordMode.Word` | `Word` accumulates endian-aware aligned words |
| Final transform | `None`, `OnesComplement`, `TwosComplement` | Applied to the accumulated value before encoding checksum bytes |
| Region controls | `StartOffset`, `Length`, `ChecksumOffset`, `WidthBytes`, `Order` | `ExcludeChecksumField` defaults to `true`; regions are recalculated in ascending `Order` |
| Verification output | `ChecksumEvaluationResult` | Reports `RegionId`, `Offset`, `ExpectedBytes`, `ComputedBytes`, and `IsValid` |

### Security and Fail-Closed Hardening

| Control | Limit / default | Where / behavior |
| --- | --- | --- |
| External profile file size | `1 MiB` (`1,048,576` bytes) | `ExternalVendorProfileLoader` rejects oversized sources with a structured error |
| XML document size | `8 MiB` characters | `XmlVendorProfileReader` sets `MaxCharactersInDocument` |
| Entity expansion | `1024` characters | `XmlVendorProfileReader` sets `MaxCharactersFromEntities` |
| XXE hardening | `DtdProcessing.Prohibit`, `XmlResolver = null`, `CheckCharacters = true` | No DTDs, external entities, or external resolvers |
| Strict schema | Unknown elements and attributes rejected | Root is `<EcuProfiles schemaVersion="1">` (one or more profiles) or a single `<EcuVendorProfile>`; signature rules require `<Pattern>` |
| Profile integrity | Optional `expectedSha256` | `ExternalVendorProfileLoader` checks SHA-256 before parsing; duplicate `ProfileId` values are rejected |
| Binary input size | `64 MiB` (`64 * 1024 * 1024` bytes) | `BinaryDtcPatcher` refuses larger inputs with an error result |
| Patch validation | `VerifyExistingChecksums = true`, `VerifyOriginalState = true`, `RequireKnownSwitchMaskValues = true`, `ChecksumPolicy.RequireRegions` | All fail closed by default; `AllowUnchecksummed` is opt-in and emits a warning |
| Overwrite safety | `AllowInPlaceOverwrite = false`, `CreateBackupOnOverwrite = true` | Overwriting the input path is refused unless explicitly allowed; overwrite creates a non-clobbering `.bak` backup |
| Atomic output | Sibling temp file + atomic replace | `AtomicFileWriter`; `DryRun = true` validates and plans patches without writing output |

## Quick Start

### Cross-platform tests (`net6.0` libraries + tests)

Requires the .NET 6 SDK:

```bash
dotnet restore Client.Tests/Client.Tests.csproj
dotnet test Client.Tests/Client.Tests.csproj
```

### Windows desktop build (`net48` WPF shell)

Requires Windows 10/11, Visual Studio 2022 with the *.NET desktop development* workload, and the .NET Framework 4.8 Developer Pack:

```powershell
nuget restore Client.sln
msbuild Client.sln /p:Configuration=Debug
.\Client.WPF\bin\Debug\Client.WPF.exe
```

Or open `Client.sln` in Visual Studio, restore NuGet packages, set `Client.WPF` as the startup project, and press **F5**.

### CI

`.github/workflows/ci.yml` runs on `windows-latest` for pushes to `main` and pull requests:

1. `nuget restore Client.sln`
2. `dotnet restore Client.Tests/Client.Tests.csproj`
3. `msbuild Client.sln /p:Configuration=Release /m`
4. `dotnet test Client.Tests/Client.Tests.csproj --configuration Release --no-restore`

## Code and XML Examples

<details>
<summary><strong>Synthetic XML vendor profile (schema v1)</strong></summary>

Derived from the synthetic test fixture in `Client.Tests/VendorProfileTestData.cs` — not OEM data:

```xml
<EcuProfiles schemaVersion="1">
  <EcuVendorProfile
      profileId="synthetic-em1000"
      vendor="Example Motors"
      family="EM-1000"
      format="Synthetic EM-1000"
      expectedSizeBytes="128">
    <SignatureRules>
      <SignatureRule scanStart="0" scanLength="32">
        <Pattern>53 59 4E 54 48 2D 45 43 55</Pattern>
        <Mask>FF FF FF FF FF FF FF FF FF</Mask>
      </SignatureRule>
    </SignatureRules>
    <HardwareIdOffset offset="32" length="12" />
    <SoftwareIdOffset offset="48" length="12" />
    <DtcTable
        codeTableOffset="64"
        entryStrideBytes="2"
        codeFieldOffsetBytes="0"
        codeWidthBytes="2"
        entryCount="2"
        endianness="LittleEndian"
        encoding="UInt16Iso15031"
        switchTableOffset="80"
        switchEntryStrideBytes="1"
        enabledValue="0x01"
        disabledValue="0x00"
        maskTableOffset="84"
        maskEntryStrideBytes="1"
        maskedValue="0x01"
        unmaskedValue="0x00" />
    <ChecksumRegions>
      <ChecksumRegion
          regionId="crc32"
          startOffset="0"
          length="128"
          checksumOffset="124"
          widthBytes="4"
          algorithm="Crc32"
          endianness="BigEndian"
          wordMode="Byte"
          initialValue="0xFFFFFFFF"
          polynomial="0x04C11DB7"
          finalXor="0xFFFFFFFF"
          reflectInput="true"
          reflectOutput="true"
          finalTransform="None"
          excludeChecksumField="true"
          order="0" />
    </ChecksumRegions>
  </EcuVendorProfile>
</EcuProfiles>
```

</details>

<details>
<summary><strong>C# usage — load a profile, parse a binary, and dry-run a patch</strong></summary>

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

`DtcEditRequest` also supports `Masked`, `EntryIndex` (to disambiguate duplicate codes), and `ExpectedOriginalRawValue`. `DryRun = true` validates edits and checksums without writing `firmware.patched.bin`; set it to `false` to write output atomically.

</details>

## Test Suite Breakdown

`Client.Tests` contains **7 test files** with **61 `[Fact]` methods** on `net6.0`:

| Test file | Facts | Coverage |
| --- | ---: | --- |
| `DtcTableParsingTests.cs` | 12 | Fixed-count and sentinel table layouts, all three encodings, switch/mask tables |
| `VendorProfileLoaderTests.cs` | 10 | File-size cap, SHA-256 verification, duplicate IDs, batch loading, structured errors |
| `VendorProfileParsingTests.cs` | 10 | Strict XML schema, XXE hardening, offset/table/checksum validation |
| `ChecksumCalculatorTests.cs` | 8 | Sum/Xor/CRC algorithms, word mode, transforms, self-exclusion, ordering |
| `SolutionsAndApiTests.cs` | 8 | Offline `Client.Solutions` catalog and `Client.API` deterministic stubs |
| `BinaryDtcPatcherTests.cs` | 7 | Fail-closed flags, edit resolution, checksum updates, dry run, backups, atomic writes |
| `EcuAndDtcTests.cs` | 6 | ECU file parsing, SHA-256, profile matching, DTC normalization/toggling |
| **Total** | **61** | **7 files** |

## Known Placeholders and Roadmap

| Area | Current state | Next step |
| --- | --- | --- |
| `Login` / `Solutions` views | `LogIN.xaml` and `Solutions.xaml` are empty `Grid`s; `LoginViewModel` and `solutionsViewModel` are minimal singletons | Build wired views; connect `solutionsViewModel` to `Client.Solutions.Services.Tool` and `LoginViewModel` to `Client.API.Services.API` or a real service |
| `New`, `HEXView`, `Plot`, `Map`, `Website`, `View3D` | No views or DataTemplates; command assigns `CurrentViewModel = null` | Add ViewModels + views + DataTemplates + toolbar entries for `Login` and `Map` if needed |
| `SideTab` | Static sample strings and empty combos; no bindings or commands | Bind search, Brand/Model, hardware/software IDs, and status panels to real domain state |
| External XML profiles & patching | Implemented and tested in `Client.DTC` only; `DTCViewModel` default constructor uses an empty profile provider | Add profile picker + patch preview/apply UI keeping `DryRun` and fail-closed defaults visible |
| `SolutionTable` control | Empty `Grid`, not referenced by `Solutions.xaml` | Remove or implement as part of the Solutions view |
| Backend, auth, persistence | None; `Client.API` returns deterministic `stub:<username>` account, empty solutions, `stub-job-<sha prefix>`, and `Stubbed` monitor | Replace behind `IApiClient` when a backend exists |

## Repository Layout

```text
Tunning-system-WPF/
├── Client.sln                     # 6 projects (VS 2022, Debug/Release)
├── Client.WPF/                    # net48 WPF shell (WinExe)
│   ├── App.xaml / App.xaml.cs     # MaterialDesign dark theme, DataTemplates, startup + exception hooks
│   ├── Views/                     # MainWindow, DTC (full), LogIN/Solutions (empty Grids)
│   ├── Controls/                  # NavigationBar, SideTab, DTCTable (virtualized DataGrid), SolutionTable
│   ├── ViewModels/                # DTCViewModel (wired), LoginViewModel/solutionsViewModel (singletons)
│   ├── Commands/                  # UpdateCurrentViewModelCommand.cs (class UpadteCurrentViewModelCommand)
│   ├── state/Navigator/           # INavigator, Navigator, ViewType
│   ├── Models/                    # ObservableObject
│   └── assets/                    # logo.* + toolbar/icon PNGs
├── Client.Domain/                 # net48;net6.0 models + service contracts
├── Client.DTC/                    # net48;net6.0 parser + profile engine + patcher/checksums
├── Client.Solutions/              # net48;net6.0 solutions catalog stub
├── Client.API/                    # net48;net6.0 offline API stub
├── Client.Tests/                  # net6.0 xUnit tests (7 files, 61 facts)
├── .github/workflows/ci.yml       # windows-latest Release build + tests
├── docs/
│   ├── assets/                    # hero-banner, architecture-overview, dtc-pipeline, app-shell-mockup, flow-simulation SVGs + badges/
│   ├── context/                   # architecture and UI control/gap deep dives
│   ├── flows/                     # Excalidraw v2 diagrams
│   ├── PROJECT_CONTEXT.md
│   └── PRE_PUBLISH_AUDIT.md
├── Plans/                         # Logic, UI, and Documentary plans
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
