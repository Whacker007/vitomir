// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Text;
using Vitomir.Engine.World;
using Vitomir.Formats;

namespace Vitomir.Engine.Tests;

/// <summary>
/// **Which chronicle a place belongs to when two chronicles name it** (<see cref="ChronicleSet.For(string, string, Chronicle?)"/>):
/// the one being played, as 1.1 has only that one loaded. A mod's chronicle can start in 1.1's own places — Age of
/// Redemption's starts in the convent — and was given 1.1's Prague by the set's own answer, so the convent's scripts'
/// <c>Jump("ConventAfter", 0)</c> went to a location 1.1's Prague does not have and did nothing. Nothing here needs the game:
/// the two chronicles are made-up ones of the same shape.
/// </summary>
public class ChronicleOwnerTests
{
    // 1.1's start (its flags are Prague's): unchained, so it sorts first.
    const string Base = """
        location Convent    P1_CNVT.nil  CNVT_3_1.nsd  map.nui  mapConvent  0x20
        location Haven      P1_HAVN.nil  HAVN_7_7.nsd  map.nui  mapHaven    0x20
        script BaseChronicle
        flags 0x10000
        """;

    // A mod's (its flags are Age of Redemption's): chained, so it sorts after; two locations on the convent's level and two on the haven's.
    const string Mod = """
        location Convent      P1_CNVT.nil  CNVT_3_1.nsd  map.nui  mapConvent  0x20
        location ConventAfter P1_CNVT.nil  CNVT_3_3.nsd  map.nui  mapConvent  0x20
        location Haven        P1_HAVN.nil  HAVN_7_7.nsd  map.nui  mapHaven    0x20
        location HavenReturn  P1_HAVN.nil  HAVN_25_1.nsd map.nui  mapHaven    0x20
        script ModChronicle
        flags 0x10009
        """;

    static Chronicle Read(string text, string name) => new(NscChronicle.Read(Encoding.Latin1.GetBytes(text), name + ".nsc"));

    static (ChronicleSet Set, Chronicle Base, Chronicle Mod) Two()
    {
        var b = Read(Base, "base");
        var m = Read(Mod, "mod_sp");
        return (ChronicleSet.Of(m, b), b, m);
    }

    [Fact]
    public void The_set_alone_gives_a_shared_scene_to_the_unchained_chronicle()
    {
        var (set, b, _) = Two();
        Assert.Same(b, set.For("CNVT_3_1.nsd", "P1_CNVT")!.Value.Chronicle);
        Assert.Same(b, set.For("CNVT_3_1.nsd", "P1_CNVT", null)!.Value.Chronicle);
    }

    [Fact]
    public void The_chronicle_being_played_owns_a_place_it_names()
    {
        var (set, _, m) = Two();
        m.Current = m.Find("Convent");
        var where = set.For("CNVT_3_1.nsd", "P1_CNVT", m)!.Value;
        Assert.Same(m, where.Chronicle);
        Assert.Equal("Convent", where.Name);
        Assert.Equal(["ModChronicle"], where.Chronicle.Data.Scripts);
        // So its scripts' Jump finds the mod's own location.
        Assert.True(where.Chronicle.Jump("ConventAfter", 0));
    }

    [Fact]
    public void A_scene_is_found_before_a_level_and_the_current_location_first_in_each()
    {
        var (set, _, m) = Two();
        // In the haven, arriving at the haven's other scene: the scene's location, not the current one on the same level.
        m.Current = m.Find("Haven");
        Assert.Equal("HavenReturn", set.For("HAVN_25_1.nsd", "P1_HAVN", m)!.Value.Name);
        // A location whose scene a script changed to another's (1.1's ChangeScene) is still the one the party is in.
        m.Current = m.Find("Convent");
        Assert.True(m.ChangeScene("Convent", "CNVT_3_3.nsd"));
        Assert.Equal("Convent", set.For("CNVT_3_3.nsd", "P1_CNVT", m)!.Value.Name);
        // A level alone: the current location when it is on it.
        Assert.Equal("Convent", set.For("", "P1_CNVT", m)!.Value.Name);
    }

    [Fact]
    public void A_place_the_played_chronicle_does_not_name_is_the_sets_answer()
    {
        var (set, b, m) = Two();
        m.Current = 0;
        var other = Read("location Elsewhere  X1_ELSE.nil  ELSE_1_1.nsd  map.nui  mapElse  0x20\nscript OtherChronicle\n", "other");
        var three = ChronicleSet.Of(m, b, other);
        Assert.Same(other, three.For("ELSE_1_1.nsd", "X1_ELSE", m)!.Value.Chronicle);
        Assert.Null(set.For("NONE_1_1.nsd", "X9_NONE", m));
    }
}
