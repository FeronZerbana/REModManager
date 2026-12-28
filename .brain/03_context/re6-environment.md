---
tags: [context, re6]
updated: 2026-12-28
---

# Resident Evil 6 environment

Observed on 2026-12-28.

| Item | Value |
|---|---|
| Folder | `C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 6` |
| Executable | `BH6.exe`, 32-bit, Steam app 221040 |
| `dinput8.dll` | Ultimate ASI Loader 10.1.4 Win32 |
| `scripts\001-goremod\GoreMod.asi` | Gore Restoration Mod, managed since 2026-12-28 |
| Mod files in the root | `re6_gore_deaths.ini`, `re6_goremod.log` |
| Fluffy Mod Manager | in use (`ModdedByFluffyModManager.txt`) |

The first README described the Gore Mod as `dinput8.dll`. It had already been converted to
`scripts\GoreMod.asi` with the loader in its place.

While the game runs, the Gore Mod keeps `re6_goremod.log` open without read sharing: no other
program can read it until the game closes.
