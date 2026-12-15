// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Globalization;
using Vitomir.Engine.Rpg;
using Vitomir.Formats;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The conversations swept: every shipped conversation, down every reply path, played by the Classic game's runner (the
/// platform's <see cref="Dialogue"/>, with 1.1's file read into its model by <see cref="NcoDialogue"/> and 1.1's rules,
/// <see cref="ClassicDialogueRules"/>) on frames of one clock, with the lines left to run and with them skipped as they come. What
/// the script hears (each step reached with its length, each pick, the end with its code), when it hears it and where each path
/// is left waiting must hash to what the game's own runner made of the same sweep before the platform's replaced it. The two were
/// swept against each other, callback for callback and path for path, until then, and the hash was taken from the game's own.
/// </summary>
public sealed class ConversationSweepTests
{
    const int Id = 5, Frame = 16, Depth = 8, MaxPaths = 64;

    /// <summary>
    /// The sweep's hash, as the game's own runner heard it: every conversation's name, each path's picks, its skipping and how
    /// many replies it was left with, then its log, line by line (<see cref="Fnv1a64"/>, UTF-8).
    /// </summary>
    const ulong Heard = 0x5929e84081af8247UL;

    /// <summary>Voices made up from a line's id: four in ten unrecorded (their words counted), the rest recorded, of a length.</summary>
    static ConversationVoice? Voice(string id)
    {
        uint h = Fnv(id);
        int words = 1 + (int)(h % 9);
        string text = string.Join(' ', Enumerable.Repeat("w", words));
        return h % 10 < 4 ? new ConversationVoice(text, 0) : new ConversationVoice(text, 800 + (int)(h % 4000));
    }

    static uint Fnv(string s)
    {
        uint h = 2166136261;
        foreach (char c in s) { h ^= c; h *= 16777619; }
        return h;
    }

    static string F(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Plays <paramref name="talk"/> on frames of 16 ms from 1,000 ms, picking <paramref name="picks"/> in order as it waits and
    /// skipping every Nth frame (0 for none); returns its log and, when it waits with no pick left, how many replies it offers (0 when
    /// it ended).
    /// </summary>
    static (List<string> Log, int Open) Play(NcoConversation talk, IReadOnlyList<int> picks, int skipEvery)
    {
        var log = new List<string>();
        long now = 1000;
        var c = Conversation.Resolve(talk, []);
        c.Flags = ConversationFlag.Callbacks;
        c.Id = Id;
        c.Voices = Voice;
        c.Reached += (id, ev, step, ms, who) => log.Add(F($"{now} reached {id} {ev}.{step} {ms} {who}"));
        c.Chosen += (id, ev, answer, ms, who) => log.Add(F($"{now} chosen {id} {ev} {answer} {ms} {who}"));
        c.Ended += (id, aborted, code) => log.Add(F($"{now} ended {id} {aborted} {code}"));
        c.Start((int)now);
        int picked = 0, frame = 0;
        for (; now < 2_000_000; now += Frame, frame++)
        {
            if (!c.Running) return (log, 0);
            if (c.Waiting && !c.Picked)
            {
                if (picked == picks.Count) return (log, c.Offered.Count);
                Assert.True(c.Pick(picks[picked++], (int)now));
            }
            else if (skipEvery > 0 && frame % skipEvery == 0) c.Skip((int)now);
            c.Tick((int)now);
        }
        throw new InvalidOperationException("a conversation that never ends");
    }

    [Fact]
    public void Every_shipped_conversation_down_every_reply_path_is_heard_as_the_game_s_own_runner_heard_it()
    {
        using var files = Install.Open();
        int conversations = 0, paths = 0, steps = 0;
        var heard = new Fnv1a64();
        foreach (var name in files.List("conversations"))
            foreach (var talk in NcoFile.Read(files.Read(name), name).Conversations)
            {
                conversations++;
                var open = new Queue<List<int>>([[]]);
                int here = 0;
                while (open.Count > 0 && here < MaxPaths)
                {
                    var picks = open.Dequeue();
                    here++;
                    foreach (int skip in new[] { 0, 3 })
                    {
                        var (log, left) = Play(talk, picks, skip);
                        steps += log.Count;
                        heard.Add(F($"{name} [{string.Join(",", picks)}] {skip} {left}"));
                        foreach (var line in log) heard.Add(line);
                        if (skip == 0 && left > 0 && picks.Count < Depth)
                            for (int i = 0; i < left; i++) open.Enqueue([.. picks, i]);
                    }
                }
                paths += here;
            }
        Assert.True(conversations >= 300, $"{conversations} conversations");
        Assert.True(paths > conversations, $"{paths} paths");
        Assert.True(steps > 5_000, $"{steps} callbacks");
        Assert.True(heard.Value == Heard, $"heard {heard.Value:x16} over {conversations} conversations, {paths} paths, {steps} callbacks");
    }
}
