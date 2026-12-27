# UI TODO Plan — README Overhaul with Technical Data & Branded SVG Showcase

## Initiating user prompt
"the readme is suck must contain good data and svg also" → followed by execution handoff ("Act") of the verified README + SVG upgrade plan against `main` @ `3ba3d59`.

## Open Questions & Confirmed Decisions
- Use vector blueprint `app-shell-mockup.svg` (clearly labeled as a vector representation, not a live Windows screenshot).
- Refresh `docs/assets/flow-simulation.svg` in place (keep existing path stable).
- Use dark-card branded SVGs matching the real WPF palette (`#0C0C34`, `#242627`, `#484D4F`, `#2D3033`, `#3F4448`, `#ECB159`, `#F3F4F6`, `#AEB5BC`) so they read cleanly on both GitHub Light and Dark themes.
- No backend/C#/XAML/csproj/solution/CI edits. Documentation + SVG assets only.

## Route Inventory & Motion Tier
- Documentation surface: `README.md` + `docs/assets/*.svg` embedded via Markdown/HTML `<img>`.
- Tier A (showcase): `hero-banner.svg`, `architecture-overview.svg`, `dtc-pipeline.svg`, `app-shell-mockup.svg`, refreshed `flow-simulation.svg` — subtle CSS/SMIL flow accents, all disabled under `prefers-reduced-motion: reduce`.

## Target Personas & Responsive Matrix
- Automotive tuner / calibration technician evaluating capabilities, and .NET/WPF engineer evaluating architecture, safety limits, tests, and build steps.
- SVGs use fixed `viewBox`/`width`/`height`, generous internal padding, and GitHub-friendly `<img>` embedding; README tables wrap/scannably collapse on mobile via `<details>`.

## Image & Media Asset Plan
| Slot | Asset |
| --- | --- |
| README hero | New `docs/assets/hero-banner.svg` |
| Solution topology | New `docs/assets/architecture-overview.svg` |
| DTC pipeline | New `docs/assets/dtc-pipeline.svg` |
| UI preview | New `docs/assets/app-shell-mockup.svg` |
| Runtime flow | Refresh `docs/assets/flow-simulation.svg` |

## UI / UX & Frontend Spec
- Unified dark-card visual system, accessible `<title>`/`<desc>`, zero external fonts/images/scripts, no `<foreignObject>`.
- README ordered as: Hero + badges + jump links → Scope alert → UI preview + 9-value `ViewType` readiness matrix → Architecture SVG + project table → DTC pipeline SVG + refreshed MVVM simulation → Capability matrices (DTC decoding, checksums, fail-closed limits) → Quick Start → XML/C# examples → Test suite breakdown → Known placeholders → Repository layout + docs links.

## Tasks
- [x] Create `Plans/UI/2026-12-27_21_24_README_VISUALS_TODO_PLAN.md`
- [x] Create `docs/assets/hero-banner.svg`
- [x] Create `docs/assets/architecture-overview.svg`
- [x] Create `docs/assets/dtc-pipeline.svg`
- [x] Create `docs/assets/app-shell-mockup.svg`
- [x] Rewrite `docs/assets/flow-simulation.svg` with accurate post-rewrite flow
- [x] Rewrite `README.md` with embedded SVGs, matrices, examples, and verified links
- [x] Validate SVG XML/forbidden elements, unresolved README links, factual counts, and `gitter.git_diff` scope
- [x] Run `searcher.remap_files` on changed docs/assets files
