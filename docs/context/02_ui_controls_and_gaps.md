# 02 — UI Controls, Assets & Known Gaps

Verified against `main` @ `e3fd4e0`.

## `NavigationBar` — Command Wiring Map

`Client.WPF/Controls/NavigationBar.xaml` (`StackPanel` in `ScrollViewer`, background `#484D4F`):

| Button label | Asset | `CommandParameter` | Effect in `Execute` |
| --- | --- | --- | --- |
| **New** | `../assets/new.png` | `ViewType.New` | `CurrentViewModel = null` (logo fallback) |
| **Hex View** | `../assets/hex-view.png` | `ViewType.HEXView` | `CurrentViewModel = null` |
| **DTC** | `../assets/dtc.png` | `ViewType.DTC` | `CurrentViewModel = DTCViewModel.GetInstance()` |
| **Solutions** | `../assets/setting.png` | `ViewType.Solution` | `CurrentViewModel = solutionsViewModel.GetInstance()` |
| **2D View** | `../assets/map-view.png` | `ViewType.Plot` | `CurrentViewModel = null` |
| **Website** | `../assets/website.png` | `ViewType.Website` | `CurrentViewModel = null` |
| **3D View** | `../assets/3d-view.png` | `ViewType.View3D` | `CurrentViewModel = null` |

- All buttons bind `Command="{Binding UpadteCurrentViwModelCommand}"`; `NavigationBar` receives `DataContext="{Binding Navigator}"` from `MainWindow`.
- Brand block: `Image Source="../assets/logo.png"` + `TextBlock "File Express"`.
- No button targets `ViewType.Login` or `ViewType.Map` (both enum values exist).
- Local styles override `Button` width 90, height 95, background `#484D4F`, border 0; accent border `#ECB159`.

## `MainWindow` Layout

- `Title="MainWindow"`, `Height="650"`, `Width="1367"`, `DataContext="{StaticResource main}"`.
- Root `Grid` background `#0C0C34`; columns `.3*` and `*`.
- Column 0: `Border` containing `<controls:SideTab Margin="10"/>`.
- Column 1: two-row grid — row 0 (`#484D4F`) mounts `NavigationBar`; row 1 (`#242627`) mounts `<ContentControl Content="{Binding Navigator.CurrentViewModel}"/>` plus a centered `logo.png` shown only when `CurrentViewModel` is `null`.

## `DTC` Viewer (`Views/DTC.xaml`)

- Resources: `BooleanToVisibilityConverter`, dark styles for metadata labels/values, detail labels/values, primary/secondary/danger buttons.
- Row 0 header: title + bound file name; counters `Total` / `Enabled` / `Masked`; `Preview Stub` and `Load ECU Binary...` buttons.
- Row 1: indeterminate `ProgressBar` bound to `IsLoading`; dismissible error banner bound to `HasError`/`ErrorMessage`/`ClearErrorCommand`; profile card (`HasFileLoaded`) showing `Vendor`, `Family`, `Profile ID`, `Format`, `Hardware ID`, `Software ID`, `File Size`, `Status`.
- Row 2: `controls:DTCTable` (`HasItems`) or empty-state panel (`ShowEmptyState`) with load/preview actions and guidance text.
- Row 3: selection inspector (`HasSelection`) with code, severity, description, `Toggle Enabled`, offset, raw value, state, mask; fallback hint when no row selected.

### `DTCTable` (`Controls/DTCTable.xaml(.cs)`)

- Read-only `DataGrid` (`EnableRowVirtualization`, recycling) bound to `Items` / `SelectedItem`.
- Columns: `Code`, `Offset` (`OffsetHexConverter`), `Raw Value` (`RawBytesHexConverter`), `Masked` (one-way checkbox), `Enabled` (checkbox bound one-way with `ToggleEnabledCommand` + row parameter), `Description` (`Name.Description`).
- Converters are declared in `DTCTable.xaml.cs`.

### `DTCViewModel` Binding Surface

- Commands: `LoadFileCommand`, `PreviewStubCommand`, `ToggleEnabledCommand`, `ClearErrorCommand`.
- File/profile properties: `FileInfo`, `Table`, `Items`, `HasFileLoaded`, `HasMatchedProfile`, `ProfileStatusText`, `*Display` properties, `IsLoading`, `ErrorMessage`, `HasError`, `HasItems`, `ShowEmptyState`, `TotalCount`, `EnabledCount`, `MaskedCount`.
- Selection properties: `SelectedItem`, `SelectedCode`, `SelectedDescription`, `SelectedSeverity`, `SelectedOffsetText`, `SelectedRawValueHex`, `SelectedEnabled`, `SelectedMasked`, `SelectedEnabledText`, `SelectedMaskedText`, `HasSelection`, `ShowNoSelectionHint`.
- Constructor injection: `DTCViewModel(IDtcService, IEcuFileParser = null, Func<string> filePicker = null)` (internal); default public constructor uses `Tool` + `EcuBinaryParser`.

## `SideTab` — Placeholder Layout

