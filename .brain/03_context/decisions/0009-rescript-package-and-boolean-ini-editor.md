---
tags: [decision, rescript]
updated: 2026-12-28
---

# 0009 .rescript packages and boolean INI editor

## Context

Distributing plugin mods as loose `.dll` files requires the user to rename them manually, track
versions by hand, and edit large `.ini` files outside the manager even for simple boolean toggles.

## Decision

1. Isolate `.rescript` directory validation, YAML parsing (`YamlDotNet`), packing, and safe archive
   extraction in `REModManager.Rescript` so a future CLI can pack directories without depending on
   Avalonia or game deployment infrastructure.
2. Keep manager internal storage (`mod.json`, `settings.json`, state) in `System.Text.Json`, using
   `YamlDotNet` solely for `rescript.yaml`.
3. Restrict the built-in `ConfigWindow` editor to strict `true`/`false` entries, updating only
   modified lines while leaving comments and non-boolean settings untouched for external editors.

## Consequences

- `YamlDotNet` is added to `Directory.Packages.props` and `REModManager.Rescript`.
- Upgrades and downgrades preserve enabled state, load order, and user `.ini` edits via `MergeIni`.
- `DeploymentPlanner` supports mixed-target deployments where `ConfigTarget: root` places the `.ini`
  in the game root while `<Name>.asi` stays in `scripts/NNN-id/`.
