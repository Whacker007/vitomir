// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Modules;

/// <summary>
/// How a module reads its data and assets (<see cref="ModuleConfigContext.Assets"/>): by id, never by path. A module can read its
/// own ids, its dependencies' and the original game's (1.1), and nothing else; another module's id is refused by name. The
/// platform implements it as its asset registry's view for that module.
/// </summary>
public interface IModuleAssets
{
    /// <summary>The module's own id (its namespace).</summary>
    string Module { get; }

    /// <summary>Returns the id of one of the module's own assets.</summary>
    AssetId Own(string path);

    /// <summary>Returns whether the id resolves and this module is allowed to read it.</summary>
    bool Exists(AssetId id);

    /// <summary>Returns the bytes behind an id; throws, naming the id, when it can't be read or isn't allowed.</summary>
    byte[] Read(AssetId id);

    /// <summary>Returns the text (UTF-8) behind an id.</summary>
    string ReadText(AssetId id);

    /// <summary>Returns the module's own ids in <paramref name="folder"/>, in id order.</summary>
    IReadOnlyList<AssetId> List(string folder);

    /// <summary>Returns another visible module's ids in <paramref name="folder"/>, in id order.</summary>
    IReadOnlyList<AssetId> List(string module, string folder);

    /// <summary>The data overrides applied to this module's own assets, in order (empty when nothing was overridden).</summary>
    IReadOnlyList<AppliedDataOverride> DataOverrides { get; }

    /// <summary>Returns where an id resolves, for a person to read (a file path or the original game's install).</summary>
    string Where(AssetId id);
}
