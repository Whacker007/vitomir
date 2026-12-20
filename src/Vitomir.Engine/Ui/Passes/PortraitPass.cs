// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The character screens' portrait window: the character being made or
// chosen, whole, standing in a little 3D window of its own on `mpPlayerCreate` and `mpPlayerSelect`,
// playing its mode 0x31 and turned round by two held keys. Read from the window's setup,
// the draw hook, the model's reset and the create screen's choice. A model insert
// in the draw list for the reason the party heads are one (`HeadsPass`): the
// engine breaks the 2D stream for it.
using System.Numerics;
using Vitomir.Engine.Anim;
using Vitomir.Engine.Scene;
using Vitomir.Engine.Vfs;
using Vitomir.Engine.World;
using Vitomir.Formats;
using Vitomir.Platform.Interface;

namespace Vitomir.Engine.Ui;

/// <summary>
/// One character's model in the character screens' portrait window: the window's own model, built, animated, posed and lit
/// here, taken into its snapshot scene and emitted as a <b>model insert</b>, which the old renderer's model inserts draw.
/// </summary>
public sealed class PortraitPass : IUiPass, IPortraitView
{
    readonly UiCanvas ui;
    readonly GameFiles files;
    readonly SceneMesh mesh = new();
    // Made on first need, so a front end nobody opens the character screens in pays nothing.
    MaterialCache? materials;
    MotionSets? motions;
    TemplateSet? templates;
    /// <summary>The window's scene (the Classic snapshot's): filled here, the interface's pass; the insert's drawer reads only it.</summary>
    ScenePoses? poses;
    SceneSnapshot? snapshot;
    readonly ClassicScene scene = new();
    readonly Dictionary<string, WorldThing> built = new(StringComparer.OrdinalIgnoreCase);
    readonly List<WorldThing> drawn = [];
    WorldThing? showing;
    ulong lastTicks;

    /// <summary>The canvas it emits into.</summary>
    public UiCanvas Ui => ui;

    /// <summary>The window's clock, in milliseconds (the program's: SDL's ticks); the model's animation runs on it.</summary>
    public Func<ulong> Ticks { get; set; } = () => 0;

    /// <summary>The two held keys that turn the model (the program's keyboard: left, right).</summary>
    public Func<(bool Left, bool Right)> Keys { get; set; } = () => (false, false);

    /// <summary>
    /// The window (the portrait's canvas): left 46, top 43, right 302, bottom 281 of the
    /// 640 × 480 interface space — `mpPlayerCreate.nui`'s own
    /// "character portrait/model window" comment, 256 × 238.
    /// </summary>
    public const int ViewX = 46, ViewY = 43, ViewW = 256, ViewH = 238;
    /// <summary>The camera: a 30° horizontal field of view, near 5, far 1,000 — the heads' own.</summary>
    public const float Fov = 30f;
    /// <summary>Where the camera stands and what it looks at: 280 in front, 100 up, at the chest.</summary>
    public static readonly Vector3 Eye = new(0f, 280f, 100f), LookAt = new(0f, 0f, 64f);
    /// <summary>How fast the held keys turn the model: 90° a second (times the frame's seconds).</summary>
    public const float TurnDegreesPerSecond = 90f;
    /// <summary>The mode the chosen model plays, at thirty frames a second.</summary>
    public const int Mode = 0x31;

    /// <summary>
    /// The window's two lights (two 0x48-byte records): a warm key
    /// up and to the left and a cool fill low to the right. The falloff is the heads' (Vitomir's own, `HeadsPass`).
    /// </summary>
    public static readonly (Vector3 At, uint Colour, float Range)[] Lights =
    [
        (new(-50f, 50f, 100f), 0xFFFFE2AD, 500f),   // 255, 226, 173
        (new(50f, 50f, 0f), 0xFFBFE2FF, 300f),      // 191, 226, 255
    ];

    /// <summary>
    /// The light styles its renderer is made with, on first need: the spare the old renderer drew from the launch's lights
    /// stream as it was built (<see cref="LightStyles.DrawTheRenderersSpare"/>), which the pass no longer draws itself.
    /// Whoever draws the screen hands it over when <see cref="WantsSpare"/> asks, in the frame the renderer is made.
    /// </summary>
    public LightStyles? Styles { get; set; }

    /// <summary>Whether this frame's draw will make the renderer, and so wants <see cref="Styles"/> (the model's first showing).</summary>
    public bool WantsSpare => snapshot is null && Styles is null && Showing() is { Length: > 0 };

