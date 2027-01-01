// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The saved bindings' page (Vitomir's own; GitHub #21): the key page's sets kept under names and put back, in the menus' own look.
using System.Text;
using Vitomir.Formats;

namespace Vitomir.Engine.Ui;

/// <summary>
/// The saved bindings' page (Vitomir's own), opened from the key page's <b>saved bindings</b>, over it, for the view it was showing:
/// a keyboard's sets or a controller's (<see cref="BindingLayouts"/>). Whacker007 (2026-12-30): the controls pages are to look like the
/// game's menus and say plainly what they are for, in more words when one is not enough. So its title says whose sets they are, a
/// line says what the page does and where the files are, and its words are <i>save as new</i> (the bindings on the key page now,
/// under a name asked for; a name already kept asks before it is replaced), <i>load</i> (the chosen set onto the key page, where OK
/// keeps it and Cancel puts back what was there), <i>delete</i> (asked first) and <i>back</i>.
/// </summary>
public sealed class LayoutsPage(FrontEnd menus)
{
    /// <summary>The page's name as a pane.</summary>
    public const string File = "vitomirLayouts";

    public const string KeyboardTitle = "saved keyboard bindings", ControllerTitle = "saved controller bindings";
    public const string SaveButton = "lysavebutton", LoadButton = "lyloadbutton", DeleteButton = "lydeletebutton", BackButton = "lybackbutton";
    public const string ListName = "lylist", AboutBox = "lyabout", HintBox = "lyhint", TitleBox = "lytitle", SliderName = "lyslider", BarName = "lybar";

    /// <summary>The words under the list, left to right.</summary>
    public static readonly (string Button, string Word)[] Words =
        [(SaveButton, "save as new"), (LoadButton, "load"), (DeleteButton, "delete"), (BackButton, "back")];

    /// <summary>What the line over the list says, for each kind.</summary>
    public const string KeyboardAbout = "Your keyboard and mouse bindings, saved under names you give them. Save the bindings on the key page as a new set, or load one you saved. Each set is a file in the Layouts folder of your Vitomir folder and can be copied to another player.",
                        ControllerAbout = "Your controller bindings and settings, saved under names you give them. Save the bindings on the key page as a new set, or load one you saved. Each set is a file in the Layouts folder of your Vitomir folder and can be copied to another player.";

    /// <summary>Where the sets are kept (<see cref="BindingLayouts.DefaultFolder"/>; a test's own).</summary>
    public string Folder { get; set; } = BindingLayouts.DefaultFolder;

    /// <summary>Whether the page shows a controller's sets (else a keyboard's).</summary>
    public bool Controller { get; private set; }

    /// <summary>The sets listed, in the list's order.</summary>
    public IReadOnlyList<BindingLayout> Listed => listed;
    List<BindingLayout> listed = [];

    /// <summary>The set the key page's bindings make now, under a name (<see cref="SaveButton"/>).</summary>
    public Func<string, bool, BindingLayout>? Current { get; set; }

    /// <summary>A set loaded: the key page puts it in place.</summary>
    public event Action<BindingLayout>? Loaded;

    // The list box: the Fixes page's, with the line about the page at its top and the hint at its foot.
    const int AboutH = 74, HintH = 62, ListX = FixesPage.BoxX, ListW = FixesPage.BoxW - 12;
    const int HintY = FixesPage.BoxY + 4, ListY = HintY + HintH + 6, AboutY = FixesPage.BoxY + FixesPage.BoxH - AboutH - 4,
              ListH = AboutY - 6 - ListY;

    /// <summary>The page's layout, in the `.nui` language: the key page's frame and plate, a line, the list and its bar, a hint, four words.</summary>
    public NuiPane Layout()
    {
        var nui = new StringBuilder();
        nui.AppendLine("name=vitomirlayouts");
        nui.AppendLine("pos=0,0");
        foreach (var (mat, qx, qy, w, h) in FixesPage.FrameTiles) nui.AppendLine($"quad mat={mat} pos={qx},{qy} size={w},{h}");
        nui.AppendLine($"quad mat=consoleline.tga pos={FixesPage.TitleX},{FixesPage.TitleY} size=128,16");
        nui.AppendLine($"quad mat=consoleline2.tga pos={FixesPage.TitleX + 128},{FixesPage.TitleY} size=128,16");
        nui.AppendLine($"element textbox name={TitleBox} pos={FixesPage.TitleX},{FixesPage.TitleY} size=256,16 font=morpheus15 textboxflags=0x03 maxitems=1 tbtextcolor={FixesPage.Gold}");
        nui.AppendLine($"element textbox name={AboutBox} pos={FixesPage.BoxX + 4},{AboutY} size={FixesPage.BoxW - 8},{AboutH} font=defaultfont10 textboxflags=0x04 tbtextcolor={FixesPage.Gold}");
        nui.AppendLine($"element scrollslider name={SliderName} pos={ListX + ListW + 2},{ListY} size=8,8 bitmap=statusbarslider");
        nui.AppendLine($"element scrollbar name={BarName} pos={ListX + ListW + 2},{ListY} size=8,{ListH} flags=0x02 vertical=1 slider={SliderName}");
        nui.AppendLine($"element textlistbox name={ListName} pos={ListX + 4},{ListY} size={ListW - 4},{ListH} flags=0x02 itemspacing=4 textboxflags=0x04 vscrollbar={BarName} font=defaultfont10");
        nui.AppendLine($"element textbox name={HintBox} pos={FixesPage.BoxX + 4},{HintY} size={FixesPage.BoxW - 8},{HintH} font=defaultfont10 textboxflags=0x04");
        int x = 40;
        foreach (var (button, _) in Words) { nui.AppendLine($"element button name={button} pos={x},18 size=110,34 font=morpheus20"); x += 140; }
        return NuiPane.Parse(nui.ToString(), File + ".nui");
    }

