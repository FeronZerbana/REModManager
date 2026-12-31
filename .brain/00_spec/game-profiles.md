---
tags: [spec, game]
updated: 2026-12-28
---

# Game profiles

A profile is a JSON file. Resident Evil 6 and Resident Evil Revelations 2 ship embedded in the
application. Files in `<data folder>/profiles/*.json` add games or override a built-in one with the
same `id`.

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

Built-in profiles:

| `id` | Name | Executable | Architecture | Proxy DLL | Plugin folder | Steam AppID |
|---|---|---|---|---|---|---|
| `resident-evil-6` | Resident Evil 6 | `BH6.exe` | `X86` | `dinput8.dll` | `scripts` | `221040` |
| `resident-evil-revelations-2` | Resident Evil Revelations 2 | `rerev2.exe` | `X86` | `dinput8.dll` | `scripts` | `287290` |

| Field | Rule |
|---|---|
| `id` | lowercase letters, digits, hyphens |
| `executable`, `proxyDll` | plain file names |
| `architecture` | `X86` or `X64` |
| `pluginFolder` | `scripts` (default) or `plugins`, the folders the loader scans |
| `steamAppId` | optional; without it the folder is chosen by hand |

An invalid profile is reported in the status bar and skipped.

Users can also add, edit and remove custom games directly from the interface via **Folders →
Add game... / Edit game... / Remove game...** (`AddGameWindow`), which detects the executable
architecture (`X86` or `X64`), limits the `ProxyDll` dropdown to the official names published by
`ThirteenAG/Ultimate-ASI-Loader` (`SupportedProxyDlls`), accepts an optional `SteamAppId`, and
manages `<data folder>/profiles/<id>.json`. Built-in profiles cannot be removed from the UI.

## Finding the folder

The saved path wins. Otherwise: Steam root from the registry (or `~/.steam`), every library in
`libraryfolders.vdf`, then `appmanifest_<appid>.acf`. The folder must contain the executable.
