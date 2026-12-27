# Pre-Publish Audit — Tunning-system-WPF

Audited at pre-rewrite `main` @ `bbf46e3` (clean working tree, 270 tracked files, 7 commits). SHAs below refer to the pre-rewrite history.
This report was originally **read-only**; remediation status on 2026-12-27 is recorded below.

> ### Remediation status (2026-12-27)
> - The 4 MiB firmware dump `vag_bosch_edc17c74_...bin` was removed from the working tree, tracked files, and **all git history** via `git filter-repo`.
> - `.gitignore` was added and all **197** tracked build/IDE/NuGet artifacts were untracked (the prior `196` subtotal omitted `Client.WPF/.vs/`).
> - `.vs/`, `Client.WPF/.vs/`, `*/obj/`, `*/bin/`, `packages/`, and `Client.WPF/Client.WPF.csproj.user` were also purged from history, eliminating personal-path leaks; repo pack size dropped from ~21.6 MiB to ~133 KiB.
> - `Client.WPF/packages.config` remains tracked for NuGet restore. History force-push remains a manual step (`git push --force-with-lease origin main`).
> - Subsequent feature commits (`a86bc42` → `e3fd4e0`) multi-targeted the libraries `net48;net6.0`, referenced them from `Client.WPF`, wired the DTC Viewer, added the profile/XML/patcher engine, `Client.Tests`, and CI. Section 6 below records the original pre-rewrite observations for historical reference.

---

## Summary

| Severity | Finding | Action |
| --- | --- | --- |
| High | 4.0 MiB ECU firmware binary committed at repo root | Remove from tree **and** history |
| High | Personal username `Belal` path and local drive paths in tracked files | Purge tracked `obj/` / `.vs/` and rewrite if desired |
| Medium | Missing `.gitignore`; 197 build/IDE artifacts tracked (`.vs`, `obj`, `bin`, `packages`) | Add `.gitignore`, untrack artifacts |
| Low | Brand/placeholder strings and unverified asset licensing | Confirm ownership / clean up in future code commit |
| Clean | No secrets, API keys, private IPs, or env var reads found | None |

---

## 1. High — 4.0 MiB ECU Firmware Binary at Repository Root

- **File:** `vag_bosch_edc17c74_bench_intflash_41c80809cae3b17c170c002011000000_20231001174147.bin`
- **Size:** 4,194,304 bytes (exactly 4 MiB) — VAG Bosch EDC17C74 bench internal flash dump.
- **Risk:** OEM firmware is likely proprietary/restricted IP and licensing for redistribution is uncertain; a 4 MiB binary also bloats clones.
- **Manual remediation:**
  ```bash
  git rm --cached "vag_bosch_edc17c74_bench_intflash_41c80809cae3b17c170c002011000000_20231001174147.bin"
  echo "*.bin" >> .gitignore
  git commit -m "chore: remove proprietary firmware dump"
  ```
  Because it already exists in history, use `git filter-repo --path "vag_bosch_edc17c74_bench_intflash_41c80809cae3b17c170c002011000000_20231001174147.bin" --invert-paths` (or BFG) followed by a force-push to fully erase it. Coordinate with any forks/clones.

---

## 2. High — Personal Username & Local Machine Paths

Verified via `git grep`:

