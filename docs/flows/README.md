# Flow Diagrams — Tunning-system-WPF

All files are **Excalidraw v2 JSON** (`.excalidraw`). Open them at [excalidraw.com](https://excalidraw.com) (File → Open) or with the [VS Code Excalidraw extension](https://marketplace.visualstudio.com/items?itemName=pomdtr.excalidraw-editor).

## Index

| File | Purpose | Depicted source files / symbols |
| --- | --- | --- |
| [`01_system_architecture.excalidraw`](01_system_architecture.excalidraw) | Six-project solution topology: `net48` WPF shell referencing multi-target `net48;net6.0` libraries, `net6.0` xUnit tests, and `windows-latest` CI | `Client.sln`; `Client.WPF/Client.WPF.csproj`; `Client.{Domain,DTC,Solutions,API}/*.csproj`; `Client.Tests/Client.Tests.csproj`; `.github/workflows/ci.yml`; `DTCViewModel` wiring to `Tool`/`EcuBinaryParser` |
| [`02_navigation_and_exception_lifecycle.excalidraw`](02_navigation_and_exception_lifecycle.excalidraw) | Startup → `MainWindow` → `NavigationBar` → `UpadteCurrentViewModelCommand` → `Navigator.CurrentViewModel` → `DataTemplate` render, with `ViewType` branch (singletons vs `null` logo fallback) plus dual exception channels (`DispatcherUnhandledException` + `AppDomain.UnhandledException` → `HandleException`) | `Client.WPF/App.xaml.cs::OnStartup`, `Current_DispatcherUnhandledException`, `CurrentDomain_UnhandledException`, `HandleException`; `Views/MainWindow.xaml`; `Controls/NavigationBar.xaml`; `Commands/UpdateCurrentViewModelCommand.cs::Execute`; `state/Navigator/Navigator.cs`; `ViewModels/*.cs::GetInstance`; `App.xaml` DataTemplates |
| [`03_dtc_parse_and_patch_pipeline.excalidraw`](03_dtc_parse_and_patch_pipeline.excalidraw) | External XML profile loading → validated provider → `EcuBinaryParser` / `Tool` / `DtcTableBinaryParser` decoding (fallback stub) → DTC Viewer bindings; plus fail-closed `BinaryDtcPatcher` → `ChecksumCalculator` → dry-run/atomic write → `DtcPatchResult` | `Client.DTC/Services/{ExternalVendorProfileLoader,XmlVendorProfileReader,EcuVendorProfileValidator,InMemoryVendorProfileProvider,EcuBinaryParser,Tool,VendorProfileMatcher,DtcTableBinaryParser,DtcBinaryDecoder,BinaryDtcPatcher,ChecksumCalculator,AtomicFileWriter}.cs`; `Client.WPF/ViewModels/DTCViewModel.cs`; `Views/DTC.xaml`; `Controls/DTCTable.xaml`; `Client.Domain/Models/ECU/*` |

## Color Legend

| Layer | Stroke | Fill |
| --- | --- | --- |
| Client / UI | `#1971c2` | `#d0ebff` |
| API / Router / Gateway | `#2f9e44` | `#d3f9d8` |
| Service / Core Logic | `#6741d9` | `#e5dbff` |
| Data / DB / Storage | `#e8590c` | `#ffe8cc` |
| External / Infra / Tests | `#495057` | `#f1f3f5` |
| Decision | `#c2255c` | `#ffdeeb` |

Verified against `main` @ `e3fd4e0`.
