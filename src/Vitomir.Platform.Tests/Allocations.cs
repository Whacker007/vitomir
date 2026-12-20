// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Measuring that a tick allocates nothing, for the platform's tests (the reimagined campaign's repository keeps a copy of its own).
using System.Reflection;
using Vitomir.Platform.Core;

namespace Vitomir.Platform.Tests;

/// <summary>The collection the allocation tests run in: alone, after every other test, never beside one.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AllocationCollection
{
    public const string Name = "allocations";
}

/// <summary>
/// Measuring that a tick allocates nothing, for the allocation tests.
///
/// <para><b>Why so</b>: <c>A_tick_of_bodies_making_moves_allocates_nothing</c> failed once on a Windows PC (1,360 bytes
/// in 600 ticks, <c>dotnet test</c>, Debug, 16 threads) and passed alone and on every rerun. What a thread allocates
/// is counted for the thread, and on it the runtime makes one-offs of its own now and then (a method tiered up, a type
/// first loaded, a test beside it on the same thread between its awaits); the code under test allocating per tick or
/// per event allocates in every window it runs. So the tests run in a collection of their own with nothing beside
/// them (<see cref="AllocationCollection"/>), each window is measured more than once (<see cref="None"/>: a fresh world
/// run the same way, or the same world's next window), and a test fails only when <b>every</b> measure allocated — a
/// real allocation shows in all of them, a one-off in one. And every event queue the world registers is given room
/// first and turned over each tick (<see cref="Queues"/>, <see cref="Warm"/>), not a hand-kept list: a queue left off
/// such a list (the earlier build's <c>EdgeStopped</c>, <c>ClimbedDown</c>, <c>NoStandLanded</c>, <c>SprintKept</c>,
/// <c>SupernaturalSpeed</c>, the earlier build's <c>PlayerStopped</c>) grows its list the first time its event fires in the window,
/// once, and is never emptied.</para>
/// </summary>
internal static class Allocations
{
    /// <summary>How many times a window is measured.</summary>
    public const int Measures = 2;

    /// <summary>How many events of a kind each queue's lists are given room for before measuring.</summary>
    public const int Room = 64;

    static readonly FieldInfo QueuesField = typeof(World).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
        .Single(f => f.FieldType == typeof(List<IEventQueue>));

    /// <summary>Returns every event queue <paramref name="world"/> registers, in its order.</summary>
    public static IEventQueue[] Queues(World world) => [.. (List<IEventQueue>)QueuesField.GetValue(world)!];

    /// <summary>
    /// Gives both lists of every event queue of <paramref name="world"/> room for <see cref="Room"/> events (a list's first
    /// growths, once a world) and leaves them empty.
    /// </summary>
    public static IEventQueue[] Warm(World world)
    {
        var queues = Queues(world);
        foreach (var q in queues)
        {
            var publish = q.GetType().GetMethod(nameof(EventQueue<int>.Publish))!;
            object[] one = [Activator.CreateInstance(q.GetType().GetGenericArguments()[0])!];
            for (int turn = 0; turn < 2; turn++)
            {
                for (int i = 0; i < Room; i++) publish.Invoke(q, one);
                q.TurnOver();
            }
            q.TurnOver();
        }
        return queues;
    }

    /// <summary>
    /// Measures <paramref name="window"/> (which runs a window and returns the bytes the thread allocated in it) up to
    /// <see cref="Measures"/> times, and fails only when every measure allocated.
    /// </summary>
    public static void None(string what, Func<long> window)
    {
        var spent = new long[Measures];
        for (int i = 0; i < Measures; i++)
        {
            spent[i] = window();
            if (spent[i] == 0) return;
        }
        Assert.Fail($"{what}: allocated in every measure ({string.Join(", ", spent)} bytes)");
    }
}
