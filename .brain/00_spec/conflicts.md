---
tags: [spec, conflicts]
updated: 2026-12-28
---

# Conflicts

| Rule | Severity |
|---|---|
| Several enabled chained mods, or one plus an unmanaged `Hooked` DLL | Error |
| Chained mods installing the same extra file | Error |
| The same plugin enabled twice, or also present unmanaged | Error |
| Unmanaged plugin with the same name as an enabled mod | Warning |
| Plugin architecture differs from the game | Error |
| Declared `Game` or `Executable` differs from the active game | Warning |
| `LoadPlugins=0` or `LoadRecursively=0` in the loader settings | Error |
| Enabled mods without a working loader | Error |
| Invalid or overlapping declared hooks | Warning |

Conflicts inform; only duplicate target files block an operation.

## Declared hooks

The manager cannot discover what a mod patches. Addresses come from the author's
[hook manifest](hook-manifest.md), or are written by hand in `mod.json`:

```json
"declaredHooks": [ { "address": "0x01162560", "length": 5, "description": "sScene::updateFade" } ]
```
