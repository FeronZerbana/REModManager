---
tags: [tasks]
updated: 2026-12-28
---

# Phase 2 tasks

- [x] Named sets: save, apply, update, delete, built-in Vanilla
- [x] Hook manifest on import and on request
- [x] Set bar, name prompt and hook list in the window
- [x] Automated tests and set workflow run on a copy of the game
- [x] Documentation
- [ ] Owner: switch sets in the real installation and confirm the game loads the right mods

## Noted, not changed

- Empty mod folders stay behind after disabling when the stored game path uses forward slashes,
  which only happens if `settings.json` is edited by hand: `DeploymentExecutor.RemoveEmptyFolders`
  compares paths that are not normalized. From Phase 1.
