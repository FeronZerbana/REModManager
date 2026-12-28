---
tags: [decision]
updated: 2026-12-28
---

# 0007 Hooks are declared, not discovered

Authors ship `remod.json` in the mod package and the user can load one later. The owner chose not to
record the game build the addresses belong to. Overlaps stay warnings, because two hooks on the same
address can chain correctly.

See [Hook manifest](../../00_spec/hook-manifest.md).
