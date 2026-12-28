---
tags: [spec, sets]
updated: 2026-12-28
---

# Mod sets

A set is a named copy of the load order and of which mods are enabled, for example "Campaign" or
"Mercenaries". It is a snapshot: enabling, disabling or reordering mods does not change it until the
user updates it. See [0006](../03_context/decisions/0006-sets-are-snapshots.md).

## Actions

| Action | Effect | Asks first |
|---|---|---|
| Save current mods as a new set | stores the current order and enabled mods | asks for the name |
| Apply | changes the game folder to match the set | no |
| Update the selected set | replaces the set with the current order and enabled mods | yes |
| Delete the selected set | forgets the set; no mod changes | yes |

Names are trimmed, limited to 40 characters and unique without regard to case. Renaming is not
offered: save under the new name and delete the old one.

## Vanilla

Built in. Disables every managed mod and keeps the current order. It cannot be updated or deleted.
The loader and unmanaged plugins stay where they are.

## Applying

- One transaction, as any other change ([Deployment](deployment.md)). A refusal, such as a running
  game or two mods needing the same file, leaves the game folder and the state as they were.
- Mods the set does not list, such as ones imported later, go to the end, disabled.
- A removed mod leaves every set. A later import with the same id does not inherit its place.
- Applying over an arrangement that no set holds discards that arrangement.

## Matching

The window names every set that matches the current mods: the same mods enabled, in the same order.
The order of disabled mods does not count.

## What a set does not hold

The load type of a mod (plugin or chained DLL), its settings files and its hook declarations belong
to the mod and are the same in every set.

Sets are stored per game in `state/<game>.json`.
