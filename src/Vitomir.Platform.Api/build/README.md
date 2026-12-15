# Vitomir.Platform.Api

The platform's API, for a Vitomir module's code: the world, its entities, stores, events and schedule, the module's door to
the platform's services, and each service's types. A module references this package and nothing else of Vitomir's; the
program has the assembly itself, so a module's folder never carries it.

After each build the package's build step lays out the module folder the platform loads (`bin\<configuration>\net10.0\module\`:
the project's `module.json`, its `Data`, `Interface`, `Language`, `Content` and `Overrides` folders, and its own assemblies in
`bin\`). A module whose code references a game's own assemblies must name that game among its manifest's dependencies, or the
build fails, as the platform's loader would refuse it.

Parts marked preview (`[Preview]`) are the likeliest to change; we do our best to keep every part working from one version to
the next. The reference, the guide and the worked example are in the SDK download (`Platform\`).
