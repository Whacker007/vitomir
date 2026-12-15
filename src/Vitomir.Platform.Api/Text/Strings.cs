// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Text;

/// <summary>
/// One table of visible text: each id's text in one language, from one owner (a module's id, or the program's). A table with no
/// language (<see cref="Language"/> null) holds text in whatever language its files are in, as the original game's string tables
/// do, and is used for every language.
/// </summary>
/// <param name="Name">Its name.</param>
/// <param name="Owner">Its owner: a module's id, or the program's.</param>
/// <param name="Language">Its language, or null for a table with no language (used for every language).</param>
/// <param name="Entries">Each id's text.</param>
public sealed record StringTable(string Name, string Owner, string? Language, IReadOnlyDictionary<string, string> Entries);

/// <summary>An id whose text a later table replaced over an earlier one's (<see cref="IStrings.Override"/>), as reported in the log.</summary>
/// <param name="Id">The text's id.</param>
/// <param name="Language">The language, or null for a table with no language.</param>
/// <param name="Table">The later table, whose text is used.</param>
/// <param name="Over">The earlier table it replaced.</param>
public readonly record struct StringOverride(string Id, string? Language, string Table, string Over)
{
    /// <summary>Returns the override as the log reports it.</summary>
    public override string ToString() => $"strings: {Table} restates {Id}{(Language is null ? "" : $" ({Language})")} over {Over}";
}

/// <summary>
/// The game's visible text by id (a platform service, requested at the services door). Every text a module shows has an id and a
/// text in the game's base language, and may have others. An id is looked up in the language being played, then in the tables with
/// no language, then in the base language. An id found nowhere is shown as itself (<see cref="this[string]"/>), so missing text looks
/// missing and is never blank.
///
/// Tables are added in two ways. <see cref="Add"/> adds only the ids its language doesn't have yet: the first table to define an id
/// keeps it (the original game's rule for its own tables, which a later table can never overwrite). <see cref="Override"/> replaces
/// what is there and records each replacement (<see cref="Overrides"/>), so a module that replaces another's text does so openly, as
/// with every override of a module's data.
/// </summary>
public interface IStrings
{
    /// <summary>The language being played (a language tag, such as <c>en</c> or <c>de</c>).</summary>
    string Language { get; }

    /// <summary>The language every text has, used when a translation is missing.</summary>
    string BaseLanguage { get; }

    /// <summary>Returns the text of <paramref name="id"/>, or null when no table defines it.</summary>
    string? Find(string id);

    /// <summary>Returns the text of <paramref name="id"/>, or the id itself when no table defines it.</summary>
    string this[string id] { get; }

    /// <summary>
    /// Returns the text of <paramref name="id"/> with each <c>{name}</c> replaced by that name's value in <paramref name="values"/>.
    /// A name with no value stays as written, so the gap shows.
    /// </summary>
    string Format(string id, IReadOnlyDictionary<string, string> values) => StringFormat.Fill(this[id], values);

    /// <summary>Adds the ids of a table that its language doesn't define yet; the first table to define an id keeps it.</summary>
    void Add(StringTable table);

    /// <summary>Adds every id of a table, replacing what its language has, and records each replacement.</summary>
    void Override(StringTable table);

    /// <summary>
    /// Removes every table owned by <paramref name="owner"/> (a game's own tables at the end of a run, before the next run adds its
    /// own). Each id is then answered again by the remaining tables, as they were added, in order.
    /// </summary>
    void Withdraw(string owner);

    /// <summary>The tables added so far, in order.</summary>
    IReadOnlyList<StringTable> Tables { get; }

    /// <summary>Every id whose text an <see cref="Override"/> replaced in another table, in order.</summary>
    IReadOnlyList<StringOverride> Overrides { get; }
}

/// <summary>Fills the <c>{name}</c> placeholders in a text.</summary>
[Preview]
public static class StringFormat
{
    /// <summary>
    /// Returns <paramref name="text"/> with each <c>{name}</c> replaced by its value in <paramref name="values"/>. A name with no value
    /// and an unclosed brace are kept as written; the doubled braces <c>{{</c> and <c>}}</c> become a single brace.
    /// </summary>
    public static string Fill(string text, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(values);
        var b = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if ((c == '{' || c == '}') && i + 1 < text.Length && text[i + 1] == c) { b.Append(c); i++; continue; }
            if (c == '{')
            {
                int close = text.IndexOf('}', i + 1);
                if (close > i + 1)
                {
                    var name = text[(i + 1)..close];
                    if (values.TryGetValue(name, out var value)) { b.Append(value); i = close; continue; }
                }
            }
            b.Append(c);
        }
        return b.ToString();
    }
}
