---
tags: [decision, loader]
updated: 2026-12-28
---

# 0008 Bundled loader and assisted game preparation

## Context

Adding Resident Evil Revelations 2 highlighted two recurring onboarding cases for multi-game use:
games installed without Ultimate ASI Loader or `scripts/`, and games that already have a foreign
`dinput8.dll` (for example, the Revelations 2 Co-op Proxy).

## Decision

1. Bundle both Win32 (`loader-win32.zip`) and x64 (`loader-x64.zip`) Ultimate ASI Loader archives in
   `REModManager.Infrastructure` so preparing any supported game works offline. Keep the existing
   GitHub update and local-file install actions.
2. Allow browsing and importing mods on an unprepared game, surface a compact "Prepare game..." bar,
   and require confirmation before enabling mods or applying a non-Vanilla set while unprepared.
3. When a foreign DLL occupies the proxy slot, present an explicit three-way choice: adopt it as the
   chained proxy (`<proxy>Hooked.dll`, managed in the library), back it up and replace it, or
   cancel. Ensure the plugin folder exists whenever a loader is installed.

## Consequences

- `REModManager.Infrastructure.dll` carries ~17 MB of compressed loader resources.
- New games using Win32 or x64 Ultimate ASI Loader can be prepared without network access.
- Existing proxy mods such as the Revelations 2 Co-op Proxy are preserved when the user chooses
  adoption.
