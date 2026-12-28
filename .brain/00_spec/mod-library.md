---
tags: [spec, library]
updated: 2026-12-28
---

# Mod library

## Data folder

`%LOCALAPPDATA%\REModManager\`, or the folder given with `--data-dir`.

```
settings.json            selected game, game paths, latest loader version seen
profiles/                extra game profiles
library/<game>/<mod>/    mod.json and files/
state/<game>.json        load order, enabled mods, sets, deployed files with hashes
backups/<game>/          replaced loader DLLs and hand-modified binaries
downloads/               loader archives
logs/manager.log         what the manager did
instance.lock            only one window at a time
```

## Import

Accepted: a `.rescript` package, `.asi` or `.dll` file (with a sibling `.ini` of the same name), a folder, or a `.zip`.

See [.rescript packages](rescript-package.md) for `rescript.yaml` manifests, versioned upgrades/downgrades,
preview images and `ConfigTarget` rules.

Dragging a `.dll` file onto the main window prompts for a plugin base name, saves the entry file as
`<name>.asi` in the library (stripping a trailing `.asi` or `.dll` if typed and rejecting invalid
file names), deploys it to the game's plugin folder as enabled (or disabled if the game is not
prepared and the user declines), and refreshes the list.

The plugin is chosen as follows:

1. Copies of the loader itself are ignored.
2. Every `.asi` is a candidate; without any, every `.dll`.
3. Among several DLLs, the one named like the proxy DLL wins.
4. More than one candidate is an error.

Everything in the plugin's folder and below travels with it, except the
[hook manifest](hook-manifest.md) next to the plugin, which is read and left out. The plugin must match the game's
architecture. Archives are limited to 2000 entries and 1 GB, and no entry may leave its folder.

## mod.json

| Field | Meaning |
|---|---|
| `id`, `name`, `version` | `version` comes from the binary's version resource |
| `mode` | `Plugin` or `ChainedProxy` |
| `entryFile` | the plugin, with its original name |
| `companionFiles` | `.ini` and `.log` names relative to the game folder |
| `declaredHooks` | optional, see [Hook manifest](hook-manifest.md) and [Conflicts](conflicts.md) |

Companion files are found by scanning the plugin for names ending in `.ini` or `.log`, and can be
added with "Link another file". They are shown when they exist and are never moved or removed.

## Adoption

Plugins found in the game folder that the manager did not deploy are listed as unmanaged. "Adopt"
copies the plugin and its same-named `.ini` into the library and redeploys it in a numbered folder.
Other files of a plugin that lives in its own sub folder are not moved.
