---
tags: [plan]
updated: 2026-12-28
---

# Phase 1 implementation plan

Approved on 2026-12-28.

## Decisions taken with the owner

- Scope: Phase 1 only.
- Loader: official download on request, or a local file.
- Plugins already installed by hand: adopted only when the user asks.
- Documentation: in `.brain/`.

## Steps

1. Solution, projects, repository.
2. Profiles, Steam detection, PE reading.
3. Loader.
4. Library.
5. Transactional deployment.
6. Conflicts, configuration and log discovery.
7. Interface.
8. Verification on a copy of the game.
9. Documentation.

## Difference from the README draft

Manager state is JSON, not `.ini`. See [0002](../03_context/decisions/0002-json-manager-data.md).
