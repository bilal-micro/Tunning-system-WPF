# 01 — Architecture & Modules

> Verified against `main` @ `e3fd4e0`. Solution format: Visual Studio 2022 (`17.6.33815.320`), `SolutionGuid = {74DE4F9B-246A-455F-B630-A43563E4296A}`.

## Solution Projects

| Project | csproj style | ProjectGuid | Target(s) | Output | State |
| --- | --- | --- | --- | --- | --- |
| `Client.WPF` | Legacy MSBuild (ToolsVersion 15.0) | `{49C7B68A-2CAE-4AA5-8D62-783AB3DAFE96}` | `net48` (`TargetFrameworkVersion v4.8`) | `WinExe`, `Client.WPF.exe` | Working shell + DTC Viewer |
| `Client.Domain` | SDK-style | `{B7264A6F-8124-42F4-AFD7-C5E346D3B97B}` | `net48;net6.0` | Library | Implemented models/contracts |
| `Client.API` | SDK-style | `{0E863DBC-E6B1-49A9-A79E-08379C53B79C}` | `net48;net6.0` | Library | Offline stub |
| `Client.DTC` | SDK-style | `{18023B50-C8FF-4FC2-A9DF-9D6905DD1B55}` | `net48;net6.0` | Library | Parser, profiles, patcher, checksums |
| `Client.Solutions` | SDK-style | `{EB88A69E-48BB-424C-BF7B-7E77120DDEDA}` | `net48;net6.0` | Library | Catalog stub |
| `Client.Tests` | SDK-style | `{C1D2E3F4-5A6B-4C7D-8E9F-0A1B2C3D4E5F}` | `net6.0` | Test library | 61 xUnit `[Fact]` tests |

- All six projects have `Debug|Any CPU` and `Release|Any CPU` configurations in `Client.sln`.
- `Client.WPF` references `Client.Domain`, `Client.DTC`, `Client.Solutions`, and `Client.API` using `<ProjectReference>` with `<SetTargetFramework>TargetFramework=net48</SetTargetFramework>` so the multi-target libraries compile into the WPF app.
- `Client.DTC`, `Client.Solutions`, and `Client.API` reference `Client.Domain`. `Client.API` adds `System.Net.Http` for `net48` only.
- `Client.WPF` uses `packages.config` with `MaterialDesignColors 2.1.4`, `MaterialDesignThemes 4.9.0`, and `Microsoft.Xaml.Behaviors.Wpf 1.1.39`; `MaterialDesignThemes.targets` is imported with an existence guard.
- Libraries set `LangVersion=latest`, `Nullable=enable`, and enable implicit usings only on non-`net48` targets.

## Client.WPF — Shell

### Composition (`App.xaml` / `App.xaml.cs`)

- Merged theme dictionaries: `MaterialDesignTheme.Dark.xaml`, `MaterialDesignTheme.Defaults.xaml`, `MaterialDesignColor.Blue.xaml` (Primary), `MaterialDesignColor.LightBlue.xaml` (Accent).
- Global resource `main` = `MainWindowViewModel`; `MainWindow` sets `DataContext="{StaticResource main}"`.
- Implicit styles for `UserControl`, `TextBox` (`MaterialDesignOutlinedTextBox`), `TextBlock` (`MaterialDesignBody1TextBlock`), `Button` (`MaterialDesignFlatAccentBgButton`).
- `DataTemplate`s map `DTCViewModel → Views/DTC`, `LoginViewModel → Views/LogIN`, `solutionsViewModel → Views/Solutions`.
- `OnStartup`: create + `Show()` `MainWindow` → subscribe `AppDomain.CurrentDomain.UnhandledException` and `DispatcherUnhandledException` → `base.OnStartup(e)`.
- `HandleException` shows a modal error `MessageBox`; dispatcher handler sets `e.Handled = true`.

### MVVM kernel

