# MyModule

A player module with code for Vitomir's Classic game. Its `Mod` class is its code, and `module.json` is its manifest (its id,
name and version, and the assembly that holds its code). A `Data\` folder next to them, laid out like the original game's files
(`ui\Materials\` for pictures, and so on), holds the module's data; the build copies it into the module folder.

Build it with `dotnet build -c Release`, then add `bin\Release\net10.0\module\` in the launcher (Modules, Add from a folder), or
with `vitomir-platform --setup module-add <that folder> --allow-code`. The SDK's guide (in the SDK download) covers the rest.
