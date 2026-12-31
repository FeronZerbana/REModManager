---
tags: [tasks, v1]
updated: 2026-12-30
---

# v1.0 tasks

Checklist to reach `v1.0.0` as defined in [Roadmap](../01_plan/roadmap.md).

## Features

- [x] Expand `ConfigWindow` to edit numeric and string `.ini` values in addition to booleans,
      preserving comments and unrecognized lines and keeping **Open externally**.
- [x] Add mod set export/import (`.json`) in the UI (and CLI if helpful) for backing up and
      sharing load orders.

## Validation

- [ ] Complete real in-game verification in **Resident Evil 6** (`BH6.exe`):
  - Fresh/unprepared detection and **Prepare game...**
  - Foreign DLL handling (adopt as chained proxy, back up and replace, replace without backup)
  - Multiple ASI plugins enabled side by side and load order changes
  - `.rescript` drag-and-drop import, upgrade/downgrade confirmation, preview tooltip and gallery
  - `.ini` edit persistence and in-game effect
  - `Launch` button and live `Running` indicator
- [ ] Complete real in-game verification in **Resident Evil Revelations 2** (`rerev2.exe`) with the
      same checklist above.

## Documentation

- [ ] Update `README.md` to reflect v1.0 scope (Windows supported, Linux/Proton experimental,
      supported archive formats, mod set export/import, expanded `.ini` editor).
- [ ] Add a `.rescript` authoring guide covering `rescript.yaml`, `rescript` CLI workflow,
      `Game`/`Executable` signatures, `ConfigTarget`, and `RescriptInspectorWindow`.
- [ ] Review `.brain/00_spec/product-scope.md` and `.brain/03_context/changelog.md` before tagging
      `v1.0.0`.
