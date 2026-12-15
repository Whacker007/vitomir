// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The scripts' timers kept by the game's platform world, on the place's own clock (Vitomir's own).
using System.Collections;
using Vitomir.Engine.World;
using Vitomir.Platform.Core;

namespace Vitomir.Scripting;

public sealed partial class CodexScenes
{
    /// <summary>
    /// The current place's script timers, kept by the game's platform world (Vitomir's own): each a timer on the place's own clock
    /// (<see cref="Timers.SetAt"/>, the kind <see cref="Kind"/>; the script's GUID, the timer's id and its four floats as its
    /// arguments), the place being the world's own for it (<see cref="PlatformWorld.PlaceOf"/>). It reads as the one list 1.1's
    /// rules were written against: in the order set, a timer taken out where it stands. While the scripts work in no place
    /// (between putting one aside and taking up the next), what is added waits here and goes to the place taken up, in order.
    /// A place the scripts leave keeps its timers in the world, on its stopped clock, until they come back to it (or it is
    /// forgotten); the party's and the chronicle's are carried out with the time they had left.
    /// The scripts' clock is still theirs (<c>now</c>): a timer is due at a time on it, kept to the bit (a double of
    /// seconds, as the platform's world keeps it), and taken when due by 1.1's rule: soonest first, the newest of those due together first.
    /// </summary>
    sealed class ScriptTimers : IEnumerable<Pending>
    {
        /// <summary>What the platform's world calls a script's timer.</summary>
        public const string Kind = "classic:script";

        readonly List<Pending> waiting = [];
        PlatformWorld? world;
        PlaceId place;

        /// <summary>
        /// The scripts work in <paramref name="at"/> from now (null: in none). The place's own timers are there already, kept by
        /// the world while the scripts worked elsewhere; what waited is put before them, as the one list had it (what was set
        /// in no place, then the place's taken up again).
        /// </summary>
        public void Bind(Location? at)
        {
            if (at is null) { world = null; return; }
            world = at.Guids.Platform;
            place = world.PlaceOf(at);
            if (waiting.Count == 0) return;
            var first = waiting.ToArray();
            waiting.Clear();
            var had = world.Timers.Clocked(place).Where(t => t.Kind == Kind).Select(Of).ToArray();
            if (had.Length > 0) world.Timers.CancelWhere(place, t => t.Kind == Kind);
            foreach (var t in first) Add(t);
            foreach (var t in had) Add(t);
        }

        /// <summary>The timers of a place the scripts are not working in (put aside, kept for the party's return), in order.</summary>
        public IReadOnlyList<Pending> In(Location other)
        {
            var w = other.Guids.Platform;
            return [.. w.Timers.Clocked(w.PlaceOf(other)).Where(t => t.Kind == Kind).Select(Of)];
        }

        /// <summary>Takes out of <paramref name="other"/>'s timers those <paramref name="which"/> picks; how many.</summary>
        public int RemoveAllIn(Location other, Predicate<Pending> which)
        {
            var w = other.Guids.Platform;
            return w.Timers.CancelWhere(w.PlaceOf(other), t => t.Kind == Kind && which(Of(t)));
        }

        /// <summary>A place forgotten: its timers go.</summary>
        public void ClearIn(Location other) => RemoveAllIn(other, _ => true);

        IReadOnlyList<Pending> All() =>
            world is null ? waiting : [.. world.Timers.Clocked(place).Where(t => t.Kind == Kind).Select(Of)];

        static Pending Of(ClockTimer t) => new(t.Due, (int)t.Args.Owner, (int)t.Args.Id,
                                               (float)t.Args.A, (float)t.Args.B, (float)t.Args.C, (float)t.Args.D);

        public int Count => world is null ? waiting.Count : world.Timers.ClockedCount(place);

        public void Add(Pending t)
        {
            if (world is null) { waiting.Add(t); return; }
            using var scope = world.Places.Enter(place);
            world.Timers.SetAt(Kind, t.At, new TimerArgs(t.Guid, t.Id, t.A, t.B, t.C, t.D));
        }

        public void AddRange(IEnumerable<Pending> timers)
        {
            foreach (var t in timers.ToArray()) Add(t);
        }

        public int RemoveAll(Predicate<Pending> which) =>
            world is null ? waiting.RemoveAll(which) : world.Timers.CancelWhere(place, t => t.Kind == Kind && which(Of(t)));

        /// <summary>The first timer equal to <paramref name="timer"/> taken out.</summary>
        public bool Remove(Pending timer)
        {
            if (world is null) return waiting.Remove(timer);
            foreach (var t in world.Timers.Clocked(place))
                if (t.Kind == Kind && Of(t) == timer) return world.Timers.Cancel(t.Id);
            return false;
        }

        public void Clear()
        {
            if (world is null) waiting.Clear();
            else world.Timers.CancelWhere(place, t => t.Kind == Kind);
        }

        public Pending[] ToArray() => [.. All()];

        /// <summary>The timer due first at <paramref name="now"/>, taken out: the soonest, and of a tie the newest set.</summary>
        public bool TakeDue(double now, out Pending timer)
        {
            if (world is null)
            {
                int at = -1;
                for (int i = 0; i < waiting.Count; i++)
                    if (waiting[i].At <= now && (at < 0 || waiting[i].At <= waiting[at].At)) at = i;
                if (at < 0) { timer = null!; return false; }
                timer = waiting[at];
                waiting.RemoveAt(at);
                return true;
            }
            if (!world.Timers.TakeDue(place, now, newestFirst: true, out var due)) { timer = null!; return false; }
            timer = Of(due);
            return true;
        }

        public IEnumerator<Pending> GetEnumerator() => All().GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
