# 02 — UI Controls, Assets & Known Gaps

Read-only observations verified at `main` @ `bbf46e3`.

## `NavigationBar` — Command Wiring Map

`Client.WPF/Controls/NavigationBar.xaml` (`StackPanel` background `#484D4F`):

| Button label | Asset | `CommandParameter` | Icon/asset present | Effect in `Execute` |
| --- | --- | --- | --- | --- |
| **New** | `../assets/new.png` | `ViewType.New` | Yes | No-op (no `switch` case) |
| **Hex View** | `../assets/hex-view.png` | `ViewType.HEXView` | Yes | No-op |
| **DTC** | `../assets/dtc.png` | `ViewType.DTC` | Yes | `Navigator._CurrentViewModel = DTCViewModel.GetInstance()` |
| **Solutions** | `../assets/setting.png` | `ViewType.Solution` | Yes | `Navigator._CurrentViewModel = solutionsViewModel.GetInstance()` |
| **2D View** | `../assets/map-view.png` | `ViewType.Plot` | Yes | No-op |
| **Website** | `../assets/website.png` | `ViewType.Plot` | Yes | No-op (duplicate `Plot` mapping) |
| **3D View** | `../assets/3d-view.png` | `ViewType.New` | Yes | No-op (duplicate `New` mapping) |

- All buttons bind `Command="{Binding UpadteCurrentViwModelCommand}"`.
- Brand block: `Image Source="../assets/logo.png"` + `TextBlock Text="File Express" FontSize="35"` (line 30).
- No `ViewType.Login` or `ViewType.Map` button exists in the bar.
- Local style overrides `Button` width 90, height 95, background `#484D4F`, border 0; border brush accent `#ECB159` on several buttons.

## `SideTab` — Layout Map

`Client.WPF/Controls/SideTab.xaml`, `Grid.RowDefinitions`: `160`, `*`, `*`, `*`, `140`, `*`, `*` → **7 rows (0–6)**.

| Grid.Row | Content |
| --- | --- |
| 0 | `Image Source="../assets/logo.jpg"` |
| 1 | Search `TextBox` + `Button Content="O"` in a `#0C0C28` grid |
| 2 | `TextBlock "Brand"` + empty `ComboBox` |
| 3 | `TextBlock "Model"` + empty `ComboBox` |
| 4 | `ListView`: `Hardware : 125545454554`, `Software : 125545454554` |
| **10** | `StackPanel` with `TextBlock "MAP PACK PLS"` and `TextBlock "ORIGINAUN"` (lines 55–57) |

- `Grid.Row="10"` is out of range for a 7-row grid; WPF clamps it to the last defined row (row 6).
- Rows 5 and 6 otherwise contain no direct content.
- No bindings/commands are attached; controls are static placeholders.

## `MainWindow` Layout

- `Title="MainWindow"`, `Height="650"`, `Width="1367"`, `DataContext="{StaticResource main}"`.
- `Grid Background="#0C0C34"`, columns `.3*` and `*`.
- Column 0: `Border` (black 2px, margin 7) containing `<controls:SideTab Margin="10"/>`.
- Column 1: **empty** at HEAD. Earlier commit `064fb2c` contained `NavigationBar` + `ContentControl` host; not mounted in `2ef4d08`/`bbf46e3`.
- `App.xaml` sets implicit `UserControl` background `#FEFBF6`, but `MainWindow` grid uses `#0C0C34` and `SideTab` children override with `#0C0C28`.

## Empty Views & Controls

| File | Content |
| --- | --- |
| `Views/DTC.xaml` (+ `.cs`) | Empty `Grid` |
| `Views/LogIN.xaml` (+ `.cs`) | Empty `Grid` |
| `Views/Solutions.xaml` (+ `.cs`) | Empty `Grid` |
| `Controls/DTCTable.xaml` (+ `.cs`) | Empty `Grid` (not referenced in XAML) |
| `Controls/SolutionTable.xaml` (+ `.cs`) | Empty `Grid` (not referenced in XAML) |

