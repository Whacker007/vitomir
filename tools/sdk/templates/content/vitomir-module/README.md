# MyModule

A player module with code for Vitomir's Classic game. Its `Mod` class is its code, `module.json` its manifest (its id, name and
version, and the assembly its code is in). A `Data\` folder beside them, laid out as 1.1's files are (`ui\Materials\` for
pictures, and so on), is the module's data; the build copies it into the module folder.

Build it with `dotnet build -c Release`, then add `bin\Release\net10.0\module\` in the launcher (Modules, Add from a folder), or
with `vitomir-platform --setup module-add <that folder> --allow-code`. The SDK's guide (in the SDK download) has the rest.
