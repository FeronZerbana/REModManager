---
tags: [plan, roadmap]
updated: 2026-12-30
---

# Roadmap

## Done (through `v0.5.0-alpha.1`)

- Phase 1: game profiles, Ultimate ASI Loader management (bundled offline + GitHub download),
  mod library, transactional deployment with numbered folders, conflict rules and desktop UI.
- Phase 2: named mod sets with built-in Vanilla and `remod.json` hook manifest.
- `.rescript` package format, `REModManager.Rescript` library, `rescript` CLI (`init`, `validate`,
  `pack`, `inspect`, `prepare-directory`, `add-element`, `remove-element`, `list`), and standalone
  `RescriptInspectorWindow` with unsaved-changes prompt.
- Optional `Game`/`Executable` signatures, custom game profile management (`AddGameWindow`),
  search/filter in `MainWindow` and `ConfigWindow`, live `Running` indicator on `Launch`.
- `MinVer` versioning, GitHub Actions release workflow, Inno Setup installer, Linux `install.sh`,
  MIT `LICENSE` and `THIRD-PARTY-NOTICES.md`.

## Target: `v1.0.0` (DLL/ASI and `.rescript` release)

See the checklist in [v1.0 tasks](../02_tasks/v1-0-tasks.md).

### In scope for 1.0

- **Rock-solid DLL/ASI and `.rescript` workflow** (no `.arc` asset modding yet).
- **Windows officially supported**; Linux / Proton / Wine remains experimental.
- **Expanded `ConfigWindow` (`.ini` editor):** edit booleans, numbers and strings inline while
  keeping comments/unknown syntax intact and preserving **Open externally**.
- **Mod set export / import (JSON):** export and import saved load orders for backup and sharing.
- **In-game validation checklist:** verify full flows in Resident Evil 6 and Resident Evil
  Revelations 2 (loader prep, foreign DLL handling, multi-mod load order, upgrade/downgrade,
  `.ini` editing, `Launch` / `Running` detection).
- **Documentation polish:** update `README.md` and write a concise `.rescript` authoring guide.

### Explicitly deferred past 1.0

- **`.arc` / `nativePC` asset mods (Phase 3 → v2.0):** `modinfo.ini`, previews, vanilla `.arc`
  backup/restore, file conflict detection and coexistence with Fluffy Mod Manager.
- **`.7z` and `.rar` import:** keep `.dll`, `.asi`, `.zip`, `.rescript` and folders for 1.0.
- **Code signing / SmartScreen and auto-updater:** keep Inno Setup / manual ZIP distribution as-is.
- **Verified Linux / Proton / Wine support.**
