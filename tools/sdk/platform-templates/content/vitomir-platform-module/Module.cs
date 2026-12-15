using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;
using Vitomir.Platform.Text;

namespace MyModule;

/// <summary>
/// The module's code: the platform makes one, calls <see cref="Configure"/> with the module's files and the platform's services, then
/// <see cref="Register"/> while it builds the world, after every module this one depends on.
/// </summary>
public sealed class Module : IModule
{
    /// <summary>The module's version, the same as its module.json's (the loader refuses a module whose two versions differ).</summary>
    public const string Version = "1.0.0";

    public ModuleInfo Info { get; } = new("my-module", Version, Version);

    public ModuleStamp Stamp { get; private set; } = new("my-module", "default", Version, false, "");

    /// <summary>How many ticks the world has run, kept by the module's system.</summary>
    public long Ticks { get; private set; }

    /// <summary>The module's greeting, from its texts (Language\en\my-module.json) when the program offers them.</summary>
    public string Hello => strings?.Find("my-module.hello") ?? "Hello from my module.";

    IStrings? strings;

    /// <summary>Reads what the module needs; throw <see cref="ModuleRefusedException"/> to refuse to start, saying why.</summary>
    public void Configure(ModuleConfigContext context)
    {
        Stamp = new("my-module", context.Profile ?? "default", Version, false, "");
        // A service the program may or may not offer: its texts (Language\en\*.json) when it does.
        strings = context.Services.Find<IStrings>();
    }

    /// <summary>Adds the module's stores, events, services and systems to the world being built.</summary>
    public void Register(WorldBuilder world)
    {
        // A system runs once a tick in its phase, in its order: here it counts the world's ticks.
        world.System(Phase.Think, 100, "my-module:count", _ => Ticks++);
    }
}
