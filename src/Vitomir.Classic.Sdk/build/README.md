# Vitomir.Classic.Sdk

The module SDK for Vitomir's Classic game. A player module's code references this package and implements `IClassicMod`; the
game calls its `Load` with an `IClassicSdk`, through which it receives the game's events, registers interface actions, console
commands, status bar buttons and its own block in each save, and reads the game's state.

After each build the package lays out the module folder Vitomir imports (`module.json`, `Data\`, `bin\`) in the output
folder's `module` folder. Add it in the launcher (Modules, Add from a folder), or with
`vitomir-platform --setup module-add <folder> --allow-code`.

The SDK download on Vitomir's Releases page carries this package, a template (`dotnet new vitomir-module`), a sample module
and the guide: https://github.com/Whacker007/vitomir/releases
