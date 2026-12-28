---
tags: [context, testing]
updated: 2026-12-28
---

# Testing

```
dotnet build -warnaserror
dotnet test
dotnet format --verify-no-changes
```

## Automated

- `REModManager.Core.Tests`: rules and infrastructure against temporary folders. `TestPe` writes
  minimal PE files with exports, so no real binaries are needed.
- `REModManager.App.Tests`: Avalonia headless window tests.

## Verified on 2026-12-28

- 33 core tests and 5 window tests pass.
- Headless run against a copy of the real installation: adopt, import, enable, reorder, remove,
  disable. The real game folder kept the same hashes.
- The built executable starts and shows its window.
- The live GitHub release query returns 10.1.4 with its digest.
- Real installation: the owner adopted GoreMod and confirmed that it loads in game. The plugin is
  at `scripts\001-goremod\GoreMod.asi` with an unchanged hash, and `re6_goremod.log` was written
  again after the adoption.

## Not verified

- A real download and installation from GitHub (covered with a fake source only).
- Native file dialogs and opening `.ini` in the system editor.
- Linux and Proton. Version numbers are not read from binaries outside Windows.
