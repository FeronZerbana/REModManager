---
tags: [spec, scope]
updated: 2026-12-28
---

# Product scope

## Problem

Several `dinput8.dll` style mods cannot coexist: each one wants to be the same file in the game folder.
REModManager keeps every mod in its own library and deploys the enabled ones as plugins of
Ultimate ASI Loader.

## In scope (Phase 1)

| Requirement | Where |
|---|---|
| Choose a game from configurable profiles | [Game profiles](game-profiles.md) |
| Set the game folder, detect Steam | [Game profiles](game-profiles.md) |
| Check, install and update the loader | [Loader](loader.md) |
| Import `.dll`, `.asi`, `.zip` and folders | [Mod library](mod-library.md) |
| Enable and disable mods | [Deployment](deployment.md) |
| Load order | [Deployment](deployment.md) |
| Open `.ini` files and view `.log` files | [User interface](ui.md) |
| Conflict warnings | [Conflicts](conflicts.md) |

## Out of scope

- Mod presets and automatic hook discovery (Phase 2).
- `.arc` asset mods (Phase 3). Importing a package with `nativePC` is refused.
- `.7z` and `.rar` archives.
- Verified Linux support. See [Testing](../03_context/testing.md).
