// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
//
// The platform API's reference (2.0, the release's second batch; Q291, Q293 (c)): a page a namespace, in Markdown, made from the
// built API assembly and its comments file, for the site (tools/site/build.cs --reference) and the SDK's download.
//
//   dotnet run tools/reference/reference.cs -- [--api <Vitomir.Platform.Api.dll>] [--out <folder>] [--check]
//
// Run from the repository's top folder after a Release build. The API is read by reflection (it references nothing of ours) and
// its comments from the .xml beside it. Written into <folder> (out/reference by default):
//
//   index.md                      the namespaces, each type with its first line, and what "preview" means
//   Vitomir.Platform.<Name>.md    a namespace's types: each one's declaration, its words, and its public members with theirs
//   missing.txt                   every public type and member with no comment, settled ones first
//
// With --check, exit code 1 when a settled (unmarked) type or one of its members has no comment. Exit code 0: written; 2: a
// usage error. No package: the BCL's reflection and XML alone.
#:property Nullable=enable
#:property ImplicitUsings=enable
#:property InvariantGlobalization=true
#:property PublishAot=false

using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

return Reference.Run(args);

static class Reference
{
    const string DefaultApi = "src/Vitomir.Platform.Api/bin/Release/net10.0/Vitomir.Platform.Api.dll";

