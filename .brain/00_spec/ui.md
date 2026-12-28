---
tags: [spec, ui]
updated: 2026-12-28
---

# User interface

One window: game and loader bar, mod list with actions, detail panel, status line.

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

Gradients, glows, emojis, rounded cards, decorative icons, animations, welcome screens and
promotional wording.

## Behavior

- Keyboard: F5 reload, Alt+Up and Alt+Down change the load order.
- Removing, adopting and downloading ask for confirmation; Cancel is the default button.
- `.ini` opens in the system editor. Logs open in a read-only viewer that follows the last 256 KB.
- A mod may deny readers while the game runs (the Gore Mod does). The viewer says so and shows the
  log once it is released; live following only works for logs opened with read sharing.
- Operations run one at a time; the window is disabled meanwhile.
