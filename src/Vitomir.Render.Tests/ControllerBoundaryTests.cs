// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The frame controller (the Classic module's library) reaches SDL and the renderers only through its host (no exception left),
// the old renderer's glue not at all (the module never draws).
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Loader;

namespace Vitomir.Render.Tests;

/// <summary>
/// Where the line falls for the frame controller:
/// the controller is a library of the Classic
/// module's, <c>Vitomir.Classic.dll</c> — the front end, the game run and its parts, the film screen, the run's start and the loop
/// of runs, the binding layer and the tape, the network game and the Storyteller, the console and the harness, and a
/// place's frame as the module says it — and <b>every type in it</b> takes no SDL type, no type of <c>vitomir-tools</c> and, since
/// <b>No type of the old renderer's glue</b> (<c>Vitomir.Render</c>, whose list emptied:, the module never
/// draws) in its fields, its members' signatures, its locals or the code of its methods (every type, method and field the IL
/// names; lambdas' and iterators' generated types included), and references none of the three assemblies. <b>Nor the platform's
/// renderer</b> (<c>Vitomir.Platform.Render</c>), whose list emptied in 2.0: a still's file is the formats' writer, the
/// 1.1 look it draws through is the API's, its host contract its own of the API's services. Reads the built library beside the
/// program's build (skipped when it is not built); no GPU.
/// </summary>
public class ControllerBoundaryTests
{
    /// <summary>
    /// What the controller may use of the platform's renderer: nothing since 2.0 (a still's file the formats' writer,
    /// the host contract the game's own of the API's host services, the 1.1 look the API's). Kept, empty, so the list only shrinks.
    /// </summary>
    static readonly string[] PlatformRender = [];

    /// <summary>The assemblies of the tools' program, of the old renderer's glue, of the platform's renderer and of SDL, which the controller's library may not even reference.</summary>
    static readonly string[] NotReferenced = ["vitomir-tools", "Vitomir.Render", "Vitomir.Platform.Render", "SDL3-CS"];