    /// <summary>Which template to show, or null for none — the character screens say (`MpMenus.PortraitTemplate`).</summary>
    public Func<string?> Showing { get; set; } = () => null;

    /// <summary>The model's turn about its own up axis, degrees; back to 0 whenever another model is chosen.</summary>
    public float Turn { get; set; }

    /// <summary>
    /// The camera's zoom (Vitomir's own, the mouse's wheel: <see cref="PortraitMouse"/>): 0 frames the whole character, 1 the face
    /// close up (<see cref="CloseUp"/> of 1.1's distance, looking at the head), −1 the camera <see cref="FarOut"/> times as far
    /// back as 0 (for a character the fit leaves too large for the window); back to 0 whenever another model is chosen.
    /// </summary>
    public float Zoom { get; set; }

    /// <summary>How far back the camera stands along 1.1's own line, as a share of 1.1's distance, so the shown character is whole
    /// in the window as drawn (Vitomir's own): 1 where it is whole at 1.1's distance, as in 1.1's own window at 640 × 480; more
    /// where the window is wider for its height (the interface's 16:9 stretch) and 1.1 cuts its feet and head off. It only grows
    /// while one model is shown, so the model does not pulse; back to 1 whenever another is chosen.</summary>
    public float Back { get; private set; } = 1f;

    /// <summary>The farthest the camera stands back, as a share of 1.1's distance (inside the far plane).</summary>
    public const float MaxBack = 3f;
    /// <summary>The face's close-up, as a share of 1.1's distance.</summary>
    public const float CloseUp = 0.3f;
    /// <summary>How many times farther back than the whole character the camera stands zoomed all the way out.</summary>
    public const float FarOut = 2f;
    /// <summary>The far plane: 1.1's 1,000; zoomed out, at least half that past the point the camera looks at.</summary>
    public const float Far = 1000f;
    /// <summary>How far below the top of the character's head the close-up looks: about its eyes.</summary>
    public const float HeadDrop = 12f;

    float tallest;

    /// <summary>
    /// How much smaller than its own size the shown model is drawn so that it fits the window whole (Vitomir's own, GitHub #12:
    /// a module's character, a model made for another game, stood out past the window): 1 for one that fits, as 1.1 draws it;
    /// less for one whose posed body reaches past the window's edge, shrunk about its feet until its top or side is just inside.
    /// It only ever shrinks while one model is shown (its animation's tallest moment kept), so the model does not pulse; back to 1
    /// whenever another is chosen. The base game's Erik and Pink, whose heads 1.1 cuts off at the window's top, are fitted too.
    /// The fit is the model's, measured in 1.1's own window at 640 × 480 (<see cref="Fitted"/>), whatever the screen's shape.
    /// </summary>
    public float Fit { get; private set; } = 1f;

    /// <summary>
    /// The window the fit is measured in: 1.1's own, <see cref="ViewW"/> × <see cref="ViewH"/> (GitHub #17). Under a stretch
    /// the window is wider for its height than that, the 30° lens shows less of the height, and every character's feet fall
    /// below the window's bottom edge, as in 1.1. No shrink about the feet brings them in there, so measured in the stretched
    /// window every model went to the smallest scale and the window looked empty.
    /// </summary>
    public static readonly Matrix4x4 Fitted = ViewProjection(ViewW, ViewH);

    /// <summary>The share of the window's half-height (and half-width) a fitted model reaches to: a little room at the edge.</summary>
    public const float FitReach = 0.98f;

    /// <summary>
    /// Returns the scale (at most 1) that brings a body box, scaled about its feet, inside the window's picture under
    /// <paramref name="viewProjection"/>: 1 when it is inside already (its top, its feet and its widest reach either side, turned any
    /// way, within the edges), else the largest scale that keeps them within <see cref="FitReach"/> of the edges. 1 too when no
    /// scale brings it inside (its feet are out of the picture whatever its size): shrinking it would only draw it smaller, less of
    /// it seen.
    /// </summary>
    public static float FitScale((Vector3 Min, Vector3 Max) body, Matrix4x4 viewProjection)
    {
        float Out(float scale) => Reach(body, scale, viewProjection);
        if (Out(1f) <= 1f) return 1f;
        float lo = 0.05f, hi = 1f;
        if (Out(lo) > FitReach) return 1f;
        for (int i = 0; i < 20; i++) { float mid = (lo + hi) / 2f; if (Out(mid) <= FitReach) lo = mid; else hi = mid; }
        return lo;
    }

