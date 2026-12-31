---
tags: [moc]
updated: 2026-12-30
---

# REModManager knowledge map

Single source of truth for decisions, contracts and context. Every new note is listed here.

## Rules

- [Engineering rules](00_rules/engineering-rules.md): code, safety and git rules.
- [Documentation rules](00_rules/documentation-rules.md): how this vault is maintained.

## Specifications

- [Product scope](00_spec/product-scope.md): what the manager does and does not do.
- [Architecture](00_spec/architecture.md): projects, dependencies and main types.
- [Game profiles](00_spec/game-profiles.md): adding a game, finding its folder.
- [Mod library](00_spec/mod-library.md): import rules, manifest, data folder, adoption.
- [Deployment](00_spec/deployment.md): game folder layout, load order, file safety.
- [Loader](00_spec/loader.md): detection, installation and download verification.
- [Conflicts](00_spec/conflicts.md): the rules and their limits.
- [Mod sets](00_spec/mod-sets.md): saved load orders, Vanilla and switching.
- [Hook manifest](00_spec/hook-manifest.md): `remod.json`, the hooks an author declares.
- [.rescript packages](00_spec/rescript-package.md): packaged plugins, upgrades, preview PNG, boolean INI editor.
- [User interface](00_spec/ui.md): layout, theme and what is deliberately left out.

## Plan and tasks

- [Phase 1 implementation](01_plan/phase-1-implementation.md)
- [Phase 2 implementation](01_plan/phase-2-implementation.md)
- [Roadmap](01_plan/roadmap.md)
- [Phase 1 tasks](02_tasks/phase-1-tasks.md)
- [Phase 2 tasks](02_tasks/phase-2-tasks.md)
- [v1.0 tasks](02_tasks/v1-0-tasks.md)

## Context

- [RE6 environment](03_context/re6-environment.md)
- [Ultimate ASI Loader behavior](03_context/ultimate-asi-loader-behavior.md)
- [Testing](03_context/testing.md)
- [Changelog](03_context/changelog.md)

## Decisions

- [0001 .NET 10 and Avalonia 12](03_context/decisions/0001-net10-avalonia12.md)
- [0002 JSON for manager data](03_context/decisions/0002-json-manager-data.md)
- [0003 Numbered folders for load order](03_context/decisions/0003-numbered-folders.md)
- [0004 Adoption is explicit](03_context/decisions/0004-explicit-adoption.md)
- [0005 No speculative layers](03_context/decisions/0005-minimal-abstractions.md)
- [0006 Sets are snapshots](03_context/decisions/0006-sets-are-snapshots.md)
- [0007 Hooks are declared, not discovered](03_context/decisions/0007-hook-declarations.md)
- [0008 Bundled loader and assisted game preparation](03_context/decisions/0008-bundled-loader-and-game-preparation.md)
- [0009 .rescript packages and boolean INI editor](03_context/decisions/0009-rescript-package-and-boolean-ini-editor.md)
