# REModManager

Desktop Mod Manager for MT Framework Resident Evil games. Install, enable, disable and order DLL/ASI input mods by importing a binary, folder, `.zip`, or `.rescript` package.

Powered by [Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader) so multiple mods can run side by side.

Built on the .NET platform with Avalonia UI.

## Supported Games

All six PC Resident Evil games built on MT Framework are pre-configured out of the box:

- **Resident Evil 0 HD Remaster** (`re0hd.exe`)
- **Resident Evil 5** (`re5dx9.exe`)
- **Resident Evil 6** (`BH6.exe`)
- **Resident Evil HD Remaster** (`bhd.exe`)
- **Resident Evil Revelations** (`rerev.exe`)
- **Resident Evil Revelations 2** (`rerev2.exe`)

REModManager started with Resident Evil games, however, you can use it with any games you want, any way you want. Use **Folders → Add game...** to register custom games with automatic `X86`/`X64` architecture detection, selectable official Ultimate ASI Loader proxy DLL names, and optional Steam AppID detection. Built-in profiles and user-added games are separated by a divider in the game selector.

## Key Features

- **Assisted game preparation:** installs the bundled offline Win32 or x64 Ultimate ASI Loader, creates `scripts/`, and handles foreign proxy DLLs (adopt as chained proxy, back up and replace, or replace without backup).
- **Drag-and-drop import:** drop `.dll`, `.asi`, `.zip`, `.rescript`, or folders onto the main window.
- **Load order & filtering:** reorder plugins with `Alt+Up`/`Alt+Down`, filter the mod list by name, id, or description, and launch the game with a live `Running` indicator.
- **Built-in `.ini` editor:** edit boolean, numeric, and text settings inline with filtering, numeric validation, comment preservation, and **Open externally**.
- **Mod sets & portability:** save, apply, update, and delete named load orders (including built-in `Vanilla`), and export/import sets as `.json`.
- **Previews & inspector:** pointer-positioned hover preview tooltips, PNG screenshot carousel in mod details, and a standalone `.rescript` inspector window when opening `.rescript` files directly.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/) to build from source code.

## Where things go

- **Manager data:** `%LOCALAPPDATA%\REModManager`
- **Enabled mods:** `<game>\scripts\NNN-<mod>\` (the numeric prefix defines the load order)

## Platform support

- **Windows:** Officially supported and tested.
- **Linux / Proton / Wine:** Experimental. Compiles on .NET, but runtime behavior under Proton and Wine has not been verified.

Design notes and specifications are in [`.brain/`](.brain/00_MOC.md).

## `.rescript` packages

A `.rescript` package is a ZIP archive with a `rescript.yaml` manifest at its root. It distributes a plugin mod together with its metadata, preview image, gallery screenshots, and `.ini` configuration.

### Expected structure

```text
MyMod/
├── rescript.yaml    # required manifest
├── dinput8.dll      # single .dll file or .asi plugin
├── preview.png      # optional preview image
├── screenshot.png   # optional extra PNG images
├── mod.ini          # optional configuration file
```

### `rescript.yaml`

```yaml
Name: MyMod
Version: 1.0.0
Description: Something that your mod does
Game: resident-evil-6     # optional target game profile id
Executable: BH6.exe       # optional target game executable
PreviewImage: preview.png
Config: mod.ini
ConfigTarget: plugin      # plugin or root
```

- **Name:** Required. Plugin binary is deployed as `<Name>.asi`.
- **Version:** Required. Used to detect upgrades and downgrades on import.
- **Description:** Optional. Displayed in mod details and searchable in the mod filter.
- **Game:** Optional. Profile id used to warn if the package targets a different game.
- **Executable:** Optional. Executable name used to verify game compatibility on import.
- **PreviewImage:** Optional. Relative PNG path displayed on hover and first in the mod details gallery.
- **Config:** Optional. Relative `.ini` path enabling the built-in editor (booleans, numbers, and text).
- **ConfigTarget:** Optional. `plugin` (default, deployed in `scripts\NNN-<mod>\`) or `root` (deployed in the game's root folder).

### `rescript` CLI

Creates, validates, packs, and inspects `.rescript` packages, and manages game installations and mods headlessly.

### Commands

If you installed a release of REModManager and checked the option to add `rescript` to `PATH`, you can invoke it directly from your terminal:

```powershell
# Create a rescript.yaml manifest (defaults to the current directory)
rescript init [<dir>] [--name <name>] [--version <ver>] [--description <text>] [--game <id>] [--executable <exe>] [--preview-image <png>] [--config <ini>] [--config-target plugin|root] [-f|--force]

# Validate folder structure
rescript validate [<dir>]

# Pack a folder into <Name>-<Version>.rescript (optionally binding game metadata)
rescript pack [<dir>] [-o|--output <file>] [--bind-game <id>] [-f|--force]

# Inspect metadata inside an existing .rescript package
rescript inspect <file.rescript>

# Prepare a game directory (installs Ultimate ASI Loader and creates scripts/)
rescript prepare-directory [<dir>] [--binEntryName <dll>] [--game <id>] [--exe <exe>] [--foreign adopt|replace|replace-no-backup] [--data-dir <dir>]

# Import and enable a mod (.dll, .asi, .rescript, .zip, or folder)
rescript add-element <path> [--game-dir <dir>] [--game <id>] [--name <name>] [--disabled] [-f|--force] [--data-dir <dir>]

# Remove a mod by scripts/ path, hooked DLL path, or plugin name (scripts/ plugins only)
rescript remove-element <path-or-name> [--game-dir <dir>] [--game <id>] [--data-dir <dir>]

# List mods for a game, or registered game profiles (text or JSON)
rescript list [<dir>] [--game-dir <dir>] [--game <id>] [--json] [--data-dir <dir>]
```

State-changing commands (`prepare-directory`, `add-element`, `remove-element`) check `instance.lock` so they do not conflict with an open desktop window. Packaging commands (`init`, `validate`, `pack`, `inspect`) and `list` are not blocked by the lock.

## License

This project is licensed under the [MIT License](LICENSE). See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for bundled dependencies and attributions.
