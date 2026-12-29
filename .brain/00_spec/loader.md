---
tags: [spec, loader]
updated: 2026-12-28
---

# Loader

## States

| State | Condition |
|---|---|
| Missing | the proxy DLL does not exist |
| ForeignDll | it exists but does not export `IsUltimateASILoader` and is not named as the loader |
| WrongArchitecture | it is the loader, for the other architecture |
| Outdated | its version is below the latest one seen online |
| Installed | anything else |

The network is used only when the user chooses "Check for a newer release" or "Download and install".

## Installation

- Bundled (offline): `Loader/Embedded/loader-win32.zip` (X86) and `loader-x64.zip` (X64) are
  embedded in `REModManager.Infrastructure`. Preparation installs the matching archive as
  `<proxyDll>` without network access.
- Download: version from the `latest` release, asset `<proxy>-Win32.zip` or `-x64.zip` from the
  matching tag, SHA-256 compared with the digest GitHub publishes.
- From file: a loader DLL or a release archive.
- All paths check identity and architecture, back up any existing proxy DLL before replacing it,
  and create the profile's plugin folder (`scripts/` or `plugins/`).

## Preparing a game

A game is ready when its loader is `Installed` or `Outdated` and its plugin folder exists. If it is
not ready, the user can still browse and import mods, and the preparation action offers:

- Only plugin folder missing: create the plugin folder.
- `Missing` or `WrongArchitecture`: confirm, install the bundled loader, and create the plugin
  folder.
- `ForeignDll`: present four choices: adopt the existing DLL as the chained proxy
  (`<proxy>Hooked.dll`, managed in the library) and install the bundled loader; back up and replace
  it with the bundled loader; replace it without creating a backup (highlighted in red); or cancel.
  Adoption refuses if the chained DLL already exists and rolls back if loader installation fails.

A loader installed from a local file is not checked against a publisher hash.