    public static int Run(string[] args)
    {
        string api = DefaultApi, output = Path.Combine("out", "reference");
        bool check = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--api" when i + 1 < args.Length: api = args[++i]; break;
                case "--out" when i + 1 < args.Length: output = args[++i]; break;
                case "--check": check = true; break;
                default: Console.Error.WriteLine($"reference: unknown switch {args[i]} (--api <dll>, --out <folder>, --check)"); return 2;
            }
        }
        api = Path.GetFullPath(api);
        string xml = Path.ChangeExtension(api, ".xml");
        if (!File.Exists(api) || !File.Exists(xml))
        {
            Console.Error.WriteLine($"reference: {api} and its .xml not found: build the solution in Release first");
            return 2;
        }
        var assembly = Assembly.LoadFrom(api);
        var docs = Docs.Read(xml);
        var types = assembly.GetExportedTypes()
            .Where(t => !t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false))
            .OrderBy(t => t.Namespace, StringComparer.Ordinal).ThenBy(t => Name(t), StringComparer.Ordinal).ToList();
        output = Path.GetFullPath(output);
        if (Directory.Exists(output)) Directory.Delete(output, recursive: true);
        Directory.CreateDirectory(output);

        var missing = new List<(bool Settled, string Id)>();
        var byNamespace = types.GroupBy(t => t.Namespace ?? "").ToList();
        foreach (var ns in byNamespace)
            File.WriteAllText(Path.Combine(output, ns.Key + ".md"), Page(ns.Key, ns.ToList(), docs, missing));
        File.WriteAllText(Path.Combine(output, "index.md"), Index(byNamespace, docs, assembly));
        var ordered = missing.OrderBy(m => m.Settled ? 0 : 1).ThenBy(m => m.Id, StringComparer.Ordinal).ToList();
        File.WriteAllLines(Path.Combine(output, "missing.txt"),
            ordered.Select(m => (m.Settled ? "settled  " : "preview  ") + m.Id));
        int settledMissing = missing.Count(m => m.Settled);
        Console.WriteLine($"reference: {types.Count} types in {byNamespace.Count} namespaces into {output}; "
                          + $"{missing.Count} without a comment ({settledMissing} of them settled)");
        if (check && settledMissing > 0)
        {
            foreach (var m in ordered.Where(m => m.Settled)) Console.Error.WriteLine($"reference: no comment: {m.Id}");
            return 1;
        }
        return 0;
    }

    // ---- the pages -------------------------------------------------------------------------------------------------------

    static string Index(List<IGrouping<string, Type>> namespaces, Docs docs, Assembly assembly)
    {
        var sb = new StringBuilder();
        // The API's own version (PlatformApi.Version, what a manifest's "platform" names), not the release's the assembly carries.
        string version = assembly.GetType("Vitomir.Platform.Modules.PlatformApi")?.GetField("Version")?.GetValue(null)?.ToString()
                         ?? assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";
        sb.AppendLine("# The platform API's reference");
        sb.AppendLine();
        sb.AppendLine($"`Vitomir.Platform.Api` {version}: what a module codes against, made from the API's own comments. A page a namespace;");
        sb.AppendLine("each type with its declaration and its public members.");
        sb.AppendLine();
        sb.AppendLine("**Preview** marks the parts most likely to change. We do our best to keep every part of the API working from one version to");
        sb.AppendLine("the next, but the platform is young and we cannot promise how everything ends up; a module that uses a preview part is told");
        sb.AppendLine("so when it loads (and by `--check-modules`). A removed or changed member is a new major version, so a module built for an older");
        sb.AppendLine("one is refused with a reason rather than failing strangely.");
        sb.AppendLine();
        foreach (var ns in namespaces)
        {
            sb.AppendLine($"## [{ns.Key}]({ns.Key}.md)");
            sb.AppendLine();
            foreach (var t in ns)
            {
                string first = FirstSentence(docs.Summary(Ids.Of(t)));
                sb.AppendLine($"- [`{Name(t)}`]({ns.Key}.md#{Anchor(t)}){(IsPreview(t) ? " *(preview)*" : "")}{(first.Length > 0 ? " — " + first : "")}");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    static string Page(string ns, List<Type> types, Docs docs, List<(bool, string)> missing)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {ns}");
        sb.AppendLine();
        sb.AppendLine("[The reference](index.md)");
        sb.AppendLine();
        foreach (var t in types)
        {
            bool preview = IsPreview(t);
            sb.AppendLine($"## {Name(t)}{(preview ? " *(preview)*" : "")} {{#{Anchor(t)}}}");
            sb.AppendLine();
            sb.AppendLine("```csharp");
            sb.AppendLine(Declaration(t));
            sb.AppendLine("```");
            sb.AppendLine();
            string id = Ids.Of(t);
            if (docs.Has(id)) Words(sb, docs, id);
            else missing.Add((!preview, id));
            var members = Members(t).ToList();
            if (members.Count == 0) continue;
            sb.AppendLine("| Member | |");
            sb.AppendLine("|---|---|");
            foreach (var m in members)
            {
                string mid = Ids.Of(m);
                bool memberPreview = preview || IsPreview(m);
                bool implicitConstructor = m is ConstructorInfo { } ctor && ctor.GetParameters().Length == 0 && !docs.Has(mid);
                if (!docs.Has(mid) && !implicitConstructor && !(t.IsEnum || IsRecordPart(t, m) && docs.Param(Ids.Of(t), m.Name).Length > 0))
                    missing.Add((!memberPreview, mid));
                string said = docs.Summary(mid);
                bool primary = m is ConstructorInfo && said == docs.Summary(id) && said.Length > 0;
                if (primary) said = "Its own constructor, as declared (its parameters are described above).";
                if (said.Length == 0 && IsRecordPart(t, m)) said = docs.Param(Ids.Of(t), m.Name);
                if (said.Length == 0) said = Inherited(t, m, docs);
                string mark = !preview && memberPreview ? " *(preview)*" : "";
                sb.AppendLine($"| `{Cell(Signature(m))}`{mark} | {Cell(Inline(said))}{(primary ? "" : Cell(Extra(docs, mid)))} |");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    static void Words(StringBuilder sb, Docs docs, string id)
    {
        string summary = docs.Summary(id);
        if (summary.Length > 0) { sb.AppendLine(Block(summary)); sb.AppendLine(); }
        foreach (var (name, text) in docs.Params(id)) sb.AppendLine($"- `{name}`: {Inline(text)}");
        if (docs.Params(id).Any()) sb.AppendLine();
        string remarks = docs.Element(id, "remarks");
        if (remarks.Length > 0) { sb.AppendLine(Block(remarks)); sb.AppendLine(); }
    }

    /// <summary>
    /// The words of the interface member a member implements (its <c>inheritdoc</c>, or none of its own), or of the member it
    /// overrides; empty when there are none.
    /// </summary>
    static string Inherited(Type t, MemberInfo m, Docs docs)
    {
        MethodInfo? method = m switch { MethodInfo mi => mi, PropertyInfo p => p.GetMethod ?? p.SetMethod, _ => null };
        if (method is null || t.IsInterface) return "";
        foreach (var i in t.GetInterfaces())
        {
            var map = t.GetInterfaceMap(i);
            int at = Array.IndexOf(map.TargetMethods, method);
            if (at < 0) continue;
            var target = map.InterfaceMethods[at];
            MemberInfo implemented = m is PropertyInfo prop ? i.GetProperty(prop.Name) ?? (MemberInfo)target : target;
            string said = docs.Summary(Ids.Of(implemented));
            if (said.Length > 0) return said;
        }
        if (method.GetBaseDefinition() is { } b && b != method && b.DeclaringType is { } d && d.Assembly == t.Assembly)
            return docs.Summary(Ids.Of(m is PropertyInfo p2 ? d.GetProperty(p2.Name) ?? (MemberInfo)b : b));
        return "";
    }

    /// <summary>A member's parameters and what it returns, after its summary in the table.</summary>
    static string Extra(Docs docs, string id)
    {
        var parts = new List<string>();
        foreach (var (name, text) in docs.Params(id)) parts.Add($"`{name}`: {Inline(text)}");
        string returns = docs.Element(id, "returns");
        if (returns.Length > 0) parts.Add("Returns " + Inline(returns));
        return parts.Count == 0 ? "" : "<br>" + string.Join("<br>", parts);
    }

    static string Cell(string s) => s.Replace("|", "\\|").Replace("\n", " ");

    // ---- what is listed --------------------------------------------------------------------------------------------------

    static bool IsPreview(MemberInfo m) => m.GetCustomAttributesData().Any(a => a.AttributeType.Name == "PreviewAttribute")
                                           || m.DeclaringType is { } d && IsPreview(d);

    const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    static IEnumerable<MemberInfo> Members(Type t)
    {
        bool record = t.GetMethod("<Clone>$") is not null || t.IsValueType && t.GetMethod("PrintMembers", BindingFlags.NonPublic | BindingFlags.Instance) is not null;
        var all = t.GetMembers(Declared).Where(m => Visible(m) && !Hidden(m, t, record));
        int Rank(MemberInfo m) => m switch
        {
            FieldInfo { IsLiteral: true } => 0, ConstructorInfo => 1, FieldInfo => 2, PropertyInfo => 3, EventInfo => 4, MethodInfo => 5, _ => 6,
        };
        return all.OrderBy(Rank).ThenBy(m => t.IsEnum ? 0 : 1).ThenBy(m => t.IsEnum ? EnumOrder(m) : 0)
                  .ThenBy(m => m.Name, StringComparer.Ordinal).ThenBy(m => Signature(m), StringComparer.Ordinal);
    }

    static long EnumOrder(MemberInfo m) => m is FieldInfo { IsLiteral: true } f ? Convert.ToInt64(f.GetRawConstantValue()) : 0;

    static bool Visible(MemberInfo m) => m switch
    {
        FieldInfo f => f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly,
        MethodBase b => b.IsPublic || b.IsFamily || b.IsFamilyOrAssembly,
        PropertyInfo p => p.GetAccessors(true).Any(a => a.IsPublic || a.IsFamily || a.IsFamilyOrAssembly),
        EventInfo e => e.AddMethod is { } add && (add.IsPublic || add.IsFamily),
        Type => false,                                           // nested types have their own sections
        _ => false,
    };

    /// <summary>What a reader is not shown: accessors, the compiler's record members, an enum's value field.</summary>
    static bool Hidden(MemberInfo m, Type t, bool record)
    {
        if (m.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false) && m is not PropertyInfo) return true;
        if (m is MethodInfo mi && (mi.IsSpecialName && !mi.Name.StartsWith("op_", StringComparison.Ordinal))) return true;
        if (t.IsEnum && m is FieldInfo { IsSpecialName: true }) return true;
        if (m is MethodInfo d && d.Name == "Deconstruct" && record) return true;
        if (record && m.Name is "EqualityContract" or "<Clone>$" or "PrintMembers" or "Equals" or "GetHashCode" or "ToString"
                or "op_Equality" or "op_Inequality") return true;
        if (record && m is ConstructorInfo c && c.GetParameters() is [{ } only] && only.ParameterType == t) return true;   // the copy constructor
        return false;
    }

    /// <summary>A record's positional property, described by its type's own <c>param</c>.</summary>
    static bool IsRecordPart(Type t, MemberInfo m) => m is PropertyInfo && t.GetConstructors().Any(c => c.GetParameters().Any(p => p.Name == m.Name));

    // ---- C# as written ---------------------------------------------------------------------------------------------------

    static readonly NullabilityInfoContext Nulls = new();

    static string Declaration(Type t)
    {
        var sb = new StringBuilder("public ");
        bool record = t.GetMethod("<Clone>$") is not null || t.IsValueType && t.GetMethod("PrintMembers", BindingFlags.NonPublic | BindingFlags.Instance) is not null;
        if (t.IsEnum) sb.Append("enum ");
        else if (t.IsInterface) sb.Append("interface ");
        else if (typeof(Delegate).IsAssignableFrom(t.BaseType))
        {
            var invoke = t.GetMethod("Invoke")!;
            return $"public delegate {TypeName(invoke.ReturnType, Nulls.Create(invoke.ReturnParameter))} {Name(t)}({Parameters(invoke)});";
        }
        else if (t.IsValueType) sb.Append(t.IsDefined(typeof(System.Runtime.CompilerServices.IsReadOnlyAttribute), false) ? "readonly " : "")
                                  .Append(record ? "record struct " : "struct ");
        else sb.Append(t.IsAbstract && t.IsSealed ? "static " : t.IsAbstract ? "abstract " : t.IsSealed ? "sealed " : "").Append(record ? "record " : "class ");
        sb.Append(Name(t));
        var bases = new List<string>();
        if (t.IsEnum) { var u = Enum.GetUnderlyingType(t); if (u != typeof(int)) bases.Add(TypeName(u)); }
        else
        {
            if (t.BaseType is { } b && b != typeof(object) && b != typeof(ValueType) && !t.IsEnum) bases.Add(TypeName(b));
            var inherited = t.BaseType?.GetInterfaces() ?? [];
            foreach (var i in t.GetInterfaces().Except(inherited).Where(i => i.IsPublic || i.IsNestedPublic)
                                .Where(i => !(record && i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEquatable<>))))
                bases.Add(TypeName(i));
        }
        if (bases.Count > 0) sb.Append(" : ").Append(string.Join(", ", bases));
        return sb.ToString();
    }

    static string Signature(MemberInfo m)
    {
        switch (m)
        {
            case FieldInfo { IsLiteral: true } f when f.DeclaringType!.IsEnum:
                return $"{f.Name} = {Convert.ToInt64(f.GetRawConstantValue())}";
            case FieldInfo f:
                string mods = f.IsLiteral ? "const " : (f.IsStatic ? "static " : "") + (f.IsInitOnly ? "readonly " : "");
                string value = f.IsLiteral ? " = " + Literal(f.GetRawConstantValue()) : "";
                return $"{mods}{TypeName(f.FieldType, Nulls.Create(f))} {f.Name}{value}";
            case ConstructorInfo c:
                return $"{Name(c.DeclaringType!)}({Parameters(c)})";
            case PropertyInfo p:
            {
                var get = p.GetMethod is { } g && (g.IsPublic || g.IsFamily) ? "get; " : "";
                var setter = p.SetMethod;
                string set = setter is not null && (setter.IsPublic || setter.IsFamily)
                    ? (setter.ReturnParameter.GetRequiredCustomModifiers().Any(x => x.Name == "IsExternalInit") ? "init; " : "set; ") : "";
                bool isStatic = (p.GetMethod ?? p.SetMethod)!.IsStatic;
                var index = p.GetIndexParameters();
                string name = index.Length > 0 ? $"this[{string.Join(", ", index.Select(Parameter))}]" : p.Name;
                string required = p.IsDefined(typeof(System.Runtime.CompilerServices.RequiredMemberAttribute), false) ? "required " : "";
                return $"{(isStatic ? "static " : "")}{required}{TypeName(p.PropertyType, Nulls.Create(p))} {name} {{ {get}{set}}}";
            }
            case EventInfo e:
                return $"event {TypeName(e.EventHandlerType!, Nulls.Create(e))} {e.Name}";
            case MethodInfo mi:
            {
                string gen = mi.IsGenericMethodDefinition ? "<" + string.Join(", ", mi.GetGenericArguments().Select(a => a.Name)) + ">" : "";
                string mod = mi.IsStatic ? "static " : mi.DeclaringType!.IsInterface ? (mi.IsAbstract ? "" : "default ") : mi.IsAbstract ? "abstract " : mi.IsVirtual && !mi.IsFinal && mi.GetBaseDefinition() == mi ? "virtual " : "";
                string name = mi.Name.StartsWith("op_", StringComparison.Ordinal) ? "operator " + Operator(mi.Name) : mi.Name;
                return $"{mod}{TypeName(mi.ReturnType, Nulls.Create(mi.ReturnParameter))} {name}{gen}({Parameters(mi)})";
            }
        }
        return m.Name;
    }

    static string Operator(string name) => name switch
    {
        "op_Implicit" => "implicit", "op_Explicit" => "explicit", "op_Addition" => "+", "op_Subtraction" => "-",
        "op_Multiply" => "*", "op_Division" => "/", "op_Equality" => "==", "op_Inequality" => "!=", "op_LessThan" => "<",
        "op_GreaterThan" => ">", "op_LessThanOrEqual" => "<=", "op_GreaterThanOrEqual" => ">=", "op_UnaryNegation" => "-",
        "op_BitwiseOr" => "|", "op_BitwiseAnd" => "&", _ => name[3..],
    };

    static string Parameters(MethodBase m) => string.Join(", ", m.GetParameters().Select(Parameter));

    static string Parameter(ParameterInfo p)
    {
        var type = p.ParameterType;
        string prefix = "";
        if (type.IsByRef)
        {
            prefix = p.IsOut ? "out " : p.IsIn || p.IsDefined(typeof(System.Runtime.CompilerServices.IsReadOnlyAttribute), false) ? "in " : "ref ";
            type = type.GetElementType()!;
        }
        if (p.IsDefined(typeof(ParamArrayAttribute), false)) prefix += "params ";
        string text = $"{prefix}{TypeName(type, p.ParameterType.IsByRef ? null : Nulls.Create(p))} {p.Name}";
        if (p.HasDefaultValue) text += " = " + Literal(p.DefaultValue);
        return text;
    }

    static string Literal(object? value) => value switch
    {
        null => "null", string s => "\"" + s + "\"", bool b => b ? "true" : "false", char c => $"'{c}'",
        float f => f.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "f",
        double d => d.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        IFormattable n => n.ToString(null, System.Globalization.CultureInfo.InvariantCulture), _ => value.ToString() ?? "",
    };

    static readonly Dictionary<Type, string> Aliases = new()
    {
        [typeof(void)] = "void", [typeof(bool)] = "bool", [typeof(byte)] = "byte", [typeof(sbyte)] = "sbyte", [typeof(short)] = "short",
        [typeof(ushort)] = "ushort", [typeof(int)] = "int", [typeof(uint)] = "uint", [typeof(long)] = "long", [typeof(ulong)] = "ulong",
        [typeof(float)] = "float", [typeof(double)] = "double", [typeof(decimal)] = "decimal", [typeof(char)] = "char",
        [typeof(string)] = "string", [typeof(object)] = "object", [typeof(nint)] = "nint", [typeof(nuint)] = "nuint",
    };

    static string TypeName(Type t, NullabilityInfo? n = null)
    {
        string q = n is { ReadState: NullabilityState.Nullable } && !t.IsValueType ? "?" : "";
        if (Aliases.TryGetValue(t, out var alias)) return alias + q;
        if (t.IsGenericParameter) return t.Name + q;
        if (t.IsArray) return TypeName(t.GetElementType()!, n?.ElementType) + "[" + new string(',', t.GetArrayRank() - 1) + "]" + q;
        if (t.IsPointer) return TypeName(t.GetElementType()!) + "*";
        if (t.IsByRef) return TypeName(t.GetElementType()!);
        if (Nullable.GetUnderlyingType(t) is { } under) return TypeName(under) + "?";
        if (t.IsGenericType)
        {
            var args = t.GetGenericArguments();
            var argNulls = n?.GenericTypeArguments;
            string Arg(int i) => TypeName(args[i], argNulls is { Length: var len } && i < len ? argNulls[i] : null);
            if (t.FullName?.StartsWith("System.ValueTuple`", StringComparison.Ordinal) == true || t.Name.StartsWith("ValueTuple`", StringComparison.Ordinal))
                return "(" + string.Join(", ", args.Select((_, i) => Arg(i))) + ")" + q;
            return Name(t, withArgs: false) + "<" + string.Join(", ", args.Select((_, i) => Arg(i))) + ">" + q;
        }
        return Name(t) + q;
    }

    /// <summary>A type's name as its namespace's page shows it: an outer type's name before a nested one's, a generic one's parameters.</summary>
    static string Name(Type t, bool withArgs = true)
    {
        string name = t.Name;
        int tick = name.IndexOf('`');
        if (tick >= 0) name = name[..tick];
        if (withArgs && t.IsGenericTypeDefinition)
        {
            var own = t.GetGenericArguments().Skip(t.DeclaringType?.GetGenericArguments().Length ?? 0).Select(a => a.Name).ToList();
            if (own.Count > 0) name += "<" + string.Join(", ", own) + ">";
        }
        return t.IsNested && t.DeclaringType is { } outer ? Name(outer, withArgs) + "." + name : name;
    }

    static string Anchor(Type t) => Regex.Replace(Name(t, withArgs: false).ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');

    // ---- the comments' words -----------------------------------------------------------------------------------------------

    /// <summary>The first sentence of a summary, for the index: up to the first full stop followed by a space, at most 160 characters.</summary>
    static string FirstSentence(string summary)
    {
        string flat = Inline(summary);
        var m = Regex.Match(flat, @"^(.+?[.!?])(\s|$)");
        string first = m.Success ? m.Groups[1].Value : flat;
        return first.Length > 160 ? first[..157] + "…" : first;
    }

    /// <summary>A comment's words on one line (a table's cell, the index).</summary>
    static string Inline(string text) => Regex.Replace(text.Replace("\n\n", " "), @"\s+", " ").Trim();

    /// <summary>A comment's words as paragraphs (a type's own text).</summary>
    static string Block(string text) => string.Join("\n\n", text.Split("\n\n").Select(p => Regex.Replace(p, @"[ \t]*\n[ \t]*", " ").Trim()).Where(p => p.Length > 0));

    sealed class Docs
    {
        readonly Dictionary<string, XElement> members = new(StringComparer.Ordinal);

        public static Docs Read(string path)
        {
            var docs = new Docs();
            foreach (var m in XDocument.Load(path).Descendants("member"))
                if (m.Attribute("name")?.Value is { } name) docs.members[name] = m;
            return docs;
        }

        public bool Has(string id) => members.TryGetValue(id, out var m) && (m.Element("summary") is { } s && Text(s).Length > 0 || m.Element("inheritdoc") is not null);

        public string Summary(string id) => Element(id, "summary");

        public string Element(string id, string name) => members.TryGetValue(id, out var m) && m.Element(name) is { } e ? Text(e) : "";

        public IEnumerable<(string Name, string Text)> Params(string id) =>
            members.TryGetValue(id, out var m) ? m.Elements("param").Select(p => (p.Attribute("name")?.Value ?? "", Text(p))) : [];

        public string Param(string typeId, string name) =>
            members.TryGetValue(typeId, out var m) ? m.Elements("param").Where(p => p.Attribute("name")?.Value == name).Select(Text).FirstOrDefault() ?? "" : "";

        /// <summary>A comment element as Markdown: <c>code</c>, <c>see</c> by its last name, <c>b</c> and <c>i</c>, lists as items, paragraphs apart.</summary>
        static string Text(XElement e)
        {
            var sb = new StringBuilder();
            foreach (var node in e.Nodes()) Node(sb, node);
            return Regex.Replace(sb.ToString(), @"\n{3,}", "\n\n").Trim();
        }

        static void Node(StringBuilder sb, XNode node)
        {
            switch (node)
            {
                case XText t: sb.Append(t.Value); break;
                case XElement x:
                    switch (x.Name.LocalName)
                    {
                        case "c": sb.Append('`').Append(x.Value).Append('`'); break;
                        case "code": sb.Append("\n\n```\n").Append(x.Value.Trim('\n')).Append("\n```\n\n"); break;
                        case "see" or "seealso":
                            string? target = x.Attribute("cref")?.Value ?? x.Attribute("langword")?.Value ?? x.Attribute("href")?.Value;
                            sb.Append('`').Append(x.Value.Length > 0 ? x.Value : Short(target ?? "")).Append('`');
                            break;
                        case "paramref" or "typeparamref": sb.Append('`').Append(x.Attribute("name")?.Value).Append('`'); break;
                        case "b" or "strong": sb.Append("**"); Children(sb, x); sb.Append("**"); break;
                        case "i" or "em": sb.Append('*'); Children(sb, x); sb.Append('*'); break;
                        case "para" or "br": sb.Append("\n\n"); Children(sb, x); sb.Append("\n\n"); break;
                        case "list": sb.Append("\n\n"); foreach (var item in x.Elements("item")) { sb.Append("- "); Children(sb, item); sb.Append('\n'); } sb.Append('\n'); break;
                        case "term" or "description": Children(sb, x); sb.Append(' '); break;
                        default: Children(sb, x); break;
                    }
                    break;
            }
        }

        static void Children(StringBuilder sb, XElement x) { foreach (var n in x.Nodes()) Node(sb, n); }

        /// <summary>A cref's last name: <c>T:A.B.C</c> is C; <c>M:A.B.C(System.Int32)</c> is B.C.</summary>
        static string Short(string cref)
        {
            string s = cref.Length > 2 && cref[1] == ':' ? cref[2..] : cref;
            int paren = s.IndexOf('(');
            if (paren >= 0) s = s[..paren];
            var parts = s.Split('.');
            bool member = cref.Length > 2 && cref[1] == ':' && cref[0] != 'T';
            string last = member && parts.Length >= 2 ? parts[^2] + "." + parts[^1] : parts[^1];
            return Regex.Replace(last.Replace("#ctor", "new"), "`+[0-9]+", "");
        }
    }

    // ---- the comments' ids (the compiler's own form) --------------------------------------------------------------------

    static class Ids
    {
        public static string Of(Type t) => "T:" + TypeId(t);

        public static string Of(MemberInfo m) => m switch
        {
            Type t => Of(t),
            FieldInfo f => "F:" + TypeId(f.DeclaringType!) + "." + f.Name,
            PropertyInfo p => "P:" + TypeId(p.DeclaringType!) + "." + p.Name + Args(p.GetIndexParameters(), [], []),
            EventInfo e => "E:" + TypeId(e.DeclaringType!) + "." + e.Name,
            ConstructorInfo c => "M:" + TypeId(c.DeclaringType!) + "." + (c.IsStatic ? "#cctor" : "#ctor") + Args(c.GetParameters(), c.DeclaringType!.GetGenericArguments(), []),
            MethodInfo mi => "M:" + TypeId(mi.DeclaringType!) + "." + mi.Name
                             + (mi.IsGenericMethodDefinition ? "``" + mi.GetGenericArguments().Length : "")
                             + Args(mi.GetParameters(), mi.DeclaringType!.GetGenericArguments(), mi.IsGenericMethodDefinition ? mi.GetGenericArguments() : [])
                             + (mi.Name is "op_Implicit" or "op_Explicit" ? "~" + ParamId(mi.ReturnType, mi.DeclaringType!.GetGenericArguments(), []) : ""),
            _ => m.Name,
        };

        static string TypeId(Type t) => (t.IsNested ? TypeId(t.DeclaringType!) + "." : t.Namespace is { Length: > 0 } ns ? ns + "." : "") + t.Name;

        static string Args(ParameterInfo[] ps, Type[] typeArgs, Type[] methodArgs) =>
            ps.Length == 0 ? "" : "(" + string.Join(",", ps.Select(p => ParamId(p.ParameterType, typeArgs, methodArgs))) + ")";

        static string ParamId(Type t, Type[] typeArgs, Type[] methodArgs)
        {
            if (t.IsByRef) return ParamId(t.GetElementType()!, typeArgs, methodArgs) + "@";
            if (t.IsPointer) return ParamId(t.GetElementType()!, typeArgs, methodArgs) + "*";
            if (t.IsArray) return ParamId(t.GetElementType()!, typeArgs, methodArgs) + (t.GetArrayRank() == 1 ? "[]" : "[" + string.Join(",", Enumerable.Repeat("0:", t.GetArrayRank())) + "]");
            if (t.IsGenericParameter)
                return t.DeclaringMethod is not null ? "``" + t.GenericParameterPosition : "`" + t.GenericParameterPosition;
            if (t.IsGenericType)
            {
                var def = t.GetGenericTypeDefinition();
                string name = (def.IsNested ? ParamId(def.DeclaringType!, typeArgs, methodArgs) + "." : def.Namespace + ".") + def.Name[..def.Name.IndexOf('`')];
                return name + "{" + string.Join(",", t.GetGenericArguments().Select(a => ParamId(a, typeArgs, methodArgs))) + "}";
            }
            return t.IsNested ? ParamId(t.DeclaringType!, typeArgs, methodArgs) + "." + t.Name : t.Namespace + "." + t.Name;
        }
    }
}