## Resource & Asset Inventory

| Asset | Used by | Notes |
| --- | --- | --- |
| `Client.WPF/assets/logo.png` | `NavigationBar.xaml` | Brand icon |
| `Client.WPF/assets/logo.jpg` | `SideTab.xaml` | Sidebar logo (27,652 B) |
| `Client.WPF/assets/logo.ico` | csproj `<Resource>` | App icon candidate |
| `logo.jpg` (repo root) | Not referenced | 27,652 B duplicate-size image |
| `new.png`, `hex-view.png`, `dtc.png`, `setting.png`, `map-view.png`, `website.png`, `3d-view.png` | `NavigationBar.xaml` | Toolbar icons |
| `16-hex.png`, `16-hilo.png`, `32-hex.png`, `32-hilo.png`, `8-hex.png`, `8-hilo.png`, `2d-view.png`, `about.png`, `exite.png`, `search.png` | Not referenced in XAML at HEAD | Reserved map/diagnostic icons |

All 20 files under `Client.WPF/assets/` plus root `logo.jpg` are tracked and included as `<Resource>` where listed in `Client.WPF.csproj`. See `PRE_PUBLISH_AUDIT.md` for licensing confirmation.

## Verified Defects & Gaps (Do Not Fix in Documentary Mode)

| # | Severity | Issue | Location |
| --- | --- | --- | --- |
| 1 | High (repo) | 4 MiB ECU firmware `.bin` tracked at root | `vag_bosch_edc17c74_...bin` |
| 2 | High (repo) | Personal username/local paths in tracked NuGet/obj/binary files | `.vs/`, `Client.*/obj/`, `*/bin/` |
| 3 | Medium (repo) | No `.gitignore`; 196 artifact files tracked | root |
| 4 | Medium (UI) | `NavigationBar` and content host unmounted | `Views/MainWindow.xaml` |
| 5 | Medium (nav) | 4 `ViewType` values have no handler; 2 duplicate button mappings | `UpdateCurrentViewModelCommand.cs`, `NavigationBar.xaml` |
| 6 | Medium (arch) | `Client.WPF` (`net48`) has no references to `net6.0` libraries | `Client.WPF.csproj` |
| 7 | Low (typo) | `UpadteCurrentViwModelCommand`, `UpadteCurrentViewModelCommand`, `solutionsViewModel`, `exite.png` | multiple |
| 8 | Low (typo) | `Client.Solutions` declares `namespace Client.DTC.Services` | `Client.Solutions/Services/Tool.cs` |
| 9 | Low (UI) | `Grid.Row="10"` in 7-row grid | `SideTab.xaml:55` |
| 10 | Low (UI) | Placeholder labels (`125545454554`, `MAP PACK PLS`, `ORIGINAUN`), brand "File Express" vs repo name | `SideTab.xaml:51-57`, `NavigationBar.xaml:30` |
| 11 | Low (meta) | `Copyright ©  2024` with no company/product metadata | `Properties/AssemblyInfo.cs:15` |
| 12 | Info | `ViewModelBase` is empty and does not derive from `ObservableObject`; `ITool` is a class not an interface | `ViewModels/ViewModelBase.cs`, `Client.Domain/Services/ITool.cs` |
| 13 | Info | `Navigator.UpadteCurrentViwModelCommand` returns a new command instance on every getter access | `state/Navigator/Navigator.cs` |

## Safe UI Extension Checklist

1. Restore column 1 of `MainWindow.xaml` with `<controls:NavigationBar/>` and a `<ContentControl Content="{Binding Navigator.CurrentViewModel}"/>` (or place `DataContext` on the control as needed).
2. Give `NavigationBar` a DataContext exposing `UpadteCurrentViwModelCommand` (e.g., `Navigator` or `MainWindowViewModel`).
3. Add `ViewType` cases + DataTemplates + non-empty views for `New`, `HEXView`, `Plot`, `Map`.
4. Replace static `SideTab` placeholders with bindings to real domain models once implemented.
