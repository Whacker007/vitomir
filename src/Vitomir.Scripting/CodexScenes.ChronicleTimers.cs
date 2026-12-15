// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The chronicle's own scripts as 1.1 has them: objects with a GUID of their own, whose timers fire wherever the party is,
// go with the party from place to place, and are kept in a save.
//
// 1.1's SetTimer finds the script by its GUID in its instance hash and puts a timer on the one global list; the
// list's tick fires a timer whose script has no thing whatever place the party is in, and the save writes the whole
// list. No shipped chronicle script sets a timer, so Vitomir
// made its chronicle objects with no GUID, and a timer one set was put on the list under GUID 0 and dropped when it came
// due. Age of Redemption's `AoRSystemChronicle` sets them: its `advance` (the console's `advance`, the cheat that skips
// the story ahead) runs `Step`, which puts the party right over timers.
using Vitomir.Engine.Save;

namespace Vitomir.Scripting;

public sealed partial class CodexScenes
{
    /// <summary>
    /// Vitomir's own: the chronicle scripts' GUIDs, apart from the things' and the places' scripts' (which count up from
    /// <see cref="ScriptGuidBase"/>), so giving the chronicle's objects one moves no other script's number.
    /// </summary>
    public const int ChronicleGuidBase = 0x7f000000;

    /// <summary>Each chronicle script's GUID, by class; the same class has the same GUID for the whole run.</summary>
    readonly Dictionary<string, int> chronicleGuids = new(StringComparer.Ordinal);

    /// <summary>The chronicle timers a load kept, put back when the chronicle's scripts are restored (<see cref="RestoreChronicle"/>).</summary>
    IReadOnlyList<TimerSave>? armedChronicleTimers;

    /// <summary>A chronicle script made with its GUID, or the one already made; null when the class will not instantiate.</summary>
    object? ChronicleObject(string name)
    {
        if (chronicles.TryGetValue(name, out var obj)) return obj;
        if (!chronicleGuids.TryGetValue(name, out int guid)) chronicleGuids[name] = guid = ChronicleGuidBase + chronicleGuids.Count;
        try { obj = runtime.NewScript(name, guid, []); }
        catch (ScriptException) { return null; }
        chronicles[name] = obj;
        return obj;
    }

    /// <summary>The chronicle script a GUID is, by class and object, or null.</summary>
    (string Name, object Script)? ChronicleOf(int guid)
    {
        if (guid < ChronicleGuidBase) return null;
        foreach (var (name, g) in chronicleGuids)
            if (g == guid && chronicles.TryGetValue(name, out var obj)) return (name, obj);
        return null;
    }

    bool IsChronicleScript(int guid) => ChronicleOf(guid) is not null;

    /// <inheritdoc/>
    public List<TimerSave> SaveChronicleTimers()
    {
        var saved = new List<TimerSave>();
        foreach (var t in timers)
            if (ChronicleOf(t.Guid) is { } c) saved.Add(Kept(c.Name, t, (float)(t.At - now)));
        foreach (var (t, left) in carriedTimers)
            if (ChronicleOf(t.Guid) is { } c) saved.Add(Kept(c.Name, t, left));
        return saved;

        static TimerSave Kept(string name, Pending t, float left) => new()
        {
            Script = name, Id = t.Id, InMs = (int)Math.Round(left * 1000.0), Args = [t.A, t.B, t.C, t.D],
        };
    }

    /// <inheritdoc/>
    public void ArmChronicleTimers(IReadOnlyList<TimerSave> saved) => armedChronicleTimers = saved;

    /// <summary>The chronicle timers a load kept, on the clock of the place the load comes back to.</summary>
    void RestoreChronicleTimers()
    {
        if (armedChronicleTimers is not { } saved) return;
        armedChronicleTimers = null;
        foreach (var t in saved)
        {
            if (ChronicleObject(t.Script) is null || !chronicleGuids.TryGetValue(t.Script, out int guid))
            {
                Engine.Log($"a saved timer belongs to the chronicle script {t.Script}, which this chronicle does not make");
                continue;
            }
            var a = t.Args.Length >= 4 ? t.Args : [.. t.Args, .. new float[4 - t.Args.Length]];
            timers.Add(new Pending(now + t.InMs / 1000f, guid, t.Id, a[0], a[1], a[2], a[3]));
        }
    }
}
