# REModManager

A desktop mod manager for games that load mods through `dinput8.dll` and `.asi` plugins. It uses
[Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader) underneath, so several
such mods can run side by side. Resident Evil 6 (PC) is the first supported game.

Built with C#, .NET 10 and Avalonia UI.

## Features

- Game selection from JSON profiles, with Steam folder detection.
- Loader check, installation and update, with checksum verification for downloads.
- Mod library outside the game folder; imports `.asi`, `.dll`, `.zip` and folders.
- Enable, disable and order mods. Changes are applied as one operation or not at all.
- Named sets of mods, such as Campaign or Mercenaries, plus a built-in Vanilla.
- Adoption of plugins that were installed by hand.
- Quick access to mod `.ini` and `.log` files.
- Conflict warnings, including overlapping hooks that mod authors declare in `remod.json`
  ([format](.brain/00_spec/hook-manifest.md)).

Asset mods (`.arc`) are not supported yet. The manager never writes to `nativePC`.

## Quick start

Requires the .NET 10 SDK.

```powershell
dotnet run --project src/REModManager.App
```

To try it without touching your own settings, point it at another data folder:

```powershell
dotnet run --project src/REModManager.App -- --data-dir C:\Temp\remm
```

Then:

1. Check that the game folder and loader state in the top bar are correct.
2. Press **Adopt** on plugins already in the game folder, or **Import file** to add new ones.
3. Tick a mod to enable it. The game must be closed.
4. Use **Manage sets** to save the current mods, then **Apply** to switch between sets.

## Where things go

Manager data is in `%LOCALAPPDATA%\REModManager`. Enabled mods are placed in
`<game>\scripts\NNN-<mod>\`, where the number sets the load order.

## Platform support

Developed and tested on Windows. It builds on .NET for Linux, but Proton and Wine setups have not
been tested.

## Contributing

```powershell
dotnet build -warnaserror
```

```powershell
dotnet test
```

```powershell
dotnet format --verify-no-changes
```

Design notes and specifications are in [`.brain/`](.brain/00_MOC.md).