| Symbol | File | Responsibility |
| --- | --- | --- |
| `ObservableObject` | `Models/ObservableObject.cs` | `INotifyPropertyChanged`; protected `OnPropertyChanged(string)` |
| `ViewModelBase` | `ViewModels/ViewModelBase.cs` | Abstract base deriving from `ObservableObject` |
| `MainWindowViewModel` | `ViewModels/MainWindowViewModel.cs` | Exposes `INavigator Navigator { get; set; } = new Navigator();` |
| `ViewType` | `state/Navigator/Navigator.cs` | `New, HEXView, Plot, Solution, Map, DTC, Login, Website, View3D` |
| `INavigator` | `state/Navigator/INavigator.cs` | `CurrentViewModel { get; set; }`, `UpadteCurrentViwModelCommand { get; }` (typo preserved) |
| `Navigator` | `state/Navigator/Navigator.cs` | Creates one `UpadteCurrentViewModelCommand` in constructor; `CurrentViewModel` setter guards `ReferenceEquals` then raises `OnPropertyChanged` |
| `UpadteCurrentViewModelCommand` | `Commands/UpdateCurrentViewModelCommand.cs` | Maps `Solution`/`DTC`/`Login` to cached singleton ViewModels; maps `New`/`HEXView`/`Plot`/`Map`/`Website`/`View3D` to `null` |
| `DTCViewModel` | `ViewModels/DTCViewModel.cs` | Wired to `IDtcService` + `IEcuFileParser`; commands, loading state, metadata, selection, toggle |
| `LoginViewModel`, `solutionsViewModel` | `ViewModels/*.cs` | Lazy `GetInstance()` singletons with no service wiring |

### Views & controls

| Element | File | State |
| --- | --- | --- |
| `MainWindow` | `Views/MainWindow.xaml` | `1367×650`; column 0 `SideTab`; column 1 `NavigationBar` + `ContentControl` host + logo fallback on null ViewModel |
| `DTC` | `Views/DTC.xaml` | Full dark DTC Viewer: header counters, `Preview Stub` / `Load ECU Binary...`, loading/error banners, profile metadata card, `DTCTable`, empty state, selection inspector, `Toggle Enabled` |
| `DTCTable` | `Controls/DTCTable.xaml(.cs)` | Read-only virtualized `DataGrid` (Code, Offset, Raw Value, Masked, Enabled checkbox, Description) with `OffsetHexConverter`/`RawBytesHexConverter` |
| `NavigationBar` | `Controls/NavigationBar.xaml` | Brand block + 7 buttons bound to `UpadteCurrentViwModelCommand` with `x:Static ViewType.*` |
| `SideTab` | `Controls/SideTab.xaml` | Static placeholder controls (search, Brand/Model combos, hardware/software sample rows, `MAP PACK PLS`/`ORIGINAUN`) |
| `LogIN`, `Solutions` | `Views/LogIN.xaml`, `Views/Solutions.xaml` | Empty `Grid` placeholders |
| `SolutionTable` | `Controls/SolutionTable.xaml` | Empty `Grid` (not referenced) |

## Client.Domain — Models & Contracts

- Models: `EcuFileInfo`, `Account`, `Monitor` (`MonitorLevel`), `Solution`, `DTC/{DTCTable,DTCItem,DTCName}`, `ECU/{EcuVendorProfile,EcuChecksumModels,DtcPatchModels,VendorProfileValidationModels}`.
- Services: `ITool` (`Name`), `IEcuFileParser`, `IDtcService`, `ISolutionService`, `IApiClient` (`IEcuContracts.cs`); `IEcuVendorProfileProvider`, `IDtcBinaryDecoder`, `IDtcTableParser` (`IVendorEcuContracts.cs`); `IEcuVendorProfileValidator`, `IEcuProfileFormatReader`, `IEcuVendorProfileLoader`, `IChecksumCalculator`, `IDtcBinaryPatcher` (`IEcuPatchContracts.cs`).

## Client.DTC — Binary Engine

