---
tags: [rules, engineering]
updated: 2026-12-28
---

# Engineering rules

Adapted from the URSoftware Brain (clean code, "do not break what works", spec-driven delivery).

## Language

Code, identifiers, comments, user interface text and documentation are in English.

## Code

- Files stay under 300 lines. Functions do one thing and use guard clauses.
- Comments explain why a rule exists, never what the code does.
- No abstraction without a second real use or a test that needs it.
- Expected failures are `ModManagerException` with a message written for the user.
- Warnings are errors. `dotnet format --verify-no-changes` must pass.
- One change solves one problem. Improvements found on the way are noted, not bundled.

## File safety

These are invariants. A change that breaks one of them is a defect.

1. The manager removes only files it deployed, or files the user explicitly adopted.
2. Nothing in the game folder changes while the game is running.
3. A failed operation leaves the game folder as it was.
4. A file the user or the game edited is returned to the library or backed up, never discarded.
5. `nativePC` is never written. It belongs to Fluffy Mod Manager.
6. The manager never asks for elevation.

## Git

- Conventional Commits. No AI co-authorship trailer in commit messages.
- Nothing is pushed unless the owner asks and names the remote.
