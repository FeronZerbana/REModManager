---
tags: [context, changelog]
updated: 2026-12-30
---

# Changelog

## Unreleased

## 1.0.0 - 2026-12-30

- Updated `README.md` for `v1.0.0` (all six MT Framework Resident Evil profiles, custom game
  support note, key features, `.rescript` fields and CLI reference).
- Built-in profiles for the remaining PC Resident Evil MT Framework titles: Resident Evil 5
  (`re5dx9.exe`, `21690`), Resident Evil Revelations (`rerev.exe`, `222480`), Resident Evil HD
  Remaster (`bhd.exe`, `304240`), and Resident Evil 0 HD Remaster (`re0hd.exe`, `339340`).
- Divider in the game selector dropdown separating built-in profiles from user-added games.
- Expanded `ConfigWindow` (via `IniDocument`) to edit numeric and text `.ini` settings alongside
  booleans, validating finite numbers and preserving comments, line endings and inline notes.
- Mod set JSON export and import (**Manage sets → Export selected set... / Import set...**) with
  schema validation, cross-game confirmation and overwrite prompt.

## 0.5.0-alpha.1 - 2026-12-30

- Built-in profile for Resident Evil Revelations 2 (`rerev2.exe`, X86, Steam AppID `287290`).
- Bundled Win32 and x64 Ultimate ASI Loader archives for offline game preparation.
- Assisted "Prepare game..." bar and workflow, including `scripts/` creation, three-way `ForeignDll`
  handling (adopt as chained proxy, back up and replace, cancel), and confirmation before enabling
  mods or applying a non-Vanilla set on an unprepared game.
- Drag-and-drop `.dll` import on the main window: prompts for a plugin name, stores and deploys it
  as `<name>.asi` in the plugin folder, and refreshes the mod list.
- `REModManager.Rescript` class library and `.rescript` package support (`rescript.yaml`, upgrade/downgrade
  preservation, preview PNG in details, `ConfigTarget: root | plugin`, and `ConfigWindow` boolean INI editor).
- `REModManager.Cli` (`rescript` executable) with `init`, `validate`, `pack`, and `inspect` commands.
- `MinVer` (`8.0.0`) automatic Git-based versioning across all projects.
- GitHub Actions release workflow (`.github/workflows/release.yml`), Windows Inno Setup installer
  (`installer/REModManager.iss`), and Linux `install.sh` (`installer/linux/install.sh`).
- Standalone `RescriptInspectorWindow` opened by passing a `.rescript` path on startup, with live
  manifest editing, `.png`/`.ini` file pickers opening in the package directory, atomic archive
  updates (`RescriptPackage.Update`), and `.rescript` file associations in the installers.
- Red "Replace without backup" option when preparing a game with a foreign proxy DLL (GUI and
  `--foreign replace-no-backup` in CLI).
- CLI `list` command (text and `--json`) and `instance.lock` checks on state-changing CLI commands
  without blocking packaging commands.
- Optional `Game` and `Executable` signature fields in `rescript.yaml` and `mod.json`, with
  unsigned warning, red mismatch confirmation (`Import anyway`), `ConflictAnalyzer` warning,
  inspector dropdown/input, and CLI `init --game/--executable` + `pack --bind-game`.
- **Folders → Add game... / Edit game... / Remove game...** (`AddGameWindow`) to manage custom
  game profiles from the UI with automatic PE architecture detection, optional `SteamAppId`, and
  an official Ultimate ASI Loader `ProxyDll` dropdown.
- `RescriptInspectorWindow` unsaved-changes confirmation on close and **Browse...** picker for
  `Executable`.
- `Launch` now detects if the game is already running via `GameProcessProbe.IsRunning`.
- Filter boxes in `ConfigWindow` (`Filter settings...`) and the main window mod list
  (`Filter mods...`, matching name, id or description without altering load order).
- Live `Running` indicator on the `Launch` button (polls every 2 seconds while the main window is
  open and disables the button while the selected game process is running).
- Fixed `DeploymentExecutor.RemoveEmptyFolders` path normalization for forward-slash game paths.
- Root `Icon.ico` applied to the executable and all application windows.

Phase 2: named mod sets with a built-in Vanilla, switched in one transaction, and the `remod.json`
hook manifest.

## 0.1.0 - 2026-12-28

First implementation of Phase 1: profiles, loader management, mod library, transactional
deployment with load order, conflict rules and the desktop interface.

- Confirmed in game: an adopted plugin loads from its numbered folder.
- The log viewer explains a log that the game holds without sharing.
