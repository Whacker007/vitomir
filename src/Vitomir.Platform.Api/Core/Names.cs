// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json.Nodes;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// A word a component refers to (a model's file, a motion set), held as its number in the world's <see cref="NameTable"/> so the
/// component stays plain data: digested by its bytes and saved by its fields. 0 is the empty word.
/// </summary>
/// <param name="Number">Its number in the world's name table (0: the empty word).</param>
public readonly record struct NameId(int Number)
{
    /// <summary>The empty word.</summary>
    public static NameId Empty => default;

    /// <summary>Whether this is the empty word.</summary>
    public bool IsEmpty => Number == 0;

    /// <summary>Returns the id as traces write it: <c>n</c> followed by its number.</summary>
    public override string ToString() => $"n{Number}";
}

/// <summary>
/// The world's words: each word its components refer to (<see cref="NameId"/>), stored once and numbered in the order first asked
/// for, with 0 as the empty word. Once given, a number stands for its word for the life of the world. A world that needs a table
/// registers one (<c>WorldBuilder.Service(new NameTable())</c>); it is part of the world's digest and its save.
/// </summary>
public sealed class NameTable : IDigestedService, IKeptState
{
    readonly List<string> words = [""];
    readonly Dictionary<string, int> numbers = new(StringComparer.Ordinal) { [""] = 0 };

    JsonNode IKeptState.Keep() => new JsonArray([.. words.Skip(1).Select(w => (JsonNode)w)]);

    void IKeptState.Restore(JsonNode state)
    {
        words.Clear();
        numbers.Clear();
        words.Add("");
        numbers[""] = 0;
        foreach (var w in state.AsArray()) Add(w!.GetValue<string>());
    }

    /// <summary>How many words the table holds, the empty one included.</summary>
    public int Count => words.Count;

    /// <summary>Returns a word's number, assigning one the first time it is asked for.</summary>
    public NameId Of(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        return numbers.TryGetValue(word, out int n) ? new NameId(n) : Add(word);
    }

    /// <summary>Looks up a word's number if the table holds it (adds nothing).</summary>
    public bool TryFind(string word, out NameId id)
    {
        ArgumentNullException.ThrowIfNull(word);
        bool found = numbers.TryGetValue(word, out int n);
        id = new NameId(n);
        return found;
    }

    /// <summary>Returns the word a number stands for; throws for a number the table never gave out.</summary>
    public string Text(NameId id) =>
        (uint)id.Number < (uint)words.Count ? words[id.Number]
            : throw new ArgumentOutOfRangeException(nameof(id), $"{id} is not a number this table gave (it holds {words.Count})");

    /// <inheritdoc/>
    public void Digest(ref Fnv1a64 hash)
    {
        hash.Add(words.Count);
        foreach (var w in words) { hash.Add(w.Length); hash.Add(w); }
    }

    NameId Add(string word)
    {
        if (numbers.ContainsKey(word)) throw new InvalidOperationException($"the word \"{word}\" is in the table twice");
        int n = words.Count;
        words.Add(word);
        numbers[word] = n;
        return new NameId(n);
    }
}
