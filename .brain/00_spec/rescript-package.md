---
tags: [spec, rescript]
updated: 2026-12-28
---

# .rescript packages

A `.rescript` file is a ZIP archive packaged with a `rescript.yaml` manifest at its root. Reading,
validating, packing and extracting `.rescript` archives live in the standalone `REModManager.Rescript`
class library so both the desktop app and a future CLI share the same package rules.

## rescript.yaml

```yaml
Name: GoreMod
Version: 1.2.0
Description: Restores gore scenes and configurable deaths.
PreviewImage: assets/preview.png
Config: re6_gore_deaths.ini
ConfigTarget: root
```

| Field | Rule |
|---|---|
| `Name` | required; normalized plugin base name, deployed as `<Name>.asi` |
| `Version` | required; compared numerically for upgrade, downgrade, or reinstall detection |
| `Description` | optional text shown in the mod details panel |
| `Game` | optional target game profile id (e.g. `resident-evil-6`) |
| `Executable` | optional target executable file name (e.g. `BH6.exe`) |
| `PreviewImage` | optional relative path to a `.png` shown on hover over the mod list |
| `Config` | optional relative path to a `.ini` file |
| `ConfigTarget` | optional: `plugin` (default, inside `scripts/NNN-id/`) or `root` (game folder) |

If neither `Game` nor `Executable` is set, importing warns that the mod has no executable signature.
If either disagrees with the selected game, importing shows a mismatch warning with a red
**Import anyway** button (and the CLI refuses unless `--force` is passed).

All `.png` images inside the package are stored under `library/<game>/<mod>/images/` (never deployed
to the game) and displayed in the details panel carousel, with `PreviewImage` listed first.

When creating `rescript.yaml`, all fields are emitted; unfilled optional fields are written as empty strings.

The package must contain one `.asi` or `.dll` plugin (excluding bundled copies of Ultimate ASI Loader)
and must not contain `nativePC` asset folders. A sibling `remod.json` is imported into `declaredHooks`.

## Upgrades, downgrades and reinstalls

When importing a `.rescript` whose `Name` matches an existing mod in the library:

- Higher version asks to update; lower version warns and asks to downgrade; equal version asks to reinstall.
- Enabled state, load order position, and user-edited `.ini` values are preserved. New keys from the
  incoming `.ini` are merged into the user's configuration.

## Boolean configuration editor

Any mod with a `.ini` file exposes an **Edit** button next to **Open** in the details panel.
`ConfigWindow` lists strict boolean (`true`/`false`) keys grouped by `[Section]` as check boxes and
updates only changed boolean lines on save, preserving comments, order and all other settings.

## CLI tool (`REModManager.Cli`)

The `rescript` CLI wraps `REModManager.Rescript` and `REModManager.Infrastructure` (without Avalonia)
so both users and AI agents can package mods and manage game installations headlessly:

```
rescript init [<dir>] [--name <name>] [--version <ver>] [--description <text>] [--preview-image <png>] [--config <ini>] [--config-target plugin|root] [-f|--force]
rescript validate [<dir>]
rescript pack [<dir>] [-o|--output <file>] [-f|--force]
rescript inspect <file.rescript>
rescript prepare-directory [<dir>] [--binEntryName <dll>] [--game <id>] [--exe <exe>] [--foreign adopt|replace|replace-no-backup] [--data-dir <dir>]
rescript add-element <path> [--game-dir <dir>] [--game <id>] [--name <name>] [--disabled] [-f|--force] [--data-dir <dir>]
rescript remove-element <path-or-name> [--game-dir <dir>] [--game <id>] [--data-dir <dir>]
rescript list [<dir>] [--game-dir <dir>] [--game <id>] [--json] [--data-dir <dir>]
```

State-changing game commands (`prepare-directory`, `add-element`, `remove-element`) acquire
`instance.lock` so they do not race with an open desktop window. Packaging commands (`init`,
`validate`, `pack`, `inspect`) and `list` are unaffected by the lock.

When `-o` is omitted, `pack` writes `<Name>-<Version>.rescript` next to the source directory.
`remove-element` accepts a path inside `scripts/` (or `plugins/`), a hooked DLL path, or a plugin
name (name-based removal only applies to plugins inside `scripts/`/`plugins/`, never chained proxies).
Exit codes: `0` success, `1` validation or I/O error, `2` usage error.

## Standalone inspector window

Passing a `.rescript` file path on startup launches `RescriptInspectorWindow` independently
without acquiring the main manager instance lock:

```
REModManager <path-to-file.rescript>
```

The inspector extracts the `.rescript` archive into a temporary working directory so the user can
pick existing `.png` / `.ini` files from inside the package, add external files (or open the
working folder directly), and edit all `rescript.yaml` fields (`Name`, `Version`, `Description`,
`PreviewImage`, `Config`, `ConfigTarget`). Saving validates and repacks directly via
`RescriptPackage.Pack`, replaces the original `.rescript` atomically, and deletes the temporary
working directory (also cleaned up when the window closes). The Windows Inno Setup installer and
Linux `install.sh` associate `.rescript` files with `REModManager`.
