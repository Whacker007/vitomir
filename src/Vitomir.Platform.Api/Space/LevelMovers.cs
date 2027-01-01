// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using System.Text.Json.Nodes;
using Vitomir.Platform.Core;

namespace Vitomir.Platform.Space;

/// <summary>One of a mover's clips: its name, the states it goes between, and how long it plays, seconds.</summary>
/// <param name="Name">Its name in the level's file (<c>open</c>, <c>raise</c>).</param>
/// <param name="From">The state it starts from.</param>
/// <param name="To">The state it ends in.</param>
/// <param name="Seconds">How long it plays.</param>
public sealed record SpaceMoverClip(string Name, string From, string To, float Seconds)
{
    /// <summary>Whether it goes one way only, never played backward to go back (a lid thrown off from within).</summary>
    public bool OneWay { get; init; }
    /// <summary>Whether it ends where it began, its start and end the same state (a bell's ring): played once each time it is worked.</summary>
    public bool Round => string.Equals(From, To, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// A part of the level that moves, as a game sees it (Vitomir's own; preview; the level's manifest's <c>movers</c>): a door leaf, a lid,
/// a portcullis, a windlass's drum. Its name, its motion (<c>turn</c>, <c>slide</c>, <c>stretch</c>), its states by name, the state it
/// starts in by day and by night, and the state the level places it in (<see cref="Rest"/>).
/// </summary>
/// <param name="Name">Its name, unique in the level (its node's).</param>
/// <param name="Motion">What it does: <c>turn</c> about <see cref="Axis"/> through <see cref="Pivot"/>, <c>slide</c> or <c>stretch</c> along it.</param>
/// <param name="States">Its states by name, at least two.</param>
/// <param name="StartDay">The state it starts in by day.</param>
/// <param name="StartNight">The state it starts in by night.</param>
/// <param name="Rest">The state the level places it in: its parts' poses are counted from there.</param>
public sealed record SpaceMover(string Name, string Motion, IReadOnlyList<string> States, string StartDay, string StartNight, string Rest)
{
    /// <summary>Its axis in the level's frame, a unit vector.</summary>
    public Vector3 Axis { get; init; } = Vector3.UnitZ;
    /// <summary>Its node's origin where it rests, meters in the level's frame.</summary>
    public Vector3 Pivot { get; init; }
    /// <summary>How far it moves: degrees for a turn, meters otherwise; 0 when the level doesn't say.</summary>
    public float Range { get; init; }
    /// <summary>Its clips, each from one state to another.</summary>
    public IReadOnlyList<SpaceMoverClip> Clips { get; init; } = [];
    /// <summary>Its parts: indices into the space's <see cref="ISpace.MoverParts"/>.</summary>
    public IReadOnlyList<int> Parts { get; init; } = [];
    /// <summary>Whether walking into it works it, as well as using it.</summary>
    public bool WalkOpen { get; init; }
    /// <summary>Seconds after which, once worked, it goes back to its start by itself; null for never.</summary>
    public float? ClosesAfter { get; init; }
    /// <summary>Where a hand works it from, meters in the level's frame; null for its own parts.</summary>
    public Vector3? At { get; init; }
    /// <summary>The mover that moves with it (the portcullis and its windlass); null for none.</summary>
    public string? Linked { get; init; }
    /// <summary>Its name in the level's layout (<c>twingate_windlass</c>), when it has one: it may be named so as well as by <see cref="Name"/>.</summary>
    public string? Label { get; init; }
    /// <summary>
    /// The mover it is part of and carried by (a wicket in a gate's leaf), whose pose its own is on top of; null for none. Its own
    /// clips move it within the other, from where the other has it.
    /// </summary>
    public string? CarriedBy { get; init; }
    /// <summary>A swinging part's length from its bearing to where its weight hangs, meters; null for what its parts' size gives.</summary>
    public float? Length { get; init; }
    /// <summary>A swinging part's time for a swing there and back, seconds; null for what its length gives.</summary>
    public float? Period { get; init; }
    /// <summary>Where hands take hold of it to pull or push it (the level assets' <c>socket_hold</c>), meters in the level's frame where it rests; null for none.</summary>
    public Vector3? Hold { get; init; }
    /// <summary>The way one who holds it there faces, a unit vector in the level's frame (its socket's front); null with no hold.</summary>
    public Vector3? HoldFacing { get; init; }
    /// <summary>Whether the game places it (<c>pull</c>: a cart pulled about the level), not its clips.</summary>
    public bool Placed => string.Equals(Motion, "pull", StringComparison.OrdinalIgnoreCase);
    /// <summary>Whether it swings from where it hangs (<c>swing</c>), its own swing the platform's.</summary>
    public bool Swings => string.Equals(Motion, "swing", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The state it is in when out of the way: its first state that isn't where it rests (a door's <c>open</c>, a portcullis's
    /// <c>up</c>); the navigation is baked with it there, so in that state it shuts no way.
    /// </summary>
    public string Away => States.FirstOrDefault(s => !string.Equals(s, Rest, StringComparison.OrdinalIgnoreCase)) ?? Rest;

    /// <summary>The index of the state named <paramref name="state"/> (case does not matter), or −1.</summary>
    public int StateIndex(string state)
    {
        for (int i = 0; i < States.Count; i++) if (string.Equals(States[i], state, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    /// <summary>The clip from <paramref name="from"/> to <paramref name="to"/>, and whether it is played backward (a clip the other way
    /// round, when there is none this way); (−1, false) for neither.</summary>
    public (int Clip, bool Backward) ClipBetween(string from, string to)
    {
        for (int i = 0; i < Clips.Count; i++) if (Same(Clips[i].From, from) && Same(Clips[i].To, to)) return (i, false);
        for (int i = 0; i < Clips.Count; i++) if (!Clips[i].OneWay && Same(Clips[i].From, to) && Same(Clips[i].To, from)) return (i, true);
        return (-1, false);
        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// One part of a mover (Vitomir's own; preview; the level's manifest's <c>moverParts</c>): a node its clips move. Its poses by clip, each
/// its change from where it rests (a matrix on row vectors, meters in the level's frame), sampled <see cref="Rate"/> times a second, and
/// its collision at rest.
/// </summary>
public sealed class SpaceMoverPart
{
    /// <summary>The rate its clips' poses are sampled at, a second.</summary>
    public const int Rate = 30;

    readonly IReadOnlyList<float[]> poses;

    /// <summary>Creates a part of a mover: its node, its pose in each of the mover's clips, and its collision at rest.</summary>
    /// <param name="mover">Its mover, an index into the space's <see cref="ISpace.Movers"/>.</param>
    /// <param name="node">Its node's name.</param>
    /// <param name="poses">For each of its mover's clips, twelve numbers a pose (the matrix's first three rows, then the translation).</param>
    /// <param name="collision">Its collision triangles at rest, meters in the level's frame, nine numbers each.</param>
    public SpaceMoverPart(int mover, string node, IReadOnlyList<float[]> poses, float[] collision)
    {
        Mover = mover; Node = node; this.poses = poses; Collision = collision;
    }

    /// <summary>Its mover, an index into the space's <see cref="ISpace.Movers"/>.</summary>
    public int Mover { get; }
    /// <summary>Its node's name.</summary>
    public string Node { get; }
    /// <summary>Its collision triangles at rest, meters in the level's frame, nine numbers each.</summary>
    public float[] Collision { get; }
    /// <summary>The material its collision is of, by its number among the level's materials; −1 when not known.</summary>
    public int Material { get; init; } = -1;

    /// <summary>How many poses clip <paramref name="clip"/> has.</summary>
    public int PoseCount(int clip) => clip >= 0 && clip < poses.Count ? poses[clip].Length / 12 : 0;

    /// <summary>Pose <paramref name="index"/> of clip <paramref name="clip"/>, clamped to its first and last; the identity when it has none.</summary>
    public Matrix4x4 Pose(int clip, int index)
    {
        int n = PoseCount(clip);
        if (n == 0) return Matrix4x4.Identity;
        var p = poses[clip].AsSpan(Math.Clamp(index, 0, n - 1) * 12, 12);
        return new Matrix4x4(p[0], p[1], p[2], 0, p[3], p[4], p[5], 0, p[6], p[7], p[8], 0, p[9], p[10], p[11], 1);
    }

    /// <summary>Its pose <paramref name="seconds"/> into clip <paramref name="clip"/>, between the two poses about it.</summary>
    public Matrix4x4 PoseAt(int clip, float seconds)
    {
        int n = PoseCount(clip);
        if (n == 0) return Matrix4x4.Identity;
        float f = Math.Clamp(seconds * Rate, 0f, n - 1);
        int i = (int)f;
        float u = f - i;
        if (u <= 0f || i >= n - 1) return Pose(clip, i);
        return Matrix4x4.Lerp(Pose(clip, i), Pose(clip, i + 1), u);
    }

    /// <summary>Its pose at the end of clip <paramref name="clip"/>.</summary>
    public Matrix4x4 End(int clip) => Pose(clip, PoseCount(clip) - 1);
    /// <summary>Its pose at the start of clip <paramref name="clip"/>.</summary>
    public Matrix4x4 Start(int clip) => Pose(clip, 0);
}

/// <summary>
/// <b>The parts of a level that move</b> (Vitomir's own; a request of the levels'; preview): the level's movers
/// (<see cref="ISpace.Movers"/>, <see cref="SpaceMover"/>), the state each is in and the moves under way, a service the game puts in
/// its world. Each starts in its start (<see cref="Start(bool)"/>); the game works one with <see cref="Work"/> or <see cref="Use"/>, and
/// <see cref="Step"/> plays the moves, a linked mover moving with it, and takes one that closes by itself back to its start. The
/// states are the world's: in its digest, saved with it by name, and handed to the picture each frame as every part's pose
/// (<see cref="Poses"/>, the frame's <c>MoverPoses</c>). Who may work a part, and when, are the game's rules, not this.
/// </summary>
public sealed class LevelMovers : IDigestedService, IKeptState
{
    readonly int[] at, from, clip, startNow;
    readonly bool[] backward, moving;
    readonly float[] elapsed, idle;
    readonly long[] since;
    readonly Matrix4x4[] poses, own;
    readonly int[] carrier;
    readonly Matrix4x4[] placedPose;     // a placed mover's own pose (Place): a cart where it was pulled to, a wheel turned so far
    readonly bool[] placed;
    readonly Vector2[] tilt, tiltSpeed;  // a swinging mover's swing: its weight's way from straight down, radians toward the level's +X and +Y, and a second
    readonly float[] swingOmega, swingMost;
    int swinging;                        // how many swing now

    /// <summary>A level with none.</summary>
    public static LevelMovers None => new([], []);

    /// <summary>The level's movers and their parts (<see cref="ISpace.Movers"/>, <see cref="ISpace.MoverParts"/>), each where the level places it.</summary>
    public LevelMovers(IReadOnlyList<SpaceMover> movers, IReadOnlyList<SpaceMoverPart> parts)
    {
        Movers = movers; Parts = parts;
        int n = movers.Count;
        at = new int[n]; from = new int[n]; clip = new int[n]; startNow = new int[n];
        backward = new bool[n]; moving = new bool[n];
        elapsed = new float[n]; idle = new float[n]; since = new long[n];
        poses = new Matrix4x4[parts.Count]; own = new Matrix4x4[parts.Count];
        carrier = new int[n];
        placedPose = new Matrix4x4[n]; placed = new bool[n];
        tilt = new Vector2[n]; tiltSpeed = new Vector2[n]; swingOmega = new float[n]; swingMost = new float[n];
        for (int i = 0; i < n; i++) { at[i] = from[i] = startNow[i] = Math.Max(0, movers[i].StateIndex(movers[i].Rest)); clip[i] = -1; carrier[i] = -1; placedPose[i] = Matrix4x4.Identity; }
        for (int i = 0; i < n; i++)
            if (movers[i].Swings)
            {
                float length = MathF.Max(MinSwingLength, movers[i].Length ?? HangingLength(movers[i], parts));
                swingOmega[i] = movers[i].Period is > 0f and var period ? 2f * MathF.PI / period : MathF.Sqrt(Gravity / length);
                swingMost[i] = (movers[i].Range > 0f ? MathF.Min(movers[i].Range, 80f) : MostSwingDegrees) * MathF.PI / 180f;
            }
        for (int i = 0; i < n; i++)
            if (movers[i].CarriedBy is { } by)
                for (int j = 0; j < n; j++)
                    if (j != i && string.Equals(movers[j].Name, by, StringComparison.OrdinalIgnoreCase) && movers[j].Parts.Count > 0 && !Carries(i, j)) carrier[i] = j;
        for (int p = 0; p < poses.Length; p++) poses[p] = own[p] = Matrix4x4.Identity;
    }

    /// <summary>The movers, in the manifest's order.</summary>
    public IReadOnlyList<SpaceMover> Movers { get; }

    /// <summary>
    /// Part <paramref name="part"/>'s pose at rest in its mover's <paramref name="state"/>: the identity where the level places it, else
    /// the end of a clip to the state, or the start of one from it.
    /// </summary>
    public Matrix4x4 PoseIn(int part, string state)
    {
        int m = Parts[part].Mover;
        if (m < 0 || m >= Movers.Count) return Matrix4x4.Identity;
        int k = Movers[m].StateIndex(state);
        return k < 0 ? Matrix4x4.Identity : StillPose(m, part, k);
    }
    /// <summary>
    /// Counts the times the parts' poses were set (any part's, moved or put in a state): what keeps something made from the poses
    /// (the parts' collision where they are, <c>MovingSpace</c>) knowing when to make it again. Not the world's state: not saved.
    /// </summary>
    public long Version { get; private set; }
    /// <summary>Their parts, in the manifest's order: a part's index is its number in <see cref="Poses"/>.</summary>
    public IReadOnlyList<SpaceMoverPart> Parts { get; }
    /// <summary>How many movers there are.</summary>
    public int Count => Movers.Count;

    /// <summary>The index of the mover named <paramref name="name"/> (case does not matter), or −1.</summary>
    public int IndexOf(string name)
    {
        for (int i = 0; i < Movers.Count; i++) if (string.Equals(Movers[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
        for (int i = 0; i < Movers.Count; i++) if (string.Equals(Movers[i].Label, name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    /// <summary>The state mover <paramref name="mover"/> is in, or is moving to.</summary>
    public int StateOf(int mover) => at[mover];
    /// <summary>The name of the state mover <paramref name="mover"/> is in, or is moving to.</summary>
    public string StateName(int mover) => Movers[mover].States[at[mover]];
    /// <summary>Whether mover <paramref name="mover"/> is moving.</summary>
    public bool Moving(int mover) => moving[mover];
    /// <summary>How far through its move mover <paramref name="mover"/> is, 0 to 1 (1 when it isn't moving).</summary>
    public float Progress(int mover) =>
        !moving[mover] || clip[mover] < 0 || Movers[mover].Clips[clip[mover]].Seconds <= 0f ? 1f
        : Math.Clamp(elapsed[mover] / Movers[mover].Clips[clip[mover]].Seconds, 0f, 1f);
    /// <summary>The world's tick at which mover <paramref name="mover"/> last came to rest or began to move (0 for its start).</summary>
    public long Since(int mover) => since[mover];

    /// <summary>Every part's pose now, its change from where the level places it: what the frame hands the picture.</summary>
    public IReadOnlyList<Matrix4x4> Poses => poses;

    /// <summary>Part <paramref name="part"/>'s pose now.</summary>
    public Matrix4x4 PoseOf(int part) => poses[part];

    /// <summary>
    /// Whether a mover (the first number, its index) may move on to so many seconds into its clip (the second): the game's answer, a
    /// body in the way holding it there until the way is clear; null lets every move go on.
    /// </summary>
    public Func<int, float, bool>? MayMove { get; set; }

    /// <summary>
    /// Sets mover <paramref name="mover"/> moving to <paramref name="state"/> at tick <paramref name="tick"/>, and the movers linked to it
    /// with it (each to the same state, when it has one): back the way it came when it was moving from there, else by the clip between
    /// the two (played backward when there is only one the other way), else at once. False, changing nothing, for a state it doesn't
    /// have; true, changing nothing, for the state it is already in.
    /// </summary>
    public bool Work(int mover, string state, long tick)
    {
        if (!WorkOne(mover, state, tick)) return false;
        // Its linked movers, and theirs in turn (the well's drum, rope and bucket), each once, in the movers' order from it.
        Span<bool> done = Count <= 256 ? stackalloc bool[Count] : new bool[Count];
        done[mover] = true;
        for (bool more = true; more;)
        {
            more = false;
            for (int i = 0; i < Count; i++)
            {
                if (done[i]) continue;
                for (int j = 0; j < Count; j++)
                {
                    if (!done[j] || !(string.Equals(Movers[i].Linked, Movers[j].Name, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(Movers[j].Linked, Movers[i].Name, StringComparison.OrdinalIgnoreCase))) continue;
                    done[i] = more = true;
                    WorkOne(i, state, tick);
                    break;
                }
            }
        }
        return true;
    }

    bool WorkOne(int mover, string state, long tick)
    {
        var m = Movers[mover];
        int to = m.StateIndex(state);
        if (to < 0) return false;
        if (to == at[mover]) return true;
        if (moving[mover] && to == from[mover])
        {
            if (m.Clips[clip[mover]].OneWay) return false;   // what goes one way doesn't turn back
            // Back the way it came, from where it is.
            (from[mover], at[mover]) = (at[mover], from[mover]);
            float seconds = m.Clips[clip[mover]].Seconds;
            backward[mover] = !backward[mover];
            elapsed[mover] = MathF.Max(0f, seconds - elapsed[mover]);
            since[mover] = tick;
            return true;
        }
        var (c, back) = m.ClipBetween(m.States[at[mover]], m.States[to]);
        from[mover] = at[mover];
        at[mover] = to;
        since[mover] = tick;
        idle[mover] = 0f;
        if (c < 0 || m.Clips[c].Seconds <= 0f) { moving[mover] = false; clip[mover] = -1; PoseNow(mover); return true; }
        (clip[mover], backward[mover], moving[mover], elapsed[mover]) = (c, back, true, 0f);
        PoseNow(mover);
        return true;
    }

    /// <summary>
    /// Works mover <paramref name="mover"/> as a hand does at tick <paramref name="tick"/>: back the way it came when it is moving (not
    /// one that goes one way only); else by the first of its clips from where it is (a door's from shut to open, a coffin's lid slid
    /// off before it is lifted), or one to where it is played back (a clip that goes one way only isn't); a mover without clips to the
    /// next of its states. False when nothing is done: fewer than two states, or no clip from where it is.
    /// </summary>
    public bool Use(int mover, long tick)
    {
        var m = Movers[mover];
        if (m.States.Count < 2) return false;
        if (moving[mover]) return !m.Clips[clip[mover]].OneWay && Work(mover, m.States[from[mover]], tick);
        var here = m.States[at[mover]];
        for (int c = 0; c < m.Clips.Count; c++)
            if (m.Clips[c].Round && string.Equals(m.Clips[c].From, here, StringComparison.OrdinalIgnoreCase)) return Play(mover, c, tick);
        foreach (var c in m.Clips) if (string.Equals(c.From, here, StringComparison.OrdinalIgnoreCase)) return Work(mover, c.To, tick);
        foreach (var c in m.Clips) if (!c.OneWay && string.Equals(c.To, here, StringComparison.OrdinalIgnoreCase)) return Work(mover, c.From, tick);
        return m.Clips.Count == 0 && Work(mover, m.States[(at[mover] + 1) % m.States.Count], tick);
    }

    /// <summary>
    /// Plays mover <paramref name="mover"/>'s clip <paramref name="clipIndex"/> that ends where it began (<see cref="SpaceMoverClip.Round"/>:
    /// a bell rung, a balance tipped and come level) from its start at tick <paramref name="tick"/>, the movers linked to it with it,
    /// and theirs in turn (a bell's rope worked, its bell and clapper ring), each the clip of the same name; it stays in its state.
    /// False, changing nothing, for a clip that isn't one, or a mover not in the state it starts from.
    /// </summary>
    public bool Play(int mover, int clipIndex, long tick)
    {
        var m = Movers[mover];
        if (clipIndex < 0 || clipIndex >= m.Clips.Count || !m.Clips[clipIndex].Round || m.StateIndex(m.Clips[clipIndex].From) != at[mover]) return false;
        PlayOne(mover, clipIndex, tick);
        string name = m.Clips[clipIndex].Name;
        Span<bool> done = Count <= 256 ? stackalloc bool[Count] : new bool[Count];
        done[mover] = true;
        for (bool more = true; more;)
        {
            more = false;
            for (int i = 0; i < Count; i++)
            {
                if (done[i]) continue;
                for (int j = 0; j < Count; j++)
                {
                    if (!done[j] || !(string.Equals(Movers[i].Linked, Movers[j].Name, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(Movers[j].Linked, Movers[i].Name, StringComparison.OrdinalIgnoreCase))) continue;
                    done[i] = more = true;
                    for (int c = 0; c < Movers[i].Clips.Count; c++)
                        if (Movers[i].Clips[c].Round && string.Equals(Movers[i].Clips[c].Name, name, StringComparison.OrdinalIgnoreCase)
                            && Movers[i].StateIndex(Movers[i].Clips[c].From) == at[i]) { PlayOne(i, c, tick); break; }
                    break;
                }
            }
        }
        return true;
    }

    void PlayOne(int mover, int c, long tick)
    {
        from[mover] = at[mover];
        since[mover] = tick;
        idle[mover] = 0f;
        if (Movers[mover].Clips[c].Seconds <= 0f) return;
        (clip[mover], backward[mover], moving[mover], elapsed[mover]) = (c, false, true, 0f);
        PoseNow(mover);
    }

    /// <summary>
    /// Plays the moves on by <paramref name="seconds"/> to tick <paramref name="tick"/>: a move held where <see cref="MayMove"/> says no,
    /// one at its clip's end come to rest, and one that closes by itself (<see cref="SpaceMover.ClosesAfter"/>) sent back to its start once
    /// it has rested out of it that long.
    /// </summary>
    public void Step(float seconds, long tick)
    {
        for (int i = 0; i < Count; i++)
        {
            if (moving[i])
            {
                float length = Movers[i].Clips[clip[i]].Seconds;
                float next = MathF.Min(elapsed[i] + seconds, length);
                if (MayMove is { } may && !may(i, ClipTime(i, next))) continue;   // held where it is
                elapsed[i] = next;
                if (next >= length) { moving[i] = false; since[i] = tick; idle[i] = 0f; }
                PoseNow(i);
                continue;
            }
            if (Movers[i].ClosesAfter is not { } after || at[i] == startNow[i]) continue;
            idle[i] += seconds;
            if (idle[i] >= after) Work(i, Movers[i].States[startNow[i]], tick);
        }
        if (swinging > 0) Swing(seconds);
    }

    /// <summary>The time into mover <paramref name="mover"/>'s clip that a move <paramref name="elapsedSeconds"/> along it shows.</summary>
    float ClipTime(int mover, float elapsedSeconds) =>
        backward[mover] ? Movers[mover].Clips[clip[mover]].Seconds - elapsedSeconds : elapsedSeconds;

    /// <summary>The pose part <paramref name="part"/> would be in <paramref name="seconds"/> into its mover's clip now under way (its pose now when none is).</summary>
    public Matrix4x4 PoseIfAt(int part, float seconds)
    {
        int m = Parts[part].Mover;
        return moving[m] && clip[m] >= 0 ? Parts[part].PoseAt(clip[m], seconds) * CarrierPose(m) : poses[part];
    }

    /// <summary>Whether mover <paramref name="inner"/> is carried, at any depth, by mover <paramref name="outer"/> (a loop is never made).</summary>
    bool Carries(int outer, int inner)
    {
        for (int k = 0, c = carrier[inner]; c >= 0 && k < carrier.Length; k++, c = carrier[c]) if (c == outer) return true;
        return false;
    }

    /// <summary>The pose mover <paramref name="mover"/> is carried by: its carrier's first part's, all the way out; the identity for none.</summary>
    Matrix4x4 CarrierPose(int mover)
    {
        int c = carrier[mover];
        if (c < 0) return Matrix4x4.Identity;
        int p = Movers[c].Parts[0];
        return p >= 0 && p < poses.Length ? poses[p] : Matrix4x4.Identity;
    }

    void PoseNow(int mover)
    {
        Version++;
        var m = Movers[mover];
        var swingPose = m.Swings ? SwingPose(mover) : Matrix4x4.Identity;
        foreach (int p in m.Parts)
        {
            if (p < 0 || p >= poses.Length) continue;
            own[p] = placed[mover] ? placedPose[mover]
                   : m.Swings ? swingPose
                   : moving[mover] && clip[mover] >= 0 ? Parts[p].PoseAt(clip[mover], ClipTime(mover, elapsed[mover])) : StillPose(mover, p, at[mover]);
        }
        Carry(mover, 0);
    }

    /// <summary>Mover <paramref name="mover"/>'s parts put where its own pose and its carrier's have them, and every mover it carries after it.</summary>
    void Carry(int mover, int depth)
    {
        var lift = CarrierPose(mover);
        bool still = lift.IsIdentity;
        foreach (int p in Movers[mover].Parts)
            if (p >= 0 && p < poses.Length) poses[p] = still ? own[p] : own[p] * lift;
        if (depth > Count) return;
        for (int i = 0; i < carrier.Length; i++) if (carrier[i] == mover) Carry(i, depth + 1);
    }

    /// <summary>Part <paramref name="part"/>'s pose with mover <paramref name="mover"/> at rest in state <paramref name="state"/>: a clip's end or start there.</summary>
    Matrix4x4 StillPose(int mover, int part, int state)
    {
        var m = Movers[mover];
        var name = m.States[state];
        if (string.Equals(name, m.Rest, StringComparison.OrdinalIgnoreCase)) return Matrix4x4.Identity;
        for (int c = 0; c < m.Clips.Count; c++)
            if (string.Equals(m.Clips[c].To, name, StringComparison.OrdinalIgnoreCase)) return Parts[part].End(c);
        for (int c = 0; c < m.Clips.Count; c++)
            if (string.Equals(m.Clips[c].From, name, StringComparison.OrdinalIgnoreCase)) return Parts[part].Start(c);
        return Matrix4x4.Identity;
    }

    /// <summary>
    /// Places mover <paramref name="mover"/> where the game has it, its clips aside until it is let go (<see cref="Unplace"/>): its own
    /// pose, its change from where the level places it, as a clip's pose is (a cart pulled about the level, a wheel turned so far as it
    /// rolled). What it carries goes with it. In the digest and saved with the movers.
    /// </summary>
    public void Place(int mover, Matrix4x4 pose)
    {
        placed[mover] = true;
        placedPose[mover] = pose;
        PoseNow(mover);
    }

    /// <summary>Mover <paramref name="mover"/>'s clips its own again, where its state has it (<see cref="Place"/>).</summary>
    public void Unplace(int mover)
    {
        if (!placed[mover]) return;
        placed[mover] = false;
        placedPose[mover] = Matrix4x4.Identity;
        PoseNow(mover);
    }

    /// <summary>Whether the game places mover <paramref name="mover"/> (<see cref="Place"/>).</summary>
    public bool IsPlaced(int mover) => placed[mover];

    /// <summary>Where the game places mover <paramref name="mover"/>: its own pose (the identity when it isn't placed).</summary>
    public Matrix4x4 PlacedPose(int mover) => placedPose[mover];

    /// <summary>The pose mover <paramref name="mover"/> is carried by: its carrier's, all the way out; the identity for none.</summary>
    public Matrix4x4 CarriedPose(int mover) => CarrierPose(mover);

    /// <summary>The mover that carries mover <paramref name="mover"/> (a cart's body, its wheels), or −1.</summary>
    public int CarrierOf(int mover) => carrier[mover];

    /// <summary>Earth's pull, meters a second each second, for a swing's time from its length.</summary>
    public const float Gravity = 9.81f;
    /// <summary>The shortest swing counted, meters (a lantern hung close on its hook still swings at a lantern's time).</summary>
    public const float MinSwingLength = 0.15f;
    /// <summary>How far a swing goes from straight down at most, degrees, when its mover's range doesn't say.</summary>
    public const float MostSwingDegrees = 30f;
    /// <summary>Seconds in which a swing dies to about a third of how far it went (it dies away over a few).</summary>
    public const float SwingDies = 0.8f;

    /// <summary>
    /// Knocks swinging mover <paramref name="mover"/> (<see cref="SpaceMover.Swings"/>) as a push of <paramref name="velocity"/> at its
    /// weight does, meters a second (its level part): its weight sent that way at least so fast (a body brushing it, a blow, a hand),
    /// its swing then dying away over a few seconds. Its swing is the picture's, not the world's: its collision stays where it hangs,
    /// and the swing is neither in the digest nor saved. False for a mover that doesn't swing.
    /// </summary>
    public bool Knock(int mover, Vector3 velocity)
    {
        if (mover < 0 || mover >= Count || !Movers[mover].Swings) return false;
        float length = Gravity / MathF.Max(1e-3f, swingOmega[mover] * swingOmega[mover]);
        var want = new Vector2(velocity.X, velocity.Y) / MathF.Max(MinSwingLength, length);
        float wl = want.Length();
        if (wl < 1e-4f) return true;
        var way = want / wl;
        float along = Vector2.Dot(tiltSpeed[mover], way);
        if (along >= wl) return true;
        bool still = tilt[mover] == Vector2.Zero && tiltSpeed[mover] == Vector2.Zero;
        tiltSpeed[mover] += way * (wl - along);
        if (still) swinging++;
        return true;
    }

    /// <summary>Whether mover <paramref name="mover"/> swings now.</summary>
    public bool Swinging(int mover) => tilt[mover] != Vector2.Zero || tiltSpeed[mover] != Vector2.Zero;

    /// <summary>How far mover <paramref name="mover"/>'s weight swings from straight down now, radians toward the level's +X and +Y.</summary>
    public Vector2 SwingTilt(int mover) => tilt[mover];

    /// <summary>The swings on by <paramref name="seconds"/>: each a pendulum at its own time, damped, held within its most; one come to rest stops.</summary>
    void Swing(float seconds)
    {
        float damp = 2f / SwingDies;
        for (int i = 0; i < Count; i++)
        {
            if (tilt[i] == Vector2.Zero && tiltSpeed[i] == Vector2.Zero) continue;
            float w2 = swingOmega[i] * swingOmega[i];
            var speed = tiltSpeed[i] + (-w2 * tilt[i] - damp * tiltSpeed[i]) * seconds;
            var t = tilt[i] + speed * seconds;
            float far = t.Length();
            if (far > swingMost[i])
            {
                var outWay = t / far;
                t = outWay * swingMost[i];
                float outward = Vector2.Dot(speed, outWay);
                if (outward > 0f) speed -= outWay * outward;
            }
            if (t.LengthSquared() < 2.5e-5f && speed.LengthSquared() < 9e-4f) { t = Vector2.Zero; speed = Vector2.Zero; swinging--; }
            (tilt[i], tiltSpeed[i]) = (t, speed);
            PoseNow(i);
        }
    }

    /// <summary>Mover <paramref name="mover"/>'s swing as a pose: a turn about its bearing taking its weight from straight down the way it swings.</summary>
    Matrix4x4 SwingPose(int mover)
    {
        var t = tilt[mover];
        float a = t.Length();
        if (a < 1e-7f) return Matrix4x4.Identity;
        var pivot = Movers[mover].Pivot;
        return Matrix4x4.CreateTranslation(-pivot) * Matrix4x4.CreateFromAxisAngle(new Vector3(t.Y / a, -t.X / a, 0f), a) * Matrix4x4.CreateTranslation(pivot);
    }

    /// <summary>How far below its bearing a swinging mover's parts hang, meters: the lowest of their collision, else half a meter.</summary>
    static float HangingLength(SpaceMover mover, IReadOnlyList<SpaceMoverPart> parts)
    {
        float low = 0f; bool any = false;
        foreach (int p in mover.Parts)
        {
            if (p < 0 || p >= parts.Count) continue;
            var c = parts[p].Collision;
            for (int k = 2; k < c.Length; k += 3) { low = MathF.Max(low, mover.Pivot.Z - c[k]); any = true; }
        }
        return any && low > 0f ? low : 0.5f;
    }

    /// <summary>Puts mover <paramref name="mover"/> in <paramref name="state"/> at once, no move; false, changing nothing, for a state it doesn't have.</summary>
    public bool Set(int mover, string state, long tick)
    {
        int k = Movers[mover].StateIndex(state);
        if (k < 0) return false;
        (at[mover], from[mover], moving[mover], clip[mover], elapsed[mover], idle[mover], since[mover]) = (k, k, false, -1, 0f, 0f, tick);
        PoseNow(mover);
        return true;
    }

    /// <summary>Puts every mover in its start by night or by day at once (a game whose time is one of the two).</summary>
    public void Start(bool night)
    {
        for (int i = 0; i < Count; i++)
        {
            var m = Movers[i];
            int k = m.StateIndex(night ? m.StartNight : m.StartDay);
            startNow[i] = k >= 0 ? k : Math.Max(0, m.StateIndex(m.Rest));
            Set(i, m.States[startNow[i]], 0);
        }
    }

    /// <summary>Puts every mover in its start for <paramref name="hour"/> on day <paramref name="dayOfYear"/> (<see cref="LevelFixtures.IsNight"/>).</summary>
    public void Start(float hour, int dayOfYear) => Start(LevelFixtures.IsNight(hour, dayOfYear));

    /// <summary>A still's switch that puts every mover in one state (<see cref="Ask"/>): <c>start</c>, <c>rest</c> or a state's name.</summary>
    public const string AllSwitch = "--movers";

    /// <summary>A still's switch that puts one mover in a state, <c>name=state</c>, as often as wanted (<see cref="Ask"/>).</summary>
    public const string OneSwitch = "--mover";

    /// <summary>
    /// The states a still asks for (<c>--movers start|rest|state</c>, <c>--mover name=state</c>): every mover to <paramref name="all"/>
    /// when given (<c>start</c> leaves each at its start; <c>rest</c> puts each where the level places it; a mover without the state is
    /// left), then each <paramref name="one"/>, at once; what can't be done is said in <paramref name="problems"/>.
    /// </summary>
    public void Ask(string? all, IEnumerable<string> one, long tick, List<string> problems)
    {
        if (all is not null && !all.Equals("start", StringComparison.OrdinalIgnoreCase))
        {
            int moved = 0;
            for (int i = 0; i < Count; i++)
                if (Set(i, all.Equals("rest", StringComparison.OrdinalIgnoreCase) ? Movers[i].Rest : all, tick)) moved++;
            if (moved == 0 && Count > 0) problems.Add($"{AllSwitch} {all}: no mover has that state");
        }
        foreach (var ask in one)
        {
            int eq = ask.IndexOf('=');
            if (eq <= 0) { problems.Add($"{OneSwitch} {ask}: not name=state"); continue; }
            int m = IndexOf(ask[..eq].Trim());
            if (m < 0) { problems.Add($"{OneSwitch} {ask}: the level has no mover {ask[..eq].Trim()}"); continue; }
            if (!Set(m, ask[(eq + 1)..].Trim(), tick)) problems.Add($"{OneSwitch} {ask}: its states are {string.Join(", ", Movers[m].States)}");
        }
    }

    /// <summary>The states and the moves under way, in the movers' order.</summary>
    public void Digest(ref Fnv1a64 hash)
    {
        hash.Add(Count);
        for (int i = 0; i < Count; i++)
        {
            hash.Add(at[i]); hash.Add(from[i]); hash.Add(moving[i] ? 1 : 0); hash.Add(clip[i]); hash.Add(backward[i] ? 1 : 0);
            hash.Add(elapsed[i]); hash.Add(idle[i]); hash.Add(since[i]);
            if (!placed[i]) continue;
            hash.Add(1);
            var q = placedPose[i];
            hash.Add(q.M11); hash.Add(q.M12); hash.Add(q.M13); hash.Add(q.M21); hash.Add(q.M22); hash.Add(q.M23);
            hash.Add(q.M31); hash.Add(q.M32); hash.Add(q.M33); hash.Add(q.M41); hash.Add(q.M42); hash.Add(q.M43);
        }
    }

    /// <summary>Each mover's state, by its name, and the move under way: where from, and how far along.</summary>
    public JsonNode Keep()
    {
        var o = new JsonObject();
        for (int i = 0; i < Count; i++)
        {
            var e = new JsonObject { ["state"] = StateName(i), ["since"] = since[i] };
            if (moving[i]) { e["from"] = Movers[i].States[from[i]]; e["elapsed"] = elapsed[i]; }
            if (idle[i] > 0f) e["idle"] = idle[i];
            if (placed[i])
            {
                var q = placedPose[i];
                e["placed"] = new JsonArray(q.M11, q.M12, q.M13, q.M21, q.M22, q.M23, q.M31, q.M32, q.M33, q.M41, q.M42, q.M43);
            }
            o[Movers[i].Name] = e;
        }
        return o;
    }

    /// <summary>The kept states, by name: a mover the level no longer has, or a state it no longer has, is passed over.</summary>
    public void Restore(JsonNode kept)
    {
        if (kept is not JsonObject o) return;
        foreach (var (name, value) in o)
        {
            int m = IndexOf(name);
            if (m < 0 || value?["state"]?.GetValue<string>() is not { } s || Movers[m].StateIndex(s) < 0) continue;
            long t = value["since"] is JsonValue v && v.TryGetValue(out long tk) ? tk : 0;
            if (value["from"]?.GetValue<string>() is { } f && Movers[m].StateIndex(f) >= 0)
            {
                Set(m, f, t);
                WorkOne(m, s, t);
                if (value["elapsed"] is JsonValue ev && ev.TryGetValue(out float el) && moving[m]) { elapsed[m] = el; PoseNow(m); }
            }
            else Set(m, s, t);
            if (value["idle"] is JsonValue iv && iv.TryGetValue(out float id)) idle[m] = id;
            if (value["placed"] is JsonArray pa && Kept(pa) is { } pose) Place(m, pose);
            else Unplace(m);
        }
    }

    /// <summary>A kept placed pose (twelve numbers, its rows' first three each), or null when it isn't one.</summary>
    static Matrix4x4? Kept(JsonArray a)
    {
        if (a.Count != 12) return null;
        var f = new float[12];
        for (int k = 0; k < 12; k++) if (a[k] is not JsonValue v || !v.TryGetValue(out f[k])) return null;
        return new Matrix4x4(f[0], f[1], f[2], 0f, f[3], f[4], f[5], 0f, f[6], f[7], f[8], 0f, f[9], f[10], f[11], 1f);
    }
}

/// <summary>
/// The system that moves the level's parts on each tick (Vitomir's own): <see cref="LevelMovers.Step"/> by a tick's seconds, in
/// <see cref="Phase.Move"/> before the bodies move, so a body meets a part where it is this tick.
/// </summary>
public sealed class LevelMoversSystem : ISystem
{
    /// <summary>The system's name in the world's schedule.</summary>
    public const string Name = "platform.level-movers";

    /// <summary>Moves each mover under way on by one tick (nothing for a world without the service).</summary>
    public void Run(World world)
    {
        if (world.TryService<LevelMovers>(out var movers) && movers.Count > 0) movers.Step(World.TickSeconds, world.Tick);
    }
}
