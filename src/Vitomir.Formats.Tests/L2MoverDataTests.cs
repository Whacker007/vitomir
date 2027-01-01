// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Formats.L2;

namespace Vitomir.Formats.Tests;

/// <summary>A level's moving parts' poses and collision kept beside its manifest (<see cref="L2MoverPartsChunk"/>), not in its text.</summary>
public class L2MoverDataTests
{
    static L2Manifest WithParts() => new()
    {
        Format = L2Manifest.FormatName, Version = L2Manifest.Version2, Name = "gate",
        Movers = [new L2Mover { Name = "leaf", Motion = "turn", States = ["shut", "open"] }],
        MoverParts =
        [
            new L2MoverPart { Mover = 0, Node = "leaf", Material = 3, Poses = [[1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0], [0.5f, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]],
                              Collision = [.. Enumerable.Range(0, 9 * 5000).Select(i => i * 0.001f)] },
            new L2MoverPart { Mover = 0, Node = "leaf_wicket", Poses = [], Collision = [] },
        ],
    };

    static string Folder()
    {
        var f = Path.Combine(Path.GetTempPath(), "vitomir-l2-movers-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(f);
        return f;
    }

    [Fact]
    public void A_manifests_moving_parts_are_written_beside_it_and_read_back_whole()
    {
        string folder = Folder();
        try
        {
            var manifest = WithParts();
            L2Package.WriteManifest(folder, manifest);
            Assert.Equal(45_000, manifest.MoverParts![0].Collision.Length);   // the manifest given is left as it was
            Assert.Null(manifest.MoverData);
            Assert.True(File.Exists(Path.Combine(folder, L2MoverPartsChunk.File)));
            string text = File.ReadAllText(Path.Combine(folder, L2Package.ManifestFile));
            Assert.True(text.Length < 4_000, $"the manifest is {text.Length} characters");   // 45,000 numbers as text would be ~400 KB
            Assert.Contains("\"moverData\": \"movers.cell\"", text);
            var read = L2Package.Open(folder).Manifest;
            Assert.Equal(L2MoverPartsChunk.File, read.MoverData);
            var (a, b) = (manifest.MoverParts![0], read.MoverParts![0]);
            Assert.Equal((a.Mover, a.Node, a.Material), (b.Mover, b.Node, b.Material));
            Assert.Equal(a.Poses.Count, b.Poses.Count);
            for (int i = 0; i < a.Poses.Count; i++) Assert.Equal(a.Poses[i], b.Poses[i]);
            Assert.Equal(a.Collision, b.Collision);
            Assert.Empty(read.MoverParts[1].Poses);
            Assert.Empty(read.MoverParts[1].Collision);
            // Written again from what was read, the same bytes.
            string second = Folder();
            try
            {
                L2Package.WriteManifest(second, read);
                Assert.Equal(File.ReadAllBytes(Path.Combine(folder, L2MoverPartsChunk.File)), File.ReadAllBytes(Path.Combine(second, L2MoverPartsChunk.File)));
                Assert.Equal(text, File.ReadAllText(Path.Combine(second, L2Package.ManifestFile)));
            }
            finally { Directory.Delete(second, true); }
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void A_package_cooked_before_keeps_its_parts_in_its_manifest_and_opens_as_before()
    {
        string folder = Folder();
        try
        {
            var manifest = WithParts();
            File.WriteAllText(Path.Combine(folder, L2Package.ManifestFile), manifest.Write());   // the old way: every number in the text
            var read = L2Package.Open(folder).Manifest;
            Assert.Null(read.MoverData);
            Assert.Equal(manifest.MoverParts![0].Collision, read.MoverParts![0].Collision);
            Assert.Equal(manifest.MoverParts[0].Poses[1], read.MoverParts[0].Poses[1]);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void A_level_with_no_moving_parts_writes_no_data_file()
    {
        string folder = Folder();
        try
        {
            var manifest = WithParts();
            (manifest.Movers, manifest.MoverParts) = (null, null);
            L2Package.WriteManifest(folder, manifest);
            Assert.False(File.Exists(Path.Combine(folder, L2MoverPartsChunk.File)));
            Assert.Null(L2Package.Open(folder).Manifest.MoverData);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void A_data_file_that_doesnt_match_its_manifest_is_refused_by_name()
    {
        string folder = Folder();
        try
        {
            L2Package.WriteManifest(folder, WithParts());
            var path = Path.Combine(folder, L2Package.ManifestFile);
            var shorter = WithParts();
            shorter.MoverParts!.RemoveAt(1);
            shorter.MoverParts[0].Poses = [];
            shorter.MoverParts[0].Collision = [];
            shorter.MoverData = L2MoverPartsChunk.File;
            File.WriteAllText(path, shorter.Write());   // one part listed, the file holds two
            var e = Assert.Throws<NodFormatException>(() => L2Package.Open(folder));
            Assert.Contains("2 moving parts, the manifest lists 1", e.Message);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void A_carts_tipping_clips_go_between_down_and_up()
    {
        Assert.Equal(("down", "up"), L2Mover.Known("lift"));
        Assert.Equal(("up", "down"), L2Mover.Known("set_down"));
        Assert.Equal(("down", "up"), L2Mover.Known("pole_up"));
        Assert.Equal(("up", "down"), L2Mover.Known("pole_down"));
        Assert.Equal(("shut", "off"), L2Mover.Known("lift_off"));   // a lid lifted off is not a cart lifted
    }

    [Fact]
    public void A_layouts_part_may_be_carried_by_another_and_held_at_a_point()
    {
        var problems = new List<string>();
        var map = L2LayoutMovers.FromLayout(System.Text.Json.Nodes.JsonNode.Parse("""
            { "parts": [ { "name": "cart_a", "meshes": { "drawn": "eg01_cart_a" } },
                         { "name": "cart_a_body", "meshes": { "drawn": "eg01_cart_a_body" }, "carriedBy": "cart_a", "hold": [1, 2, 0.9], "holdFacing": [0, 1, 0] },
                         { "name": "stray", "meshes": { "drawn": "eg01_stray" }, "carriedBy": "nobody" } ] }
            """), problems);
        Assert.Equal("eg01_cart_a", map["eg01_cart_a_body"].CarriedBy);
        Assert.Equal([1f, 2f, 0.9f], map["eg01_cart_a_body"].Hold!);
        Assert.Equal([0f, 1f, 0f], map["eg01_cart_a_body"].HoldFacing!);
        Assert.Null(map["eg01_stray"].CarriedBy);
        Assert.Contains(problems, p => p.Contains("carried by nobody"));
        // The levels' own layouts keep the list under `items`, a note beside it: read the same.
        var wrapped = L2LayoutMovers.FromLayout(System.Text.Json.Nodes.JsonNode.Parse("""
            { "parts": { "note": "round 42", "items": [ { "name": "cart_a", "meshes": { "drawn": "eg01_cart_a" } },
                         { "name": "cart_a_body", "meshes": { "drawn": "eg01_cart_a_body" }, "carriedBy": "cart_a", "start": "down" } ] } }
            """), []);
        Assert.Equal("eg01_cart_a", wrapped["eg01_cart_a_body"].CarriedBy);
        Assert.Equal("down", wrapped["eg01_cart_a_body"].Day);
        // A plain list takes its assets' own clips; one beside a note only when it says so.
        Assert.True(L2LayoutMovers.AssetClips(System.Text.Json.Nodes.JsonNode.Parse("""{ "parts": [] }""")));
        Assert.False(L2LayoutMovers.AssetClips(System.Text.Json.Nodes.JsonNode.Parse("""{ "parts": { "items": [] } }""")));
        Assert.True(L2LayoutMovers.AssetClips(System.Text.Json.Nodes.JsonNode.Parse("""{ "parts": { "assetClips": true, "items": [] } }""")));
        Assert.False(L2LayoutMovers.AssetClips(null));
        Assert.Contains("clip", L2Mover.Motions);   // the level assets' part that moves only as its clips key it
    }

    [Fact]
    public void A_parts_clip_named_verb_first_is_the_verbs_and_a_ring_or_a_whole_turn_ends_where_it_began()
    {
        Assert.Equal(("down", "up"), L2Mover.Known("lift_lid"));      // the censer's lid up its chain
        Assert.Equal(("up", "down"), L2Mover.Known("lower_lid"));
        Assert.Null(L2Mover.Known("steer_l"));
        Assert.Equal(("set", "sprung"), L2Mover.Known("spring"));    // the mousetrap's pair
        Assert.Equal(("sprung", "set"), L2Mover.Known("set"));
        Assert.Equal(("off", "shut"), L2Mover.Known("set_on"));      // a bung's set on stays a bung's, not the trap's
        Assert.Equal(("up", "down"), L2Mover.Known("set_down"));
        Assert.Equal(("up", "down"), L2Mover.Known("drop"));         // the cauldron's bail, down and back by `lift`
        Assert.Equal(("open", "folded"), L2Mover.Known("fold"));     // the faldstool
        Assert.Equal(("folded", "open"), L2Mover.Known("unfold"));
        Assert.Null(L2Mover.Known("turn_over"));                     // the hourglass: a state of its own, from rest
        Assert.Equal(("down", "up"), L2Mover.Known("hoist"));       // a crane's hook, lowered by `lower`
        foreach (var round in new[] { "ring", "toll", "sway", "weigh", "tip_l", "tip_r", "level", "blow", "roll", "roll_front", "roll_rear" })
            Assert.True(L2Mover.Round(round), round);
        foreach (var not in new[] { "open", "lift", "lower", "steer_l", "lift_off" })
            Assert.False(L2Mover.Round(not), not);
    }
}
