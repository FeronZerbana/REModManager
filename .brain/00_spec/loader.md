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

- Download: version from the `latest` release, asset `<proxy>-Win32.zip` or `-x64.zip` from the
  matching tag, SHA-256 compared with the digest GitHub publishes.
- From file: a loader DLL or a release archive.
- Both check identity and architecture, then back up any existing proxy DLL before replacing it.

A loader installed from a local file is not checked against a publisher hash.