| Symbol | File | Responsibility |
| --- | --- | --- |
| `Tool` | `Services/Tool.cs` | `ITool` + `IDtcService`; stub table (3 codes), code normalization, `SetEnabled`, profile-aware `ParseAsync` |
| `EcuBinaryParser` | `Services/EcuBinaryParser.cs` | Streaming SHA-256 + 64 KiB ASCII prefix scan; heuristic HW/SW/format; profile metadata offsets |
| `VendorProfileMatcher` | `Services/VendorProfileMatcher.cs` | Matches caller profiles by signature rules (mask/exact offset/scan window) + optional expected size |
| `DtcTableBinaryParser` | `Services/DtcTableBinaryParser.cs` | Fixed-count or sentinel-terminated tables, optional switch/mask tables |
| `DtcBinaryDecoder` | `Services/DtcBinaryDecoder.cs` | Decodes `UInt16Iso15031`, `UInt16RawHex`, `Ascii5Char`; `IsValidCodeShape` |
| `ExternalVendorProfileLoader` | `Services/ExternalVendorProfileLoader.cs` | 1 MiB default cap, SHA-256 check, streaming read, directory batch load, structured errors |
| `XmlVendorProfileReader` | `Services/XmlVendorProfileReader.cs` | XXE-hardened strict XML reader (`DtdProcessing.Prohibit`, `XmlResolver=null`, 8 MiB doc / 1024 entity caps) |
| `EcuVendorProfileValidator` | `Services/EcuVendorProfileValidator*.cs` | Shared profile/table/checksum validation |
| `InMemoryVendorProfileProvider` | `Services/InMemoryVendorProfileProvider.cs` | Validated in-memory registry; `FromLoadResult`; defaults to empty |
| `BinaryDtcPatcher` | `Services/BinaryDtcPatcher.cs` | Fail-closed patch planning, checksum recalculation, atomic output, backup |
| `ChecksumCalculator` | `Services/ChecksumCalculator.cs` | Sum/Xor/Crc standard algorithms, byte/word mode, transforms, self-exclusion, ordering |
| `AtomicFileWriter` | `Services/AtomicFileWriter.cs` | Internal sibling-temp atomic write + non-clobbering `.bak` backup |
| `DtcEditResolver`, `BinaryEndianHelper`, `XmlProfileValueParser` | `Services/*.cs` | Internal edit planning, endian/checked helpers, strict value parsing |

## Client.Solutions & Client.API

- `Client.Solutions.Services.Tool` (`ITool`, `ISolutionService`): read-only catalog of 5 descriptors (`STAGE1`, `STAGE2`, `REVLIMIT`, `SPEEDLIMIT`, `IDLE`); `PreviewApply`/`Apply` return `Monitor` statuses without binary changes.
- `Client.API.Services.API` (`IApiClient`): offline stubs — `AuthenticateAsync` returns `stub:<username>` Guest account, `GetSolutionsAsync` returns empty list, `SubmitFileAsync` returns `stub-job-<sha prefix>`, `GetJobStatusAsync` returns `Stubbed`/100% monitor. No network calls.

## Client.Tests & CI

- 7 test classes (61 `[Fact]`) + `VendorProfileTestData` helper under `Client.Tests/`.
- `.github/workflows/ci.yml`: on `windows-latest`, setup .NET 6 SDK + MSBuild + NuGet → `nuget restore Client.sln` → `dotnet restore Client.Tests/Client.Tests.csproj` → `msbuild Client.sln /p:Configuration=Release /m` → `dotnet test Client.Tests/Client.Tests.csproj --configuration Release --no-restore`.

## Recent Milestones

| Commit | Subject |
| --- | --- |
| `a86bc42` → `ecb7cf4` | Core models/contracts, offline API stub, DTC tool + ECU parser |
| `b2e3449` → `bf2f219` | API stub, Solutions tool, WPF navigation/view models |
| `162a862` | ECU/DTC/solutions/API tests |
| `34dbaee` → `7cf8510` | Multi-target solution, README/audit/plans |
| `4cb0477` → `2ee3d02` | Profile parsing/matching, DTC viewer/navigation UI |
| `e1508f7` → `87e1d8d` | Binary patcher/checksums, profile validation/XML loader |
| `6167602` → `e3fd4e0` | Plans/architecture docs, GitHub Actions CI |

## Build Notes

- `Client.WPF` is Windows-only (`net48`); packages restored via `packages.config`.
- Bundling policy: no OEM addresses/profiles, firmware binaries, proprietary checksum formulas, or network endpoints are bundled.
- The `Client.DTC` engine is `net48`-safe and used by `DTCViewModel` via `Tool` + `EcuBinaryParser`; external XML loading and patching are library-only and tested, awaiting a UI surface.
