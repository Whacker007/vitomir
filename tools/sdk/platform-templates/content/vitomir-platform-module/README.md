# MyModule

A module of Vitomir's platform, built against the platform's API alone (`Vitomir.Platform.Api`).

- The `Module` class: the module's code, an `IModule`. `Configure` reads its files and finds the platform's services, and
  `Register` adds its stores, events, services and systems to the world.
- `module.json`: its manifest: its id, version, the platform API it was built for, its kind (`rules` or `content`), what it
  depends on, and its assembly and type.
- `Language\en\`: its text, read through the platform's strings.

Build it with `dotnet build -c Release`. The module folder is then in `bin\Release\net10.0\module\`. The SDK's guide
(`Platform\README.md`) explains how to run and check it, and what each service does.
