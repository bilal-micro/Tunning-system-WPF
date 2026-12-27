# Flow Diagrams — Tunning-system-WPF

All files are **Excalidraw v2 JSON** (`.excalidraw`). Open them at [excalidraw.com](https://excalidraw.com) (File → Open) or with the [VS Code Excalidraw extension](https://marketplace.visualstudio.com/items?itemName=pomdtr.excalidraw-editor).

## Index

| File | Purpose | Depicted source files / symbols |
| --- | --- | --- |
| [`01_system_architecture.excalidraw`](01_system_architecture.excalidraw) | 5-project solution topology: active `net48` WPF shell vs. scaffolded unlinked `net6.0` libraries, plus missing `ProjectReference`s | `Client.sln`; `Client.WPF/Client.WPF.csproj`; `Client.{Domain,API,DTC,Solutions}/*.csproj`; stub classes |
| [`02_core_navigation_lifecycle.excalidraw`](02_core_navigation_lifecycle.excalidraw) | End-to-end MVVM navigation lifecycle from button click to `DataTemplate` render, with `ViewType` decision diamond (`Handled` vs. `No-op`) | `Controls/NavigationBar.xaml`; `Commands/UpdateCurrentViewModelCommand.cs::Execute`; `state/Navigator/Navigator.cs::_CurrentViewModel`, `ViewType`; `ViewModels/*.cs::GetInstance`; `App.xaml` `DataTemplate`s |
| [`03_exception_and_state_flow.excalidraw`](03_exception_and_state_flow.excalidraw) | Dual-channel exception handling (`DispatcherUnhandledException` + `AppDomain.UnhandledException` → `HandleException`), singleton ViewModel cache, and `INotifyPropertyChanged` binding loop | `Client.WPF/App.xaml.cs::OnStartup`, `Current_DispatcherUnhandledException`, `CurrentDomain_UnhandledException`, `HandleException`; `Models/ObservableObject.cs::OnPropertyChanged`; singleton ViewModels |

## Color Legend

| Layer | Stroke | Fill |
| --- | --- | --- |
| Client / UI | `#1971c2` | `#d0ebff` |
| API / Router / Gateway | `#2f9e44` | `#d3f9d8` |
| Service / Core Logic | `#6741d9` | `#e5dbff` |
| Data / DB / Storage | `#e8590c` | `#ffe8cc` |
| External / Infra / Scaffolded | `#495057` | `#f1f3f5` |
| Decision | `#c2255c` | `#ffdeeb` |

Verified against `main` @ `bbf46e3`.