    /// <summary>The page's pane, built on first use from <see cref="Layout"/>.</summary>
    public MenuPane Pane => menus.Pane(File, Layout);

    /// <summary>The page's title for its kind.</summary>
    public static string TitleOf(bool controller) => controller ? ControllerTitle : KeyboardTitle;

    /// <summary>Opens the page over the key page for a keyboard's sets or a controller's.</summary>
    public void Open(bool controller)
    {
        Controller = controller;
        var pane = Pane;
        pane.Texts[TitleBox] = pane.Texts[TitleBox + "words"] = TitleOf(controller);
        pane.Texts[AboutBox] = controller ? ControllerAbout : KeyboardAbout;
        Refill();
        pane.Texts[HintBox] = listed.Count == 0 ? "None saved yet. Click 'save as new' to keep the bindings on the key page under a name." : "Select a set, then click 'load' or 'delete'.";
        menus.PushLayer();
        menus.Show(pane);
    }

    /// <summary>The list read again from the folder.</summary>
    void Refill()
    {
        var problems = new List<string>();
        listed = BindingLayouts.List(Folder, Controller, problems);
        foreach (string p in problems) Console.WriteLine($"saved bindings: {p}");
        var list = Pane.Lists[ListName];
        list.Clear();
        for (int i = 0; i < listed.Count; i++) list.Add(listed[i].Line, i);
    }

    /// <summary>The set chosen in the list, or null.</summary>
    public BindingLayout? Chosen => Pane.Lists[ListName].CurrentData is int at && at >= 0 && at < listed.Count ? listed[at] : null;

    /// <summary>One of the page's words clicked.</summary>
    public void Clicked(string button)
    {
        var pane = Pane;
        switch (button)
        {
            case SaveButton:
                menus.Input($"Name these {(Controller ? "controller" : "keyboard")} bindings:", "", 40, (result, name) =>
                {
                    if (result != 1 || name.Trim().Length == 0) return;
                    string path = BindingLayouts.PathOf(Folder, name.Trim(), Controller);
                    if (System.IO.File.Exists(path))
                        menus.Message("Saved bindings", $"A set called \"{name.Trim()}\" already exists. Replace it with the bindings on the key page?",
                                      ok: true, cancel: true, r => { if (r == 1) Save(name.Trim()); });
                    else Save(name.Trim());
                });
                return;
            case LoadButton:
                if (Chosen is not { } load) { pane.Texts[HintBox] = "Select a set in the list first, then click 'load'."; return; }
                Loaded?.Invoke(load);
                Close();
                return;
            case DeleteButton:
                if (Chosen is not { } gone) { pane.Texts[HintBox] = "Select a set in the list first, then click 'delete'."; return; }
                menus.Message("Saved bindings", $"Delete the set \"{gone.Name}\"? Its file will be deleted permanently.", ok: true, cancel: true, r =>
                {
                    if (r != 1) return;
                    try { System.IO.File.Delete(gone.Path); pane.Texts[HintBox] = $"\"{gone.Name}\" deleted."; }
                    catch (IOException e) { pane.Texts[HintBox] = $"\"{gone.Name}\" could not be deleted: {e.Message}"; }
                    catch (UnauthorizedAccessException e) { pane.Texts[HintBox] = $"\"{gone.Name}\" could not be deleted: {e.Message}"; }
                    Refill();
                });
                return;
            case BackButton:
                Close();
                return;
        }
    }

    void Save(string name)
    {
        if (Current is null) return;
        try
        {
            var path = BindingLayouts.Write(Folder, Current(name, Controller));
            Pane.Texts[HintBox] = $"Saved as \"{name}\" ({Path.GetFileName(path)}).";
            Console.WriteLine($"saved bindings: {path}");
        }
        catch (IOException e) { Pane.Texts[HintBox] = $"Could not be saved: {e.Message}"; }
        catch (UnauthorizedAccessException e) { Pane.Texts[HintBox] = $"Could not be saved: {e.Message}"; }
        Refill();
    }

    /// <summary>What the word under the pointer does, for the hint box (each frame).</summary>
    public void Hover(string? control)
    {
        string? hint = control switch
        {
            SaveButton => $"Saves the {(Controller ? "controller" : "keyboard")} bindings on the key page as a new set, under a name you type.",
            LoadButton => "Loads the selected set onto the key page. There, OK to keep the changes, Cancel to revert.",
            DeleteButton => "Deletes the selected set's file, after you confirm.",
            BackButton => "Back to the key page.",
            _ => null,
        };
        if (hint is not null) Pane.Texts[HintBox] = hint;
    }

    /// <summary>Escape: back to the key page.</summary>
    public void Cancel() => Close();

    void Close()
    {
        if (menus.IsUp(Pane)) menus.PopLayer();
    }
}
