// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Space;

namespace Vitomir.Platform.Tests;

/// <summary>
/// A level opened as a game asks it (the API's <see cref="ILevelSpaces"/>, <see cref="LevelStarts"/>,
/// <see cref="BuiltInGround"/>, <see cref="Ladder.OnFace"/>): the platform's levels open a ground built in code by its name and say
/// whether a folder holds a package; a level's starts are found by number (held to the list's ends) and by name (any case), and a
/// name it does not have is refused with the names it has; the places and the navigation's size are the level's, through the API;
/// a ladder's face is the platform's ladders' rule, one ladder at a time.
/// </summary>
public sealed class LevelSpacesTests
{
    [Fact]
    public void The_platform_s_levels_open_a_ground_built_in_code_and_know_a_package_from_a_folder()
    {
        ILevelSpaces levels = new LevelSpaces();
        Assert.True(levels.IsBuiltIn(BuiltInGround.Range));
        Assert.False(levels.IsBuiltIn("levels/eastgate.l2"));
        var range = levels.Open(BuiltInGround.Range);
        Assert.StartsWith("range (built in code", range.Name);
        Assert.True(range.Triangles > 0);
        Assert.True(range.Navigation!.Polygons > 0);                                   // the navigation's size, through the API
        Assert.Equal(PlaceKind.Free, range.Places.Whole);                              // the range is a free place, through the API
        Assert.Throws<IOException>(() => levels.Open("builtin:nowhere"));
        var folder = Directory.CreateTempSubdirectory("vitomir-level-").FullName;
        try
        {
            Assert.False(levels.IsPackage(folder));
            File.WriteAllText(Path.Combine(folder, "level.json"), "{}");
            Assert.True(levels.IsPackage(folder));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void A_start_is_found_by_number_or_by_name_and_an_unknown_name_is_refused_with_the_names()
    {
        var range = new LevelSpaces().Open(BuiltInGround.Range);
        var starts = LevelStarts.Of(range).ToList();
        Assert.NotEmpty(starts);
        Assert.True(LevelStarts.TryFind(range, "", out int none, out _));
        Assert.Equal(0, none);
        Assert.True(LevelStarts.TryFind(range, "99", out int held, out _));
        Assert.Equal(starts.Count - 1, held);                                          // held to the list's end
        Assert.True(LevelStarts.TryFind(range, starts[0].Name.ToUpperInvariant(), out int named, out _));
        Assert.Equal(0, named);
        Assert.False(LevelStarts.TryFind(range, "nowhere", out _, out string error));
        Assert.Contains("has no start of that name", error);
        Assert.Contains(starts[0].Name, error);
    }

    [Fact]
    public void A_ladder_s_face_is_the_platform_s_ladders_rule_one_ladder_at_a_time()
    {
        // A 3 m ladder at the origin, its climbing side looking out along −y, 0.5 m wide.
        var ladder = new Ladder(0, "ladder 0", Vector3.Zero, new Vector3(0, 0, 3f), 0.5f, -Vector3.UnitY);
        Assert.True(ladder.OnFace(new Vector3(0, 0.1f, 1.5f)));                        // on the face, halfway up
        Assert.False(ladder.OnFace(new Vector3(0, 0.5f, 1.5f)));                       // too far behind the face
        Assert.False(ladder.OnFace(new Vector3(0.4f, 0, 1.5f)));                       // past its side
        Assert.False(ladder.OnFace(new Vector3(0, 0, 3.05f)));                         // the top floor's own edge
        Assert.True(ladder.OnFace(new Vector3(0, 0, 3.5f)));                           // the rails over the top
    }
}
