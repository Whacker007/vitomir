// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's own interface actions that a player module can bind; the game reads them from here.
using Vitomir.Platform.Modules;

namespace Vitomir.Platform.PlayerModules;

/// <summary>
/// One of Vitomir's own interface actions that a player module can bind an element of its interface layouts to: its name in a
/// <c>module.json</c>'s <c>actions</c>, a description of what it does, whether it changes the rules (it opens something where 1.1
/// wouldn't, which makes a rules module), and, when one of 1.1's status bar elements already does the same, that element (and
/// whether it is that element's right-click: disperse is the regroup button's right-click).
/// </summary>
[Preview]
public sealed record InterfaceAction(string Name, string Words, bool Rules = false, string? BarElement = null, bool Right = false)
{
    /// <summary>The module whose code provides it (the module SDK, since 1.2.0), or null for one of Vitomir's own.</summary>
    public string? Provider { get; init; }
}

/// <summary>
/// The fixed list of interface actions a module's element can be bound to (the player documents list the same ones; new ones are
/// added only here), 1.1's own status bar elements (a binding on one of them is ignored; it keeps 1.1's behavior), and how a
/// module's bindings are resolved.
/// <para>A module's <c>actions</c> maps an element's name (as its <c>.nui</c> names it; 1.1 reads names case-insensitively) to an
/// action's name: <c>"actions": { "sbVault": "open-vault", "sbLvlUp": "open-advancement" }</c>. In release 1 the bindings take effect
/// on the status bars (<c>statusBarSP.nui</c>, <c>statusBarMP.nui</c>): clicking an element 1.1 doesn't know runs its action.</para>
/// </summary>
[Preview]
public static class InterfaceActions
{
    /// <summary>The actions, in the order the documents list them.</summary>
    public static readonly InterfaceAction[] All =
    [
        new("open-advancement", "opens the advancement screen for the character steered (experience spent on traits and disciplines)", Rules: true),
        new("open-vault", "opens the vault (the haven's chest) beside the inventory, wherever the character steered is", Rules: true),
        new("open-map", "opens the map, as the map button", BarElement: "sbMapButton"),
        new("open-inventory", "opens or closes the inventory, as its button", BarElement: "sbInventoryButton"),
        new("open-disciplines", "opens or closes the disciplines, as their button", BarElement: "sbDisciplineButton"),
        new("open-quests", "opens or closes the quests, as their button", BarElement: "sbQuestButton"),
        new("open-character-sheet", "opens or closes the character sheet, as its button", BarElement: "sbCharacterButton"),
        new("stance-attack", "the party's attack stance, as its button", BarElement: "sbAttackRadio"),
        new("stance-neutral", "the party's neutral stance, as its button", BarElement: "sbNeutralRadio"),
        new("stance-defense", "the party's defensive stance, as its button", BarElement: "sbDefenseRadio"),
        new("regroup", "the party regroups, as the regroup button", BarElement: "sbRegroupButton"),
        new("disperse", "the party disperses, as the regroup button's right click", BarElement: "sbRegroupButton", Right: true),
        new("quick-use-1", "uses the item in the first quick-use slot, as its key"),
        new("quick-use-2", "uses the item in the second quick-use slot"),
        new("quick-use-3", "uses the item in the third quick-use slot"),
        new("quick-use-4", "uses the item in the fourth quick-use slot"),
        new("quick-use-5", "uses the item in the fifth quick-use slot"),
        new("save", "opens the save screen (single player)"),
        new("load", "opens the load screen (single player)"),
        new("escape-menu", "opens the escape menu"),
    ];

    /// <summary>Returns the action with that name (as a manifest writes it, case-insensitive), or null when it isn't in the list.</summary>
    public static InterfaceAction? Find(string? name) =>
        name is null ? null : All.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Returns the action with that name among Vitomir's own and those <paramref name="provided"/> by the game's modules' code (the
    /// module SDK, since 1.2.0; a module's <c>provides</c>), or null.
    /// </summary>
    public static InterfaceAction? Find(string? name, IReadOnlyDictionary<string, InterfaceAction>? provided) =>
        Find(name) ?? (name is not null && provided is not null && provided.TryGetValue(name, out var a) ? a : null);

