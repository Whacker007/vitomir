// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// What each switch of the Fixes page does ticked and unticked, in a player's words (Vitomir's own).
namespace Vitomir.Engine.Features;

/// <summary>
/// The Fixes page's hints, said plainly (Vitomir's own): for every switch a player can tick, what happens <b>on</b> and what happens
/// <b>off</b>, as the hover hint shows them (<c>FixesPage.Hint</c>), so that each option is clear about what
/// it does when set. Kept apart from the declarations, whose one line (<see cref="Feature.What"/>) is the console's and the
/// docs' shorthand. Every switch has its pair (<c>FixesPageTests</c>), so a new one cannot reach the page without them.
/// </summary>
public static class FeatureHints
{
    /// <summary>The on and off of a switch by its id (<c>fixes.gunreach</c>), or null when it has none.</summary>
    public static (string On, string Off)? Of(Feature feature) => All.TryGetValue(feature.Id, out var pair) ? pair : null;

    /// <summary>Every switch's pair, by id.</summary>
    public static readonly IReadOnlyDictionary<string, (string On, string Off)> All = new Dictionary<string, (string, string)>
    {
        // With a note of what the fix can cost in play.
        ["fixes.bodycollision"] = ("A character moved with the keyboard stops at walls and corners instead of clipping into them. "
                                   + "This fix can cause increased issues with driving mode and getting caught on invisible boundaries and objects. "
                                   + "Turn this off if that behavior becomes excessive.",
                                   "Keyboard movement walks right up to walls and edges, like click-to-move in the original."),
        ["fixes.shapetorch"] = ("a character who changes shape puts its torch away until the shape ends, so a wolf can bite.",
                                "Original v1.1 behavior: the torch stays in hand and the new shape can't attack."),
        ["fixes.netprops"] = ("Objects only the host creates (such as another player's torch flame) are sent to every player.",
                              "Original v1.1 behavior: players don't see them."),
        ["fixes.berserker"] = ("the Berserker weapon's strongest frenzy works.",
                               "Original v1.1 behavior: its script fails at that level and nothing happens."),
        ["fixes.wakeonhit"] = ("NPCs held in place by a script 'awaken' and attack when damaged by a party member, at any range.",
                               "Original v1.1 behavior: it keeps standing there."),
        ["fixes.gunreach"] = ("a gun fired at the very edge of its range hits.",
                              "Original v1.1 behavior: shots from the last few steps of the range fall short."),
        ["fixes.heldattack"] = ("holding the attack button on an enemy attacks as soon as the character can, after a cast or a stagger too. Needs Auto Repeat Attack.",
                                "holding it only finishes the current swing."),
        ["fixes.movespeed"] = ("walk and run animations play at the speed the character is really moving.",
                               "Original v1.1 behavior: they play at a fixed rate."),
        ["fixes.matchedgait"] = ("Leg animation speed matches the character's movement speed - no foot sliding.",
                                 "Move Speed timing only."),
        ["fixes.glowcolours"] = ("what the pointer is over glows yellow for a door or chest and red for an enemy, the colors the original asks for.",
                                 "cyan doors and blue enemies, as the original shows them on today's PCs."),
        ["fixes.liverollover"] = ("the name box under the pointer keeps updating while you hold still (blood rising as you feed).",
                                  "Original v1.1 behavior: it updates only when the pointer moves."),
        ["fixes.soakedvoid"] = ("Fortitude and Skin of the Adder flash white when they soak a whole blow.",
                                "Original v1.1 behavior: no flash."),
        ["qol.quickequip"] = ("Shift + right-click an item in the inventory to put it on or take it off.",
                              "Original v1.1 behavior: drag items to equip them."),
        ["qol.driving"] = ("steer your character with the keyboard as well as by clicking.",
                           "Original v1.1 behavior: clicking only."),
        ["qol.camera"] = ("the mouse wheel zooms, the arrow keys turn the camera and a middle-button drag swivels it.",
                          "the original's camera controls only."),
        ["qol.freecamera"] = ("Ctrl+P lets the camera fly free of the character, and back.",
                              "no free camera (the original had it only for developers)."),
        ["qol.soakpie"] = ("the soak wedge on a portrait fills evenly from 0 to 100.",
                           "Original v1.1 behavior: empty below 15 and full from 86."),
        ["qol.keys"] = ("the game uses the keys you set on the Keys page.",
                        "the original's fixed keys, whatever the Keys page says."),
        ["qol.alttab"] = ("Alt+Tab switches away from the game even while it has the keyboard.",
                          "Alt+Tab may not get out of the game."),
        ["qol.winkey"] = ("the Windows key does nothing while you play, so it can't throw you to the desktop.",
                          "the Windows key opens the Start menu as usual."),
        ["qol.whisperecho"] = ("a whisper you send also shows in your own chat.",
                               "Original v1.1 behavior: you don't see what you whispered."),
        ["qol.filmvolume"] = ("movies play at the Sound slider's volume.",
                              "Original v1.1 behavior: movies play at full volume."),
        ["qol.relock"] = ("the pointer lock (Ctrl + middle button) comes back on after menus, conversations, cutscenes and level changes.",
                          "anything that takes the camera turns the lock off."),
        ["qol.skipopening"] = ("the logo and the trailer are skipped when the game starts.",
                               "Original v1.1 behavior: they play each time."),
        ["qol.skipstoryfilms"] = ("the story's movies, including a new game's opening movie, are skipped as if you pressed Escape. Single player only.",
                                  "every movie plays."),
        ["qol.dropcells"] = ("an item you put down in the inventory lands in the cells it covers most.",
                             "Original v1.1 behavior: it shifts up and left."),
        ["qol.heldshift"] = ("holding Shift with the attack button keeps using the second attack.",
                             "Original v1.1 behavior: Shift gives the second attack once, then the first."),
        ["qol.spawnwalls"] = ("creatures that appear during play (a rat out of a barrel) stay on the floor's paths.",
                              "Original v1.1 behavior: they can run straight through walls."),
        ["qol.partyorder"] = ("drag a companion's portrait along the bar to change the party's order.",
                              "the party stays in the order its members joined."),
    };
}