    /// <summary>
    /// Returns how far back (a share of 1.1's distance, 1 to <see cref="MaxBack"/>) the camera must stand along 1.1's own line for
    /// the body box, as drawn, to be inside a window <paramref name="width"/> × <paramref name="height"/>: 1 when it is whole at
    /// 1.1's distance, else the nearest that keeps it within <see cref="FitReach"/> of the edges.
    /// </summary>
    public static float PullBack((Vector3 Min, Vector3 Max) body, float width, float height)
    {
        float Out(float back) => Reach(body, 1f, ViewProjection(width, height, back, 0f, 0f));
        if (Out(1f) <= 1f) return 1f;
        float lo = 1f, hi = MaxBack;
        if (Out(hi) > FitReach) return hi;
        for (int i = 0; i < 20; i++) { float mid = (lo + hi) / 2f; if (Out(mid) <= FitReach) hi = mid; else lo = mid; }
        return hi;
    }

    /// <summary>
    /// How far out a body box scaled about its feet reaches in the picture (1 at an edge): its top, its feet and its widest reach
    /// either side at its middle height, turned any way and seen square on; past the camera, as far as can be.
    /// </summary>
    static float Reach((Vector3 Min, Vector3 Max) body, float scale, Matrix4x4 viewProjection)
    {
        float reach = MathF.Max(MathF.Max(MathF.Abs(body.Min.X), MathF.Abs(body.Max.X)), MathF.Max(MathF.Abs(body.Min.Y), MathF.Abs(body.Max.Y)));
        float most = 0f;
        float middle = (body.Min.Z + body.Max.Z) / 2f;
        foreach (var (x, z) in new[] { (0f, body.Max.Z), (0f, body.Min.Z), (reach, middle), (-reach, middle) })
        {
            var p = Vector4.Transform(new Vector4(x * scale, 0f, z * scale, 1f), viewProjection);
            if (p.W <= 0f) return float.MaxValue;
            most = MathF.Max(most, MathF.Max(MathF.Abs(p.X / p.W), MathF.Abs(p.Y / p.W)));
        }
        return most;
    }

    public PortraitPass(UiCanvas ui, GameFiles files)
    {
        this.ui = ui;
        this.files = files;
        var lights = Lights.Select(l => HeadsPass.Light(l.At, l.Colour, l.Range)).ToArray();
        // No level and no lightmaps: the window is lit by its own two lights and nothing else.
        mesh.LightSource = _ => (lights, Vector3.Zero);
    }

    /// <summary>
    /// The projection and view: the heads' formula (`PartyHeads.Camera`) for the window's
    /// extents at 30°, looking from <see cref="Eye"/> at <see cref="LookAt"/> with +Z up.
    /// </summary>
    public static Matrix4x4 ViewProjection(float width, float height) => ViewProjection(width, height, 1f, 0f, 0f);

    /// <summary>
    /// The projection and view with the camera <paramref name="back"/> times 1.1's distance back along 1.1's own line, zoomed by
    /// <paramref name="zoom"/> (−1 to 1): above 0 toward a close-up of the point <paramref name="headZ"/> up from the feet, the
    /// camera coming in to <see cref="CloseUp"/> of 1.1's distance and its aim rising from <see cref="LookAt"/> to the head; below
    /// 0 straight back along the same line, to <see cref="FarOut"/> times as far at −1, the far plane moved back with it.
    /// </summary>
    public static Matrix4x4 ViewProjection(float width, float height, float back, float zoom, float headZ)
    {
        float z = Math.Clamp(zoom, -1f, 1f), closer = MathF.Max(z, 0f), farther = MathF.Max(-z, 0f);
        var target = Vector3.Lerp(LookAt, new Vector3(LookAt.X, LookAt.Y, headZ), closer);
        float distance = (back + (CloseUp - back) * closer) * (1f + (FarOut - 1f) * farther);
        var eye = target + (Eye - LookAt) * distance;
        var view = Matrix4x4.CreateLookAt(eye, target, Vector3.UnitZ);
        var (fovY, aspect) = PartyHeads.Camera(width, height, Fov);
        float far = farther > 0f ? MathF.Max(Far, (Eye - LookAt).Length() * distance + Far / 2f) : Far;
        return view * Matrix4x4.CreatePerspectiveFieldOfView(fovY, aspect, 5f, far);
    }

