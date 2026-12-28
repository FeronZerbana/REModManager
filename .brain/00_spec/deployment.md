---
tags: [spec, deployment]
updated: 2026-12-28
---

# Deployment

## Layout

```
<game>/dinput8.dll                    Ultimate ASI Loader
<game>/scripts/001-first-mod/...      plugin mods, in load order
<game>/scripts/002-second-mod/...
<game>/dinput8Hooked.dll              the one chained mod, if any
```

- The plugin keeps its base name, so `<module name>.ini` lookups still work. A `.dll` becomes `.asi`.
- The number is the position in the whole list, so disabling a mod does not renumber the others.
- Reordering renames folders, keeping files the mod created in them.
- At most 999 mods per game.

## Removing files

| Deployed file | On disable or remove |
|---|---|
| unchanged | deleted |
| edited or created, not a binary | moved into the library, restored on the next enable |
| binary that no longer matches | moved to `backups/` |

## Transaction

Replaced and removed files are first moved to a staging folder. A failure replays the operations
backwards. The new state is saved inside the transaction.

## Refusals

- The game is running.
- Two mods need the same target file.
- A target file exists that the manager did not install.
- The target is under `nativePC`.
- The stored game folder changed while the previous one still has mods enabled.