    static string? Program()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var tfm = dir.Name;
        var config = dir.Parent?.Name;
        var src = dir.Parent?.Parent?.Parent?.Parent;
        if (src is null || config is null) return null;
        var dll = Path.Combine(src.FullName, "Vitomir.Tools", "bin", config, tfm, "Vitomir.Classic.dll");
        return File.Exists(dll) ? dll : null;
    }

    static bool Watched(Type t, out string name)
    {
        while (t.HasElementType) t = t.GetElementType()!;
        if (t.IsGenericType && !t.IsGenericTypeDefinition) t = t.GetGenericTypeDefinition();
        name = (t.FullName ?? t.Name).Split('`')[0];
        var asm = t.Assembly.GetName().Name ?? "";
        return asm is "SDL3-CS" or "Vitomir.Render" or "Vitomir.Platform.Render" or "vitomir-tools" || t.Namespace == "SDL";
    }

    static IEnumerable<Type> Within(Type t)
    {
        foreach (var x in t.IsGenericType ? t.GetGenericArguments().SelectMany(Within) : []) yield return x;
        if (t.HasElementType) foreach (var x in Within(t.GetElementType()!)) yield return x;
        yield return t;
    }

    static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!).ToDictionary(o => o.Value);

    /// <summary>Returns every type a method's IL names: the tokens of its calls, fields, types and ldtoken, resolved.</summary>
    static IEnumerable<Type> Named(MethodBase m)
    {
        foreach (var member in Members(m))
            switch (member)
            {
                case Type t: yield return t; break;
                case FieldInfo f: yield return f.DeclaringType!; yield return f.FieldType; break;
                case MethodBase mb:
                    yield return mb.DeclaringType!;
                    if (mb is MethodInfo mi) yield return mi.ReturnType;
                    foreach (var p in mb.GetParameters()) yield return p.ParameterType;
                    break;
            }
    }

    /// <summary>Returns every member a method's IL names (its calls, fields, types and ldtoken), resolved.</summary>
    static IEnumerable<MemberInfo> Members(MethodBase m)
    {
        var il = m.GetMethodBody()?.GetILAsByteArray();
        if (il is null) yield break;
        var module = m.Module;
        Type[]? typeArgs = m.DeclaringType is { IsGenericType: true } dt ? dt.GetGenericArguments() : null;
        Type[]? methodArgs = m.IsGenericMethod ? m.GetGenericArguments() : null;
        for (int i = 0; i < il.Length;)
        {
            short value = il[i] == 0xFE ? (short)(0xFE00 | il[i + 1]) : il[i];
            i += il[i] == 0xFE ? 2 : 1;
            var op = Codes[value];
            int size = op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, i),
                _ => 4,
            };
            if (op.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok)
            {
                int token = BitConverter.ToInt32(il, i);
                MemberInfo? member = null;
                try { member = module.ResolveMember(token, typeArgs, methodArgs); } catch (ArgumentException) { }
                if (member is not null) yield return member;
            }
            i += size;
        }
    }

    static Dictionary<string, List<string>> Reach()
    {
        var dll = Program();
        Assert.SkipWhen(dll is null, "vitomir-tools (and with it the controller's library, Vitomir.Classic) is not built beside the tests (build src/Vitomir.Tools/Vitomir.Tools.csproj in the same configuration)");
        var folder = Path.GetDirectoryName(dll)!;
        var context = new AssemblyLoadContext("controller-boundary", isCollectible: true);
        context.Resolving += (c, name) => File.Exists(Path.Combine(folder, name.Name + ".dll")) ? c.LoadFromAssemblyPath(Path.Combine(folder, name.Name + ".dll")) : null;
        try
        {
            var program = context.LoadFromAssemblyPath(dll!);
            var reached = new Dictionary<string, List<string>>();
            void Note(Type? t, string where)
            {
                if (t is null) return;
                foreach (var x in Within(t))
                    if (Watched(x, out var name)) (reached.TryGetValue(name, out var l) ? l : reached[name] = []).Add(where);
            }
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            // Every type of the library: the controller is the whole of it.
            var controller = program.GetTypes().ToList();
            Assert.Contains(controller, t => t.FullName == "Vitomir.Classic.ClassicGame");
            foreach (var r in program.GetReferencedAssemblies())
                if (NotReferenced.Contains(r.Name)) (reached.TryGetValue(r.Name!, out var l) ? l : reached[r.Name!] = []).Add("the assembly's references");
            foreach (var type in controller)
            {
                foreach (var f in type.GetFields(all)) Note(f.FieldType, $"{type.Name}.{f.Name}");
                foreach (var m in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
                {
                    if (m is MethodInfo mi) Note(mi.ReturnType, $"{type.Name}.{m.Name}");
                    foreach (var p in m.GetParameters()) Note(p.ParameterType, $"{type.Name}.{m.Name}");
                    foreach (var local in m.GetMethodBody()?.LocalVariables ?? []) Note(local.LocalType, $"{type.Name}.{m.Name}");
                    foreach (var t in Named(m)) Note(t, $"{type.Name}.{m.Name}");
                }
            }
            return reached;
        }
        finally { context.Unload(); }
    }

    [Fact]
    public void The_controller_reaches_SDL_and_the_renderers_only_through_its_host_and_the_listed_exceptions()
    {
        var reached = Reach();
        var offenders = reached.Where(kv => !PlatformRender.Contains(kv.Key))
                               .Select(kv => $"{kv.Key}: {string.Join(", ", kv.Value.Distinct().Take(6))}").ToList();
        Assert.True(offenders.Count == 0, "the controller reaches past its host:\n" + string.Join("\n", offenders));
    }

    /// <summary>
    /// Classic has no cell world (2.0; the user's Q313): a cooked level of cells is the platform's (its level space, its
    /// renderer, the enhanced game), and the Classic game plays 1.1's levels and converted ones. Neither the engine, the
    /// controller's library nor <c>vitomir-tools</c> carries the cell world's code again: no type of the engine's old cell
    /// namespace, no <c>CellWorlds</c> seam in the controller, no host of one in the tools.
    /// </summary>
    [Fact]
    public void Classic_has_no_cell_world()
    {
        var dll = Program();
        Assert.SkipWhen(dll is null, "vitomir-tools (and with it the controller's library, Vitomir.Classic) is not built beside the tests (build src/Vitomir.Tools/Vitomir.Tools.csproj in the same configuration)");
        var folder = Path.GetDirectoryName(dll)!;
        var context = new AssemblyLoadContext("no-cell-world", isCollectible: true);
        context.Resolving += (c, name) => File.Exists(Path.Combine(folder, name.Name + ".dll")) ? c.LoadFromAssemblyPath(Path.Combine(folder, name.Name + ".dll")) : null;
        try
        {
            string[] Cells(string file) =>
                [.. context.LoadFromAssemblyPath(Path.Combine(folder, file)).GetTypes()
                    .Where(t => t.Namespace == "Vitomir.Engine.Levels.Cells" || t.Name is "CellWorlds" or "CellWorldHost" or "CellWorldPass" or "ICellWorld")
                    .Select(t => t.FullName!)];
            Assert.Empty(Cells("Vitomir.Engine.dll"));
            Assert.Empty(Cells(Path.GetFileName(dll!)));
            Assert.Empty(Cells("vitomir-tools.dll"));
            Assert.Empty(Cells("Vitomir.Render.dll"));
        }
        finally { context.Unload(); }
    }

    [Fact]
    public void Every_listed_exception_is_still_in_use()
    {
        var reached = Reach();
        var stale = PlatformRender.Where(name => !reached.ContainsKey(name)).ToList();
        Assert.True(stale.Count == 0, "listed but no longer reached (take them off the list):\n" + string.Join("\n", stale));
    }
}
