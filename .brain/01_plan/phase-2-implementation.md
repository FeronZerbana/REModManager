---
tags: [plan]
updated: 2026-12-28
---

# Phase 2 implementation plan

Approved on 2026-12-28.

## Decisions taken with the owner

- Sets are snapshots, applied and updated explicitly.
- Vanilla is built in.
- Hooks come from `remod.json` in the mod package, and can be loaded for an imported mod.
- The manifest does not name a game build.

## Steps

1. Set model and rules in Core.
2. Set operations in `ModManager`; adoption keeps the sets.
3. Manifest reading on import and on request.
4. Set bar, name prompt and hook list in the window.
5. Automated tests and a run against a copy of the game.
6. Documentation.
