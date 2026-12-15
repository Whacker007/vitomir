// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Vitomir.Platform.Core;

namespace Vitomir.Platform.Saves;

/// <summary>
/// The world's own section of a save (<c>platform:world</c>): its tick, every entity slot, the random streams, the time policy's state, every
/// component store's entries in their order, and the platform's own services (lasting ids, places, timers). A module's services keep their
/// state in sections of their own; a digested service that is neither the platform's nor a save section refuses the save, naming it, since
/// a load without it couldn't go on as the game would have.
///
/// A world is saved between its steps. Loaded into a world its modules built again the same way, it goes on exactly as the saved one
/// would have: the same digests, tick for tick. A component is saved by its public fields; one that holds state elsewhere (a private
/// field, a property) is found and named when saving, since its entry must read back to the same bytes. Events still to be read at the
/// next step aren't kept.
/// </summary>
public sealed class WorldSection(World world) : ISaveSection
{
    public const string SectionName = "platform:world";

    // A component is written by its public fields, and an inline array as a list (KeptJson).
    static JsonSerializerOptions Json => KeptJson.Options;

    static readonly JsonSerializerOptions Out = new() { WriteIndented = true };

    public string Name => SectionName;
    public int Version => 1;
    public bool Optional => false;

    public string Save()
    {
        var (tick, generations, alive, free) = world.KeepEntities();
        var stores = new JsonObject();
        foreach (var s in world.Stores)
        {
            try { stores[TypeName(s.ComponentType)] = (JsonNode)Generic(nameof(KeepStore), s.ComponentType).Invoke(null, [s])!; }
            catch (System.Reflection.TargetInvocationException e) when (e.InnerException is { } inner)
            {
                // Names the component and what went wrong with it (the store's own call is made by reflection).
                throw new InvalidOperationException($"the world's components {s.ComponentType.FullName} could not be kept in the save: {inner.GetType().Name}: {inner.Message}", inner);
            }
        }
        var services = new JsonObject();
        foreach (var d in world.DigestedServices)
        {
            if (d is IKeptState kept) services[TypeName(d.GetType())] = kept.Keep();
            else if (d is not ISaveSection)
                throw new InvalidOperationException($"the service {d.GetType().FullName} is part of the world's digest but keeps its state in no save section; make it one");
        }
        var root = new JsonObject
        {
            ["tick"] = tick,
            ["entities"] = new JsonObject
            {
                ["generations"] = new JsonArray([.. generations.Select(g => (JsonNode)g)]),
                ["alive"] = new JsonArray([.. alive.Select(a => (JsonNode)a)]),
                ["free"] = new JsonArray([.. free.Select(f => (JsonNode)f)]),
            },
            ["random"] = ((IKeptState)world.Random).Keep(),
            ["time"] = new JsonObject
            {
                ["policy"] = world.Time.Name,
                ["state"] = world.Time is IKeptState t ? t.Keep() : null,
            },
            ["stores"] = stores,
            ["services"] = services,
        };
        return root.ToJsonString(Out);
    }

    public void Load(string json, int version)
    {
        var root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!;
        // Everything is checked against the world before any of it changes.
        var problems = new List<string>();
        var savedStores = root["stores"]!.AsObject();
        var mine = world.Stores.ToDictionary(s => TypeName(s.ComponentType), StringComparer.Ordinal);
        foreach (var (name, _) in savedStores) if (!mine.ContainsKey(name)) problems.Add($"the save has components {name}, which this game does not register");
        string policy = root["time"]!["policy"]!.GetValue<string>();
        if (policy != world.Time.Name) problems.Add($"the save keeps its time as \"{policy}\", this game as \"{world.Time.Name}\"");
        var savedServices = root["services"]!.AsObject();
        var services = world.DigestedServices.OfType<IKeptState>().ToDictionary(s => TypeName(s.GetType()), StringComparer.Ordinal);
        foreach (var (name, _) in savedServices) if (!services.ContainsKey(name)) problems.Add($"the save has the service {name}, which this game does not have");
        if (problems.Count > 0) throw new SaveRefusedException(problems);

        var entities = root["entities"]!;
        world.RestoreEntities(root["tick"]!.GetValue<long>(),
            [.. entities["generations"]!.AsArray().Select(n => n!.GetValue<int>())],
            [.. entities["alive"]!.AsArray().Select(n => n!.GetValue<bool>())],
            [.. entities["free"]!.AsArray().Select(n => n!.GetValue<int>())]);
        ((IKeptState)world.Random).Restore(root["random"]!);
        if (world.Time is IKeptState time && root["time"]!["state"] is { } state) time.Restore(state);
        foreach (var (name, entries) in savedStores)
            Generic(nameof(RestoreStore), mine[name].ComponentType).Invoke(null, [mine[name], entries!.AsArray()]);
        foreach (var (name, kept) in savedServices) services[name].Restore(kept!);
    }

    static string TypeName(Type t) => t.FullName ?? t.Name;

    static MethodInfo Generic(string method, Type component) =>
        typeof(WorldSection).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(component);

    static JsonArray KeepStore<T>(Store<T> store) where T : struct
    {
        var array = new JsonArray();
        var entities = store.Entities;
        var data = store.Data;
        for (int i = 0; i < store.Count; i++)
        {
            var node = JsonSerializer.SerializeToNode(data[i], Json);
            if (!RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            {
                var back = node.Deserialize<T>(Json);
                if (!MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in back)).SequenceEqual(MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in data[i]))))
                    throw new InvalidOperationException($"the component {typeof(T).FullName} does not read back from its public fields; its state must be in public fields to be saved");
            }
            array.Add(new JsonObject { ["entity"] = entities[i].Packed.ToString(CultureInfo.InvariantCulture), ["data"] = node });
        }
        return array;
    }

    static void RestoreStore<T>(Store<T> store, JsonArray entries) where T : struct
    {
        foreach (var e in entries)
        {
            var entity = EntityId.FromPacked(ulong.Parse(e!["entity"]!.GetValue<string>(), CultureInfo.InvariantCulture));
            store.Set(entity, e["data"].Deserialize<T>(Json));
        }
    }
}
