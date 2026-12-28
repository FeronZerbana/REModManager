---
tags: [spec, game]
updated: 2026-12-28
---

# Game profiles

A profile is a JSON file. Resident Evil 6 ships embedded in the application. Files in
`<data folder>/profiles/*.json` add games or override a built-in one with the same `id`.

```json
{
  "id": "resident-evil-6",
  "name": "Resident Evil 6",
  "executable": "BH6.exe",
  "architecture": "X86",
  "proxyDll": "dinput8.dll",
  "pluginFolder": "scripts",
  "steamAppId": 221040
}
```

| Field | Rule |
|---|---|
| `id` | lowercase letters, digits, hyphens |
| `executable`, `proxyDll` | plain file names |
| `architecture` | `X86` or `X64` |
| `pluginFolder` | `scripts` (default) or `plugins`, the folders the loader scans |
| `steamAppId` | optional; without it the folder is chosen by hand |

An invalid profile is reported in the status bar and skipped.

## Finding the folder

The saved path wins. Otherwise: Steam root from the registry (or `~/.steam`), every library in
`libraryfolders.vdf`, then `appmanifest_<appid>.acf`. The folder must contain the executable.
