---
tags: [decision]
updated: 2026-12-28
---

# 0003 Numbered folders for load order

The loader has no priority setting. Renaming the plugin file would break mods that look for an
`.ini` with their own name, so the order goes into a folder prefix (`001-`, `002-`).
Consequence: unmanaged plugins placed directly in `scripts` load after managed ones.