`Controls/SideTab.xaml`, 7-row grid (`160`, `*`, `*`, `*`, `140`, `*`, `*`) with static content:

| Row | Content |
| --- | --- |
| 0 | `logo.jpg` |
| 1 | Search `TextBox` + `Button Content="O"` (`#0C0C28`) |
| 2 | `Brand` label + empty `ComboBox` |
| 3 | `Model` label + empty `ComboBox` |
| 4 | `ListView`: `Hardware : 125545454554`, `Software : 125545454554` |
| 6 | `StackPanel`: `MAP PACK PLS`, `ORIGINAUN` |

No bindings/commands are attached; these remain static placeholders.

## Empty / Placeholder Views & Controls

| File | Content |
| --- | --- |
| `Views/LogIN.xaml` (+ `.cs`) | Empty `Grid` |
| `Views/Solutions.xaml` (+ `.cs`) | Empty `Grid` |
| `Controls/SolutionTable.xaml` (+ `.cs`) | Empty `Grid` (not referenced in XAML) |
| `ViewModels/LoginViewModel.cs`, `ViewModels/solutionsViewModel.cs` | Lazy singleton with no members |
| `ViewType.New/HEXView/Plot/Map/Website/View3D` | Reset content host to `null` (logo fallback) |

## Resource & Asset Inventory

| Asset | Used by | Notes |
| --- | --- | --- |
| `Client.WPF/assets/logo.png` | `NavigationBar.xaml`, `MainWindow.xaml` | Brand icon + content fallback |
| `Client.WPF/assets/logo.jpg` | `SideTab.xaml` | Sidebar logo |
| `Client.WPF/assets/logo.ico` | csproj `<Resource>` | App icon candidate |
| `logo.jpg` (repo root) | Not referenced | Root copy |
| `new.png`, `hex-view.png`, `dtc.png`, `setting.png`, `map-view.png`, `website.png`, `3d-view.png` | `NavigationBar.xaml`, `DTC.xaml` (`dtc.png`) | Toolbar/empty-state icons |
| `16-hex.png`, `16-hilo.png`, `32-hex.png`, `32-hilo.png`, `8-hex.png`, `8-hilo.png`, `2d-view.png`, `about.png`, `exite.png`, `search.png` | Not referenced in XAML | Reserved map/diagnostic icons |

All 20 files under `Client.WPF/assets/` plus root `logo.jpg` are tracked and registered as `<Resource>` in `Client.WPF.csproj`.

## Verified Remaining Gaps (Not Fixed Here)

| # | Severity | Issue | Location |
| --- | --- | --- | --- |
| 1 | Medium (UI) | `Login` and `Solutions` views are empty placeholders; `LoginViewModel`/`solutionsViewModel` are unwired | `Views/LogIN.xaml`, `Views/Solutions.xaml`, `ViewModels/*` |
| 2 | Medium (UI) | `New`/`HEXView`/`Plot`/`Map`/`Website`/`View3D` have no views and reset to logo fallback | `UpdateCurrentViewModelCommand.cs:47-54` |
| 3 | Medium (UI) | `SideTab` fields are static sample strings; no command/binding wiring | `Controls/SideTab.xaml:49-58` |
| 4 | Medium (UI) | External XML profile loading and `BinaryDtcPatcher` are not exposed in the UI (library + tests only) | `DTCViewModel` uses default `Tool`/`EcuBinaryParser` without provider |
| 5 | Low (typo) | `UpadteCurrentViewModelCommand`, `UpadteCurrentViwModelCommand`, `solutionsViewModel`, `exite.png` | multiple |
| 6 | Low (UI) | `Grid.Row="6"` is last row; placeholder panel occupies it (previously `Grid.Row="10"`) | `Controls/SideTab.xaml:55` |
| 7 | Low (meta) | Brand "File Express" vs repo name; `Solutions` button icon is `setting.png` | `NavigationBar.xaml` |
| 8 | Info | `Views/Solutions.xaml.cs`, `Controls/SolutionTable.xaml.cs`, etc. are default empty code-behinds | `*.xaml.cs` |
| 9 | Info | `SolutionTable` control is unused by `Solutions.xaml` | `Controls/SolutionTable.xaml` |

## Safe UI Extension Checklist

1. Add profile-loading UI (file picker + `ExternalVendorProfileLoader` + `InMemoryVendorProfileProvider`) and inject `Tool(provider)` / `EcuBinaryParser(provider)` into `DTCViewModel`.
2. Add a patch preview/apply surface around `BinaryDtcPatcher` keeping `DryRun`/fail-closed defaults visible.
3. Implement `LogIN`/`Solutions` bindings and non-empty views; wire `solutionsViewModel` to `Client.Solutions.Services.Tool` and `LoginViewModel` to `Client.API.Services.API` (or real service).
4. Add view models + `DataTemplate`s for `New`, `HEXView`, `Plot`, `Map`, `Website`, `View3D`.
5. Replace `SideTab` static placeholders with bindings to real domain models.