- `C:\Users\Belal\` appears in **10 tracked files** (4 text NuGet props files + 6 binary/cache files).
  - Text occurrences: `Client.{API,DTC,Domain,Solutions}/obj/*.csproj.nuget.g.props` at lines **8 and 13** each (4 files × 2 lines = 8 lines).
  - Binary occurrences: `.vs/Client/v17/.suo`, `.vs/ProjectEvaluation/client.metadata.v7.bin`, plus `Client.{API,DTC,Domain,Solutions}/obj/Debug/net6.0/*.assets.cache` (6 files).
- `D:\GitHub\Tunning-system-WPF\` appears in **28 tracked files** (88 occurrences) under `.vs/`, `*/obj/`, and `*/bin/`.
- Legacy path `D:\GitHub\Tunning-system\Client\...` appears in `Client.WPF/obj/Debug/Client.WPF.csproj.FileListAbsolute.txt` lines 1–16.
- The path strings come from generated NuGet props and binaries — they are **not** secrets, just noise and personal-path leakage.

**Manual remediation:** after removing tracked build artifacts (Section 3), regenerate with `git add -A` and commit. If your GitHub username is public and the path leak is acceptable, no history rewrite is required; otherwise rewrite history for `.vs/`, `*/obj/`, `*/bin/`.

---

## 3. Medium — Missing `.gitignore` & 197 Tracked Build/IDE Artifacts

No `.gitignore` exists at repo root. Current tracked breakdown (270 files):

| Category | Tracked files |
| --- | --- |
| `.vs/` | 11 |
| `*/obj/*` | 109 |
| `*/bin/*` | 14 (contains `Client.WPF.exe`, `.pdb`, `.dll`) |
| `packages/` (committed NuGet restore folder) | 61 |
| `Client.WPF/Client.WPF.csproj.user` | 1 |
| `Client.WPF/.vs/` | 1 |
| **Subtotal avoidable** | **197** (sum of rows; some overlap with path-leak count above) |

**Manual remediation — suggested root `.gitignore`:**
```gitignore
# Visual Studio / .NET
.vs/
bin/
obj/
*.user
*.suo
*.userosscache
*.sln.docstates

# NuGet (restore via packages.config)
packages/
*.nupkg

# Firmware / binary dumps
*.bin
```

Then (only after confirming nothing needed):
```bash
git rm -r --cached .vs "Client.API/obj" "Client.Domain/obj" "Client.DTC/obj" "Client.Solutions/obj" "Client.WPF/obj" "Client.WPF/bin" "Client.Solutions/bin" packages "Client.WPF/Client.WPF.csproj.user" Client.WPF/.vs
git add .gitignore
git commit -m "chore: stop tracking build artifacts and add .gitignore"
```
> Note: `packages/` holds the pinned NuGet dependencies (MaterialDesignThemes 4.9.0 etc.) referenced by `Client.WPF.csproj` HintPaths; restoring via Visual Studio NuGet restore will recreate it.

---

## 4. Low — Brand, Placeholder Strings & Asset Licensing

- **Brand text:** `File Express` at `Client.WPF/Controls/NavigationBar.xaml:30` (repo name/README say "Tunning-system-WPF").
- **Placeholder data:** `125545454554` (hardware/software IDs), `MAP PACK PLS`, `ORIGINAUN` at `Client.WPF/Controls/SideTab.xaml:51-57`.
- **Copyright:** `Copyright ©  2024` at `Client.WPF/Properties/AssemblyInfo.cs:15`.
- **Assets to confirm redistribution rights:** `logo.jpg` (root), `Client.WPF/assets/logo.png`, `logo.ico`, `logo.jpg`, plus 17 icon PNGs (`16-hex.png`, `16-hilo.png`, `2d-view.png`, `32-hex.png`, `32-hilo.png`, `3d-view.png`, `8-hex.png`, `8-hilo.png`, `about.png`, `dtc.png`, `exite.png`, `hex-view.png`, `map-view.png`, `new.png`, `search.png`, `setting.png`, `website.png`).
- **No action required for publishing docs/showcase**, but confirm you own or can license these images before making the repo public.

---

## 5. Clean — Secrets / Keys / Private IPs / Env Vars

- No API keys, tokens, passwords, private IPs, or connection strings found in tracked source (`*.cs`, `*.xaml`, `*.config`, `*.json`, `*.csproj`).
- Zero environment-variable reads: no `GetEnvironmentVariable`, `ConfigurationManager`, or populated `Settings.settings` entries. `Client.WPF/Properties/Settings.settings` declares an empty `<Settings />`.
- Only URLs present are XML schema URLs and MSBuild's `http://go.microsoft.com/fwlink/?LinkID=322105` at `Client.WPF/Client.WPF.csproj:205`.
- Therefore **no `.env.example` was created** (inventing variables would be misleading).

---

## 6. Code Hygiene Observations (historical, pre-rewrite `bbf46e3`)

- Typo identifiers: `UpadteCurrentViewModelCommand`, `UpadteCurrentViwModelCommand` (`INavigator.cs`), `solutionsViewModel` (lowercase class), `exite.png`.
- Target framework split: `Client.WPF` is `net48` (`TargetFrameworkVersion v4.8`) while the four libraries are SDK-style `net6.0`; `Client.WPF.csproj` has **no `<ProjectReference>`** to any of them, so they do not link/compile into the app.
- `Client.Solutions/Services/Tool.cs` declares `namespace Client.DTC.Services` (copy-paste mismatch).
- `Client.WPF/Controls/SideTab.xaml:55` uses `Grid.Row="10"` in a 7-row grid (`Grid.RowDefinitions` rows 0–6), so the element falls into the last defined row instead of a dedicated row.
- `DTCViewModel`, `LoginViewModel`, `solutionsViewModel` use lazy `GetInstance()` singletons; `ViewModelBase` is an empty class (does not derive from `ObservableObject`).
- `MainWindow.xaml` currently mounts only `SideTab` in column 0 and leaves column 1 empty; `NavigationBar` and the `ContentControl` host were present in earlier commit `064fb2c` but are not mounted at HEAD.
- Windows-only WPF (`net48`) project: does not build on Linux/macOS; use Visual Studio 2022 or MSBuild on Windows.
