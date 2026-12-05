# Status bar buttons: a sample module

Two buttons on Vitomir's status bar, one for the advancement screen and one for the vault, as a player module with code: a
few lines of C# built against the module SDK, and four pictures of its own.

- `Mod.cs`: the code. It places the two buttons on the single-player bar and on a network game's bar, each bound to one of
  Vitomir's interface actions (`open-advancement`, `open-vault`).
- `module.json`: the module's manifest. `code` names its assembly, its type and the SDK it was built for.
- `Data\ui\Materials\`: the buttons' pictures, up and held down (22 x 28, 32-bit `.tga`), drawn by `draw_pictures.py`.
- `StatusBarButtons.csproj` and `nuget.config`: the project, and where the SDK's package is (the download's `packages` folder).

Build it with `dotnet build -c Release`. The module folder is then in `bin\Release\net10.0\module\`: add it in the launcher
(Modules, Add from a folder), or with `vitomir-platform --setup module-add <that folder> --allow-code`.

This sample is free to copy (MIT No Attribution, its `LICENSE`), unlike the rest of Vitomir: a module you make from it is your own.
Publishing a module follows Vitomir's licence all the same: free to everyone, your own work, never the original game's files.
