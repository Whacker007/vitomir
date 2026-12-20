// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Reflection;
using System.Xml.Linq;
using Vitomir.Platform.Core;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Tests;

/// <summary>
/// The API's reference (2.0): the API's comments file is built beside it, and every settled part (a type with no
/// <see cref="PreviewAttribute"/>, and its public members) says what it is — the reference made from it
/// (<c>tools/reference/reference.cs</c>) has a line for each. Preview parts may still lack one (the reference's <c>missing.txt</c>
/// lists them).
/// </summary>
public sealed class ApiReferenceTests
{
    static readonly Assembly Api = typeof(World).Assembly;

    [Fact]
    public void Every_settled_type_and_member_of_the_API_has_a_comment()
    {
        string xml = Path.ChangeExtension(Api.Location, ".xml");
        Assert.True(File.Exists(xml), $"the API's comments file is not beside it: {xml}");
        var said = XDocument.Load(xml).Descendants("member")
            .Where(m => m.Element("summary") is { } s && s.Value.Trim().Length > 0 || m.Element("param") is not null || m.Element("inheritdoc") is not null)
            .Select(m => m.Attribute("name")!.Value).ToHashSet(StringComparer.Ordinal);
        var paramsOf = XDocument.Load(xml).Descendants("member")
            .ToDictionary(m => m.Attribute("name")!.Value, m => m.Elements("param").Select(p => p.Attribute("name")?.Value ?? "").ToHashSet(), StringComparer.Ordinal);

        var missing = new List<string>();
        foreach (var t in Api.GetExportedTypes().Where(t => !Preview(t)))
        {
            string id = TypeId(t);
            if (!said.Contains("T:" + id)) missing.Add("T:" + id);
            var record = paramsOf.GetValueOrDefault("T:" + id) ?? [];
            const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var p in t.GetProperties(Declared).Where(p => p.GetIndexParameters().Length == 0 && !Preview(p)))
                if (!said.Contains($"P:{id}.{p.Name}") && !record.Contains(p.Name)) missing.Add($"P:{id}.{p.Name}");
            if (!t.IsEnum)
                foreach (var f in t.GetFields(Declared).Where(f => !Preview(f)))
                    if (!said.Contains($"F:{id}.{f.Name}")) missing.Add($"F:{id}.{f.Name}");
            // A constructor with parameters, as the reference's own check counts it (tools/reference/reference.cs --check, which the
            // site's build runs): a record's primary one carries its type's comment; a parameterless one may go without.
            var constructors = t.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Where(c => c.GetParameters().Length > 0 && !Preview(c)).ToList();
            if (said.Count(s => s.StartsWith($"M:{id}.#ctor(", StringComparison.Ordinal)) < constructors.Count)
                missing.AddRange(constructors.Select(c => $"M:{id}.#ctor({string.Join(",", c.GetParameters().Select(p => p.ParameterType.Name))})"));
            foreach (var m in t.GetMethods(Declared).Where(m => !m.IsSpecialName && !Preview(m) && !Generated(t, m)))
                if (!said.Any(s => s.StartsWith($"M:{id}.{m.Name}(", StringComparison.Ordinal) || s == $"M:{id}.{m.Name}"
                                   || s.StartsWith($"M:{id}.{m.Name}``", StringComparison.Ordinal)))
                    missing.Add($"M:{id}.{m.Name}");
        }
        Assert.True(missing.Count == 0, "settled parts of the API with no comment:\n" + string.Join("\n", missing.Distinct()));
    }

    static bool Preview(MemberInfo m) => m.IsDefined(typeof(PreviewAttribute), false);

    /// <summary>What the compiler writes for a record or a struct: its equality, printing and copying.</summary>
    static bool Generated(Type _, MethodInfo m) =>
        m.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false)
        || m.Name is "Equals" or "GetHashCode" or "ToString" or "Deconstruct" or "<Clone>$" or "PrintMembers";

    static string TypeId(Type t) => (t.IsNested ? TypeId(t.DeclaringType!) + "." : t.Namespace + ".") + t.Name;
}
