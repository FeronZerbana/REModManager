---
tags: [spec, architecture]
updated: 2026-12-28
---

# Architecture

```
REModManager.App  ->  REModManager.Infrastructure  ->  REModManager.Rescript  ->  REModManager.Core
REModManager.Cli   ->  REModManager.Infrastructure  ->  REModManager.Rescript  ->  REModManager.Core
```

| Project | Contains | Must not contain |
|---|---|---|
| Core | models, deployment planner, layout, INI boolean parser, conflict rules, path validation | disk, network, UI |
| Rescript | `rescript.yaml` serialization (`YamlDotNet`), package validation, pack and extract | UI, deployment state |
| Cli | `rescript` command-line tool (`init`, `validate`, `pack`, `inspect`) | UI, deployment state |
| Infrastructure | files, JSON, Steam, PE reading, loader download, `ModManager` | UI |
| App | Avalonia views, view models, dialogs, theme, composition root | file rules |

## Main types

| Type | Responsibility |
|---|---|
| `GameProfile` | What a supported game looks like |
| `ModLibrary` | The manager's copy of every mod |
| `ModSets` | Rules of named sets: arrange, match, name |
| `HookManifest` | Contents of `remod.json` |
| `DeploymentLayout` | Library file to game path |
| `DeploymentPlanner` | Pure diff from deployed to desired state |
| `DeploymentExecutor` | Applies a plan as one transaction |
| `ModManager` | The only entry point that changes a game's mods |
| `OverviewBuilder` | Read-only data for the window |
| `ConflictAnalyzer` | Independent rules |
| `LoaderService` | Loader state and installation |

## Flow of a change

1. `ModManager` loads the stored state and builds the desired state.
2. `GameFolder.Snapshot` hashes the files involved.
3. `DeploymentPlanner` produces file operations.
4. `DeploymentExecutor` applies them and saves the new state inside the same transaction.
5. `OverviewBuilder` reads everything again for the window.
