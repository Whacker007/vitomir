// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Vitomir.Platform.Modules;

/// <summary>
/// Which preview parts of the platform's API a code module uses (Vitomir's own; since 2.0): the types and members marked
/// <see cref="PreviewAttribute"/> that the assemblies in a module's folder reference, read from their metadata without running them.
/// The loader reports them when it loads the module, and the module checker lists them. This is a note, never a refusal: every part of
/// the API may be used, and the marked parts are only the likeliest to change. [Q290]
/// </summary>
public static class PreviewUse
{
    static readonly Assembly Api = typeof(IModule).Assembly;
    static readonly string ApiName = Api.GetName().Name!;

    /// <summary>
    /// Returns the preview parts the assemblies in <paramref name="module"/>'s folder use, each once, in ordinal order: a type as its full
    /// name, and a member as its type's full name and its own (<c>Vitomir.Platform.Space.ISpace</c>,
    /// <c>Vitomir.Platform.Core.World.AddLateService</c>). None for a module without code.
    /// </summary>
    public static IReadOnlyList<string> Of(ModuleManifest module)
    {
        if (!module.HasCode || !Directory.Exists(module.Folder)) return [];
        var parts = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var dll in Directory.EnumerateFiles(module.Folder, "*.dll", SearchOption.AllDirectories))
        {
            var name = Path.GetFileNameWithoutExtension(dll);
            if (name is "Vitomir.Platform.Api" or "Vitomir.Platform") continue;   // the platform's own, should a folder hold a copy
            foreach (var p in InAssembly(dll)) parts.Add(p);
        }
        return [.. parts];
    }

    /// <summary>Returns the preview parts one assembly uses (none when it isn't a .NET assembly or doesn't reference the API).</summary>
    public static IReadOnlyList<string> InAssembly(string path)
    {
        var parts = new SortedSet<string>(StringComparer.Ordinal);
        try
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata) return [];
            var md = pe.GetMetadataReader();
            AssemblyReferenceHandle api = default;
            foreach (var h in md.AssemblyReferences)
                if (md.GetString(md.GetAssemblyReference(h).Name) == ApiName) api = h;
            if (api.IsNil) return [];
            foreach (var h in md.TypeReferences)
                if (ApiType(md, h, api) is { } type && IsPreview(type)) parts.Add(Name(type));
            foreach (var h in md.MemberReferences)
            {
                var member = md.GetMemberReference(h);
                var parent = member.Parent;
                if (parent.Kind == HandleKind.TypeSpecification) parent = GenericOf(md, (TypeSpecificationHandle)parent);
                if (parent.Kind != HandleKind.TypeReference || ApiType(md, (TypeReferenceHandle)parent, api) is not { } type) continue;
                if (IsPreview(type)) continue;   // the type itself is named already
                string memberName = md.GetString(member.Name);
                if (PreviewMember(type, memberName) is { } shown) parts.Add($"{Name(type)}.{shown}");
            }
        }
        catch (BadImageFormatException) { return []; }
        return [.. parts];
    }

    /// <summary>Returns the API's own type that a reference names (a nested one through its outer types), or null when it isn't the API's.</summary>
    static Type? ApiType(MetadataReader md, TypeReferenceHandle handle, AssemblyReferenceHandle api)
    {
        var reference = md.GetTypeReference(handle);
        string name = md.GetString(reference.Name);
        var scope = reference.ResolutionScope;
        while (scope.Kind == HandleKind.TypeReference)
        {
            var outer = md.GetTypeReference((TypeReferenceHandle)scope);
            name = md.GetString(outer.Name) + "+" + name;
            reference = outer;
            scope = outer.ResolutionScope;
        }
        if (scope.Kind != HandleKind.AssemblyReference || (AssemblyReferenceHandle)scope != api) return null;
        string ns = md.GetString(reference.Namespace);
        return Api.GetType(ns.Length == 0 ? name : ns + "." + name, throwOnError: false);
    }

    /// <summary>Returns the generic type a generic instance (<c>Store&lt;Body&gt;</c>) is made from, or the handle itself when it isn't one.</summary>
    static EntityHandle GenericOf(MetadataReader md, TypeSpecificationHandle handle)
    {
        var blob = md.GetBlobReader(md.GetTypeSpecification(handle).Signature);
        if (blob.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance) return handle;
        blob.ReadSignatureTypeCode();   // class or value type
        return blob.ReadTypeHandle();
    }

    static bool IsPreview(MemberInfo m)
    {
        for (var t = m as Type ?? m.DeclaringType; t is not null; t = t.DeclaringType)
            if (t.IsDefined(typeof(PreviewAttribute), inherit: false)) return true;
        return m is not Type && m.IsDefined(typeof(PreviewAttribute), inherit: false);
    }

    /// <summary>Returns the member's name as shown when a member of that name (a property through its accessors) is marked, or else null.</summary>
    static string? PreviewMember(Type type, string name)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        string shown = name.StartsWith("get_", StringComparison.Ordinal) || name.StartsWith("set_", StringComparison.Ordinal)
                       || name.StartsWith("add_", StringComparison.Ordinal) || name.StartsWith("remove_", StringComparison.Ordinal)
            ? name[(name.IndexOf('_') + 1)..] : name;
        foreach (var m in type.GetMember(name, all).Concat(type.GetMember(shown, all)))
            if (m.IsDefined(typeof(PreviewAttribute), inherit: false)) return shown == ".ctor" ? "new" : shown;
        return null;
    }

    static string Name(Type type) => (type.FullName ?? type.Name).Replace('+', '.').Split('`')[0];
}
