// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// A diagnostic of ours: a character that moves without walking, said in the log. 1.1 has nothing like it.
using System.Numerics;
using Vitomir.Engine.World;

namespace Vitomir.Engine.Diagnostics;

/// <summary>
/// **The slide watch** (ours, a diagnostic; the network test of 2026-12-04, where a player's character slid in its standing
/// pose on both machines and nothing in either log said why). Every half second of the place's clock it looks at the characters
/// it is given — in a network game the players' characters — and a character that went more than <see cref="Distance"/> units
/// while its body was **not walking** is said in the log once, when it starts, with what is on its two channels, the walk
/// animation's rate and whether its frame moved, and its walker's own word; and once more when it walks or stands again, with how
/// long it lasted. Not walking means: the motion channel holds no walk, run or limp (`stand`, `idle`, `talk`…), or the walk there
/// is frozen (its frame did not move), or an action is over it — **the same one for the whole half second** (the channel
/// it began with is the one it ends with), so a character that stops during the look, whose stand began inside it, is not
/// counted (the 1.2.0 test's first watch counted every stop). Nothing is changed; the line is the only effect.
/// </summary>
public sealed class SlideWatch
{
    /// <summary>How often a character is looked at, in the place's milliseconds.</summary>
    public const int EveryMs = 500;

    /// <summary>How far a character must have gone in that time to be counted as moving: under a third of the walk's 115 a second.</summary>
    public const float Distance = 20f;

    sealed class Seen
    {
        public Vector3 At;
        public int AtMs;
        public float Frame = float.NaN;
        public Anim.ThingAnimation.Channel? Motion, Action;
        public int SlidingSinceMs = -1;
        public int Times;
    }

    readonly Dictionary<WorldThing, Seen> seen = new(ReferenceEqualityComparer.Instance);
    readonly Action<string> say;

    public SlideWatch(Action<string> say) => this.say = say;

    /// <summary>How many slides it has said, all told.</summary>
    public int Said { get; private set; }

    /// <summary>
    /// One look, at the place's clock <paramref name="nowMs"/>, at <paramref name="things"/> with how each is named in the log and
    /// whose walk drives it on this machine (<paramref name="whose"/>: "this machine's", "the host's"...).
    /// </summary>
    public void Look(int nowMs, IEnumerable<(WorldThing Thing, string Name, string Whose)> things)
    {
        foreach (var (t, name, whose) in things)
        {
            if (!t.InWorld || t.Animation is not { } anim) { seen.Remove(t); continue; }
            if (!seen.TryGetValue(t, out var s))
            {
                var fresh = new Seen();
                Reset(fresh, t, nowMs);
                seen[t] = fresh;
                continue;
            }
            int span = nowMs - s.AtMs;
            if (span < EveryMs) continue;
            if (span > EveryMs * 4) { Reset(s, t, nowMs); continue; }          // a pause, a journey: start again
            float moved = Vector2.Distance(new(t.Position.X, t.Position.Y), new(s.At.X, s.At.Y));
            var motion = anim.Motion;
            float frame = motion?.Player.Frame ?? float.NaN;
            bool frameMoved = !(frame == s.Frame);
            bool gait = motion is not null && Gait(motion.Mode.Index);
            bool sameMotion = ReferenceEquals(motion, s.Motion);              // the one it began the look with
            string? why = moved < Distance ? null
                : !gait && sameMotion ? $"motion `{motion?.Mode.Name ?? "none"}`"
                : gait && sameMotion && !frameMoved ? $"motion `{motion!.Mode.Name}` frozen at frame {frame:0.#} (rate {motion.Player.Rate:0.##}{(motion.Held ? ", held at its end" : "")})"
                : anim.Action is { } action && ReferenceEquals(action, s.Action) ? $"action `{action.Mode.Name}` over motion `{motion?.Mode.Name ?? "none"}`"
                : null;
            if (why is not null && s.SlidingSinceMs < 0)
            {
                s.SlidingSinceMs = s.AtMs;
                s.Times++;
                Said++;
                var walker = t.Locomotion;
                say($"slide watch: {name} went {moved:0} units in {span / 1000f:0.0#} s showing {why}; "
                    + $"motion {Channel(motion)}, action {Channel(anim.Action)}; "
                    + (walker is null ? "no walker here" : $"its walker: speed {walker.Speed:0}, {(walker.Walking ? "on a route" : "no route")}{(walker.Driven ? ", driven" : "")}")
                    + $"; walked here by {whose} (slide {s.Times} for it)");
            }
            else if (why is null && s.SlidingSinceMs >= 0)
            {
                say($"slide watch: {name} walks or stands again after {(nowMs - s.SlidingSinceMs) / 1000f:0.0} s");
                s.SlidingSinceMs = -1;
            }
            Reset(s, t, nowMs);
        }
    }

    static void Reset(Seen s, WorldThing t, int nowMs)
    {
        s.At = t.Position;
        s.AtMs = nowMs;
        s.Frame = t.Animation?.Motion?.Player.Frame ?? float.NaN;
        s.Motion = t.Animation?.Motion;
        s.Action = t.Animation?.Action;
    }

    /// <summary>The walk, run and limp families, sixteen modes each (their weapons' and the utility stances).</summary>
    public static bool Gait(int mode) => Player.Gait(mode);

    static string Channel(Anim.ThingAnimation.Channel? c) =>
        c is null ? "none" : $"`{c.Mode.Name}` (frame {c.Player.Frame:0.#} of {c.Player.Animation.Duration:0.#}, rate {c.Player.Rate:0.##}{(c.Player.Loop ? "" : ", once")})";
}