    /// <summary>
    /// Returns what is wrong with the name of an action a module provides, or null when it is valid: 3 to 40 characters of lowercase
    /// letters, digits and <c>-</c>, starting with a letter, and not one of Vitomir's own.
    /// </summary>
    public static string? NameProblem(string name)
    {
        if (name.Length is < 3 or > 40 || !char.IsAsciiLetterLower(name[0]) || name.Any(c => !(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')))
            return "an action's name is 3 to 40 characters: lower-case letters, digits and '-', starting with a letter";
        return Find(name) is not null ? $"'{name}' is one of Vitomir's own actions" : null;
    }

    /// <summary>
    /// The elements of 1.1's own status bars (<c>statusBarSP</c>, <c>statusBarMP</c>, <c>statusBarST</c>, <c>statusBarADV</c>; names
    /// only, in lowercase, as 1.1 reads them). These elements keep 1.1's behavior whatever a module binds them to.
    /// </summary>
    public static readonly IReadOnlySet<string> OneOneBarElements = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "advokbutton", "advresetbutton", "advspdummy", "sbactorpanecheck", "sbadvancementbutton", "sbattackradio", "sbcharacterbutton",
        "sbcharmodebutton", "sbchatbox", "sbchatedit", "sbchatscrollbar", "sbchatscrollslider", "sbcontrolspanecheck", "sbcurrentdiscipline",
        "sbcurrenttarget", "sbdefenseradio", "sbdeleteobjectbutton", "sbdiscipline0", "sbdiscipline1", "sbdiscipline2", "sbdiscipline3",
        "sbdiscipline4", "sbdiscipline5", "sbdisciplinebutton", "sbheadhotspot", "sbinventorybutton", "sblocationpanecheck", "sbmapbutton",
        "sbneutralradio", "sbobjectpanecheck", "sbpausebutton", "sbpossessbutton", "sbquestbutton", "sbquickuse", "sbregroupbutton",
        "sbrevivebutton", "sbscenepanecheck", "sbscrollbar", "sbscrollslider", "sbsetghostbutton", "sbstbutton", "sbstcharacterbutton",
        "sbtextbox", "sbtextscrollbar", "sbtextscrollslider",
        "statusblood0", "statusblood1", "statusblood2", "statusblood3", "statusfaith0", "statusfaith1", "statusfaith2", "statusfaith3",
        "statusfrenzy0", "statusfrenzy1", "statusfrenzy2", "statusfrenzy3", "statushealth0", "statushealth1", "statushealth2", "statushealth3",
        "statushotspot0", "statushotspot1", "statushotspot2", "statushotspot3", "statusindicators0", "statusindicators1", "statusindicators2",
        "statusindicators3", "statusmana0", "statusmana1", "statusmana2", "statusmana3", "statusparty0", "statusparty1", "statusparty2", "statusparty3",
    };

    /// <summary>The status bar layouts that bindings take effect on (1.1 paths).</summary>
    public static readonly string[] BarLayouts = ["ui/statusBarSP.nui", "ui/statusBarMP.nui"];

    /// <summary>
    /// Resolves a module's <c>actions</c> into bindings: each element's action, leaving out elements of 1.1's status bars (they keep
    /// 1.1's behavior) and actions that aren't in the list (the checker refuses the module for those).
    /// </summary>
    public static IReadOnlyDictionary<string, InterfaceAction> Effective(IReadOnlyDictionary<string, string> actions,
                                                                         IReadOnlyDictionary<string, InterfaceAction>? provided = null)
    {
        var bound = new Dictionary<string, InterfaceAction>(StringComparer.OrdinalIgnoreCase);
        foreach (var (element, name) in actions)
            if (!OneOneBarElements.Contains(element) && Find(name, provided) is { } action) bound[element] = action;
        return bound;
    }

    /// <summary>Returns whether bindings open something where 1.1 wouldn't (the advancement screen, the vault), which makes a module a rules module.</summary>
    public static bool ChangeRules(IReadOnlyDictionary<string, string> actions, IReadOnlyDictionary<string, InterfaceAction>? provided = null) =>
        Effective(actions, provided).Values.Any(a => a.Rules);
}
