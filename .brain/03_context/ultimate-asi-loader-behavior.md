---
tags: [context, loader]
updated: 2026-12-28
---

# Ultimate ASI Loader behavior

Read from the source of `ThirteenAG/Ultimate-ASI-Loader` (master, 2026-12-28).

- Scan order: `LoadExtraPlugins`, the loader's folder, `scripts`, `plugins`, update folders
  (`plugins/plugins.cpp`, `ForEachPluginFolder`).
- With `LoadRecursively=1` (default), direct sub folders load before the folder's own files.
- There is no sorting: files and folders come in the order Windows lists them, which is
  alphabetical on NTFS. This is an observation about NTFS, not a guarantee of the loader.
- `<proxy>Hooked.dll` replaces the system DLL as the forwarding target. There is only one.
- Settings are read from `<proxy>.ini`, `global.ini`, `scripts\global.ini`, `plugins\global.ini`,
  `update\global.ini`; later files win.
- A plugin's current directory is its own folder while it loads.
- The DLL exports `IsUltimateASILoader`.
- License: MIT. The loader is downloaded, not redistributed with this project.
