---
tags: [spec, hooks]
updated: 2026-12-28
---

# Hook manifest

A mod author lists the code the mod patches in `remod.json`, placed next to the plugin. The manager
cannot discover this by itself and does not verify it; it only compares declarations.

```json
{
  "schema": 1,
  "hooks": [
    { "address": "0x01162560", "length": 5, "description": "sScene::updateFade" }
  ]
}
```

| Field | Rule |
|---|---|
| `schema` | required, `1` |
| `hooks` | required, may be empty |
| `address` | required, hexadecimal virtual address, with or without `0x` |
| `length` | bytes patched, `5` when omitted |
| `description` | optional, shown in the details panel and in conflicts |

Comments and trailing commas are accepted. Unknown fields are ignored.

Addresses are absolute. `BH6.exe` has image base `0x00400000` and no dynamic base flag, so they do
not move between runs. A manifest does not name a game build: after a game update the addresses may
be stale and nothing warns about it.

## Reading

- Importing a folder or a `.zip` reads the `remod.json` next to the plugin into `declaredHooks` of
  `mod.json`. The file is not copied into the library or the game.
- Importing a single `.asi` or `.dll` does not look for one.
- "Load hook manifest" reads any `.json` file in this format for a mod already in the library. It
  replaces that mod's hooks, after asking when there are some. Only the library changes, so it works
  while the game runs.

A file that is not valid JSON, has another schema or lacks an address is refused: the import fails,
or the mod keeps the hooks it had. An address that is not hexadecimal, or a length of zero or less,
is accepted and reported as a warning ([Conflicts](conflicts.md)).
