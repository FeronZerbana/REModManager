# REModManager

Desktop Mod Manager for MTFramework Resident Evil Games. Install, enable, disable and order dll input based mods by importing a dll file and renaming it, or by importing `.rescript` package.

Powered by [Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader) so multiple mods can run side by side.

Built on the .NET platform.

## Supported Games

- **Resident Evil 6**
- **Resident Evil Revelations 2**

Development still going, so support for more games should arrive at some point.

## Requirements
[.NET 10](https://dotnet.microsoft.com/) to build from source code.

## Where things go

- **Manager data:** `%LOCALAPPDATA%\REModManager`
- **Enabled mods:** `<game>\scripts\NNN-<mod>\` (the numeric prefix defines the load order)

## Platform support

- **Windows:** Developed and tested.
- **Linux / Proton / Wine:** Compiles on .NET, but runtime behavior under Proton and Wine has not been tested.

Design notes and specifications are in [`.brain/`](.brain/00_MOC.md).

## `.rescript` packages

A `.rescript` package is a ZIP archive with a `rescript.yaml` manifest at its root. It allows distributing a plugin mod together with its metadata, preview image, gallery screenshots, and `.ini` configurations.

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
PreviewImage: preview.png
Config: mod.ini
ConfigTarget: plugin    # plugin or root
```

- **Name**: Required Field. Plugin binary is deployed as `<Name>.asi`
- **Version**: Required Field. Version string is used to detect upgrades and downgrades.
- **Description**: Optional field. Displayed in mod details
- **PreviewImage**: Optional field path. Displayed in mod details
- **Config**: Optional field path. Enables built-in boolean editor in mod details.
- **ConfigTarget**: Optional field. Can be `plugin`, which is default, a plugin mod is deployed on scripts folder. This can also be `root`. A root mod is deployed to game's root folder

### rescript CLI

Creates, validates, packs, and inspects `.rescript` packages, and manages game installations and mods headlessly.

### Commands

If you installed a release of REModManager, and checked include rescript to PATH, so you can access it by calling `rescript` on terminal.

```powershell
# Create a rescript.yaml manifest (defaults to the current directory)
rescript init [<dir>] [--name <name>] [--version <ver>] [--description <text>] [--preview-image <png>] [--config <ini>] [--config-target plugin|root] [-f|--force]

# Validate folder structure.
rescript validate [<dir>]

# Pack a folder into <Name>-<Version>.rescript (next to the source folder by default)
rescript pack [<dir>] [-o|--output <file>] [-f|--force]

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
