---
tags: [spec, ui]
updated: 2026-12-30
---

# User interface

One window: game and loader bar, optional preparation bar, set bar, mod list with actions, detail
panel, status line.

The preparation bar appears in warning color with a "Prepare game..." action whenever the loader is
missing, incompatible, replaced by a foreign DLL, or the plugin folder does not exist. The "Loader"
menu also exposes "Prepare game...".

The set bar has the set selector, "Apply", a "Manage sets" menu and a line naming the sets that match
the current mods ([Mod sets](mod-sets.md)). The chosen set stays selected while mods change, so it can
be updated. The detail panel lists declared hooks and loads a [hook manifest](hook-manifest.md).

## Theme

| Use | Color |
|---|---|
| Window | `#121212` |
| Panels | `#1A1A1A` |
| Borders | `#2C2C2C` |
| Text / secondary | `#D6D6D6` / `#8C8C8C` |
| Selection | `#303030` |
| Warning / error | `#BFA267` / `#C9736B`, always with a word |

System font, 2 px corners, compact density. Defined in `Theme/Colors.axaml`.

## Left out on purpose

Gradients, glows, emojis, rounded cards, decorative icons, animations, welcome screens,
promotional wording, redundant explanatory helper labels, and placeholder texts (use placeholders
only when strictly indispensable for the user).

## Behavior

- Keyboard: F5 reload, Alt+Up and Alt+Down change the load order.
- Drag-and-drop: dropping a `.dll` onto the window opens the name prompt, renames the entry to
  `<name>.asi`, deploys it to the plugin folder, and refreshes the list. Dropping a `.rescript`
  imports or upgrades/downgrades it using `rescript.yaml` without prompting for a file name.
- The game selector lists built-in profiles first, followed by a non-selectable divider and
  user-added games whenever custom profiles exist.
- Mod list action bar includes a filter box (`Filter mods...`) matching name, id or description
  without altering load order.
- Mod list rows show the mod's `PreviewImage` in a floating pointer-positioned tooltip on hover.
- Mod details show an image carousel of all `.png` files from `.rescript` packages (`PreviewImage`
  first), optional description, and an **Edit** button next to **Open** on `.ini` files to edit
  boolean, numeric and text settings in `ConfigWindow` (validating numbers, preserving comments and
  unrecognized lines, providing a `Filter settings...` box across keys and section headers without
  losing unsaved edits, and keeping **Open externally**).
- The `Launch` button checks `IGameProcessProbe.IsRunning` every 2 seconds while the main window is
  open (and immediately after launching), displaying `Running` and disabling itself while the
  selected game process is active.
- Removing, adopting, downloading, preparing, updating or deleting a set, replacing hooks, and
  enabling mods or applying a non-Vanilla set on an unprepared game ask for confirmation; Cancel is
  the default button. A foreign proxy DLL uses a three-button choice window (adopt as chained
  proxy, back up and replace, cancel).
- `.ini` opens in the system editor. Logs open in a read-only viewer that follows the last 256 KB.
- A mod may deny readers while the game runs (the Gore Mod does). The viewer says so and shows the
  log once it is released; live following only works for logs opened with read sharing.
- Operations run one at a time; the window is disabled meanwhile.
- Passing a `.rescript` file path as a startup argument opens the standalone
  `RescriptInspectorWindow` instead of the main manager window, without sharing the instance lock.
- All windows use the project `Icon.ico`.