    /// <summary>The model for a template, built once, on its mode 0x31.</summary>
    WorldThing? Model(string template)
    {
        if (built.TryGetValue(template, out var had)) return had;
        var took = System.Diagnostics.Stopwatch.StartNew();
        try { return Build(template); }
        finally { Log?.Invoke($"portrait: {template} made in {took.ElapsedMilliseconds} ms{(snapshotMade ? "" : ", the first (the window's renderer made with it)")}"); snapshotMade = true; }
    }

    /// <summary>Where a model's making is said, with how long it took (Vitomir's own: a stall in the character screens is then named).</summary>
    public Action<string>? Log { get; set; }
    bool snapshotMade;

    WorldThing? Build(string template)
    {
        templates ??= new TemplateSet(files);
        motions ??= new MotionSets(files);
        materials ??= new MaterialCache(files);
        poses ??= new ScenePoses(mesh);
        snapshot ??= new SceneSnapshot(mesh, materials, poses, Styles
                                       ?? throw new InvalidOperationException("the portrait's renderer needs its light styles (PortraitPass.WantsSpare)"))
                     { Identities = true };
        if (!templates.Has(template)) return null;
        var thing = Location.Build(NsdThing.Placed(template, Vector3.Zero, Vector3.Zero, 0), templates, drawn.Count, drawn.Count + 1);
        built[template] = thing;
        if (!mesh.AddThing(thing, drawn.Count, files, materials, motions)) return thing;
        drawn.Add(thing);
        poses.Things = drawn;
        // The old pass filled and synced its scene here too; this frame's draw fills it next, before anything is drawn, so
        // the one fill carries what this one did (the list's model insert takes one fill a frame).
        thing.Animation?.Play(Mode, motions, onMotion: true);
        return thing;
    }

    public void Emit(int width, int height, FreeCamera camera, Simulation sim)
    {
        ulong now = Ticks();
        float seconds = lastTicks == 0 ? 0f : Math.Min((now - lastTicks) / 1000f, 0.1f);
        lastTicks = now;
        if (Showing() is not { Length: > 0 } template || Model(template) is not { } thing || snapshot is null) { showing = null; return; }
        if (!ReferenceEquals(thing, showing)) { showing = thing; Turn = 0f; Fit = 1f; Zoom = 0f; Back = 1f; tallest = 0f; thing.Animation?.Play(Mode, motions!, onMotion: true); }

        // Two held keys turn it. **In Vitomir**: the arrow keys — the engine's key words
        // are the ones its free camera turns by, not read as keys.
        var (left, right) = Keys();
        if (left) Turn += TurnDegreesPerSecond * seconds;
        if (right) Turn -= TurnDegreesPerSecond * seconds;
        // The window's own model, not the game's (the interface's): animated, posed and lit here.
        thing.Animation?.Advance(seconds);
        poses!.Pose();
        snapshot.Fill(scene, 0f);

        // Stretched as 1.1's, fitted (Vitomir's own) or the 16:9 stretch (Vitomir's own): the map is the sheet's, whichever.
        // The character sheet's own window, so through the map of the panes above the bar (UiLayout.Panes).
        var sheet = UiLayout.Panes(width, height);
        float sx = sheet.ScaleX, sy = sheet.ScaleY;
        int vx = (int)(sheet.X + ViewX * sx), vy = (int)(sheet.Y + ViewY * sy);
        int vw = Math.Max(1, (int)(ViewW * sx)), vh = Math.Max(1, (int)(ViewH * sy));
        ui.BeginPanes(width, height);
        if (poses.BodyOf(thing) is { } body)
        {
            Fit = MathF.Min(Fit, FitScale(body, Fitted));
            // Framed whole in the window as drawn (its tallest moment kept, as the fit's), then zoomed toward the face.
            Back = MathF.Max(Back, PullBack((body.Min * Fit, body.Max * Fit), vw, vh));
            tallest = MathF.Max(tallest, body.Max.Z);
        }
        var viewProjection = ViewProjection(vw, vh, Back, Zoom, MathF.Max(0f, tallest - HeadDrop) * Fit);
        ReadOnlySpan<ModelDraw> draw = [new(snapshot.IdentityOf(thing), Matrix4x4.CreateScale(Fit) * Matrix4x4.CreateRotationZ(Turn * MathF.PI / 180f) * viewProjection)];
        ui.Model(scene, new PixelRect(vx, vy, vw, vh), draw);
    }
}
