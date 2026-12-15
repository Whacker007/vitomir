// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text.Json.Nodes;
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.Core;

/// <summary>
/// How a game's time passes: given the real time of each shown frame, when the world takes a step. The program passes in each
/// frame's time (<see cref="Elapse"/>), holds the game while a menu is open (<see cref="Hold"/>), steps the world once for each
/// <see cref="TakeTick"/> that returns true, and draws the picture <see cref="Between"/> the last step and the next. What a step
/// does never depends on real time, only on how many steps there are, so a recording of each step's input replays the same under
/// any policy. A module picks its policy when it registers (<see cref="WorldBuilder.UseTime"/>); the default is <see cref="FixedTime"/>.
/// </summary>
public interface ITimePolicy
{
    /// <summary>The policy's name, for the log.</summary>
    string Name { get; }

    /// <summary>Adds a shown frame's real time, in seconds, as the program measured (and capped) it.</summary>
    void Elapse(double seconds);

    /// <summary>Holds the game (a menu is open): the time so far is dropped and no step is due.</summary>
    void Hold();

    /// <summary>Returns true when a step is due now (and counts it as taken); call until it returns false.</summary>
    bool TakeTick();

    /// <summary>How far time has moved from the last step toward the next, 0 to 1, for drawing between steps.</summary>
    float Between { get; }

    /// <summary>
    /// Returns the game's time after <paramref name="ticks"/> steps, in seconds (<see cref="World.Seconds"/>): whole ticks of
    /// <see cref="World.TickSeconds"/>, unless the policy's steps have another length, as <see cref="FrameTime"/>'s do.
    /// </summary>
    double SecondsAfter(long ticks) => ticks / (double)World.TicksPerSecond;
}

/// <summary>
/// The platform's default: whole ticks of <see cref="World.TickSeconds"/> (1/120 s). Frame times are added up and a tick is due for
/// every 1/120 s; the remainder says how far between ticks the picture is drawn. A recording keeps each tick's input.
/// </summary>
[Preview]
public sealed class FixedTime : ITimePolicy, IKeptState
{
    double accumulator;

    JsonNode IKeptState.Keep() => new JsonObject { ["accumulator"] = accumulator };

    void IKeptState.Restore(JsonNode state) => accumulator = state["accumulator"]!.GetValue<double>();

    public string Name => "fixed";

    public void Elapse(double seconds) => accumulator += seconds;

    public void Hold() => accumulator = 0;

    public bool TakeTick()
    {
        if (accumulator < World.TickSeconds) return false;
        accumulator -= World.TickSeconds;
        return true;
    }

    public float Between => (float)(accumulator / World.TickSeconds);
}

/// <summary>
/// One step for each shown frame, using that frame's own time: the Classic game's policy (the original game steps each frame by
/// its measured time, which its own loop caps). <see cref="FrameSeconds"/> is the time the step covers; a recording keeps each
/// frame's time with its input. Nothing is drawn between steps.
/// </summary>
[Preview]
public sealed class FrameTime : ITimePolicy, IKeptState
{
    bool due;

    JsonNode IKeptState.Keep() => new JsonObject { ["due"] = due, ["frameSeconds"] = FrameSeconds, ["frames"] = Frames, ["seconds"] = Seconds };

    void IKeptState.Restore(JsonNode state)
    {
        due = state["due"]!.GetValue<bool>();
        FrameSeconds = state["frameSeconds"]!.GetValue<double>();
        Frames = state["frames"]!.GetValue<long>();
        Seconds = state["seconds"]?.GetValue<double>() ?? 0;     // a save from before the policy kept its time
    }

    public string Name => "frame";

    /// <summary>The last frame's time, in seconds, which its step is given.</summary>
    public double FrameSeconds { get; private set; }

    /// <summary>How many frames have been passed in so far.</summary>
    public long Frames { get; private set; }

    /// <summary>The total time of every step taken: the game's time (<see cref="World.Seconds"/> under this policy).</summary>
    public double Seconds { get; private set; }

    /// <summary>Returns the total of the steps' own times (<see cref="Seconds"/>), however many ticks they were.</summary>
    public double SecondsAfter(long ticks) => Seconds;

    public void Elapse(double seconds)
    {
        FrameSeconds = seconds;
        Frames++;
        due = true;
    }

    public void Hold() => due = false;

    public bool TakeTick()
    {
        if (!due) return false;
        due = false;
        Seconds += FrameSeconds;
        return true;
    }

    public float Between => 0f;
}

/// <summary>
/// Real time divided into rounds (the Tactical module's policy): ticks of 1/120 s, as in <see cref="FixedTime"/>, counted into
/// rounds of <see cref="RoundTicks"/>. The clock can be paused (by the player, or by a rule such as <see cref="PauseAtRoundEnd"/>);
/// while it is, no tick is due and the passing time is dropped. Each round's end raises <see cref="RoundEnded"/>. Where rounds fall
/// depends only on the ticks taken, so a recording of each tick's input replays them the same.
/// </summary>
[Preview]
public sealed class RoundsTime : ITimePolicy, IKeptState
{
    readonly FixedTime ticks = new();

    JsonNode IKeptState.Keep() => new JsonObject
    {
        ["ticks"] = ((IKeptState)ticks).Keep(),
        ["round"] = Round,
        ["tickInRound"] = TickInRound,
        ["paused"] = Paused,
        ["pauseAtRoundEnd"] = PauseAtRoundEnd,
    };

    void IKeptState.Restore(JsonNode state)
    {
        ((IKeptState)ticks).Restore(state["ticks"]!);
        Round = state["round"]!.GetValue<long>();
        TickInRound = state["tickInRound"]!.GetValue<int>();
        Paused = state["paused"]!.GetValue<bool>();
        PauseAtRoundEnd = state["pauseAtRoundEnd"]!.GetValue<bool>();
    }

    /// <summary>Creates rounds of <paramref name="roundTicks"/> ticks each (120 ticks is one second).</summary>
    public RoundsTime(int roundTicks)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(roundTicks, 1);
        RoundTicks = roundTicks;
    }

    public string Name => "rounds";

    /// <summary>The ticks in a round.</summary>
    public int RoundTicks { get; }

    /// <summary>Whether the clock stops at each round's end, until <see cref="Resume"/>.</summary>
    public bool PauseAtRoundEnd { get; set; }

    /// <summary>How many rounds have finished so far.</summary>
    public long Round { get; private set; }

    /// <summary>Ticks taken in the current round.</summary>
    public int TickInRound { get; private set; }

    /// <summary>Whether the clock is paused.</summary>
    public bool Paused { get; private set; }

    /// <summary>Raised when a round ends, with the number of rounds finished.</summary>
    public event Action<long>? RoundEnded;

    /// <summary>Stops the clock: no tick is due until <see cref="Resume"/>.</summary>
    public void Pause()
    {
        Paused = true;
        ticks.Hold();
    }

    /// <summary>Starts the clock again.</summary>
    public void Resume() => Paused = false;

    public void Elapse(double seconds)
    {
        if (!Paused) ticks.Elapse(seconds);
    }

    public void Hold() => ticks.Hold();

    public bool TakeTick()
    {
        if (Paused || !ticks.TakeTick()) return false;
        if (++TickInRound == RoundTicks)
        {
            TickInRound = 0;
            Round++;
            if (PauseAtRoundEnd) Pause();
            RoundEnded?.Invoke(Round);
        }
        return true;
    }

    public float Between => Paused ? 0f : ticks.Between;
}
