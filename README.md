# REModManager

Desktop Mod Manager for MTFramework Resident Evil Games. Install, enable, disable and order dll input based mods by importing a dll file and renaming it, or by importing `.rescript` package.

Powered by [Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader) so multiple mods can run side by side.

Built on the .NET platform.

## Requirements
[.NET 10](https://dotnet.microsoft.com/) to build from source code.

Requires the .NET 10 SDK.

## Where things go

- **Manager data:** `%LOCALAPPDATA%\REModManager`
- **Enabled mods:** `<game>\scripts\NNN-<mod>\` (the numeric prefix defines the load order)

## Platform support

- **Windows:** Developed and tested.
- **Linux / Proton / Wine:** Compiles on .NET, but runtime behavior under Proton and Wine has not been tested.

Design notes and specifications are in [`.brain/`](.brain/00_MOC.md).
