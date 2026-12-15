// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// What a render model carries on top of its geometry and animation: its alpha, its scale, a shell,
// and whether its animation is frozen — each with the ramp the engine runs once a frame
// (the render model's update). Disciplines are made of these: Cloak of Shadows fades a character out,
// Fortitude wraps it in a glowing shell, Shape of the Beast freezes nothing but Earth Meld does.
using System.Numerics;
using Vitomir.Platform.Core;

namespace Vitomir.Engine.World;

/// <summary>
/// A model's alpha, scale, shell and freeze (fields of the render model, and its flag bits
/// 0x100, 0x200, 0x400, 0x800, 0x20000), with the engine's own setters and its
/// per-frame update. Times are what the setters take: the alpha ramp in milliseconds, the scale
/// and shell ramps in seconds — the engine is not consistent about it, and the scripts pass what
/// each one wants.
/// <para>While its thing has an entity in the game's platform world its numbers are that entity's <see cref="ThingFx"/> (Vitomir's own):
/// the object is a view on the component, and keeps them itself again when the entity goes or a shape change shelves it.</para>
/// </summary>
public sealed class ModelFx
{
    // ---- where its numbers are (Vitomir's own) ----------------------------------------------------------

    ThingFx own = ThingFx.Fresh;
    string? ownShell;
    ThingStores? stores;
    EntityId entity = EntityId.None;

    /// <summary>Its numbers: its entity's component while it has one, else its own.</summary>
    ref ThingFx D => ref stores is null ? ref own : ref stores.Fx.Get(entity);

    /// <summary>Its numbers become <paramref name="e"/>'s component in <paramref name="s"/> (the thing's entity just given, or a shelved model put back).</summary>
    internal void Bind(ThingStores s, EntityId e)
    {
        Unbind();
        var d = own;
        d.HasShell = ownShell is not null;
        d.Shell = s.Names.Of(ownShell ?? "");
        s.Fx.Set(e, d);
        (stores, entity) = (s, e);
    }

    /// <summary>Its numbers come back from its entity's component, which is taken out (the entity about to go, or the model shelved).</summary>
    internal void Unbind()
    {
        if (stores is not { } s) return;
        own = s.Fx.Get(entity);
        ownShell = own.HasShell ? s.Names.Text(own.Shell) : null;
        s.Fx.Remove(entity);
        (stores, entity) = (null, EntityId.None);
    }

    /// <summary>Returns whether its numbers are <paramref name="e"/>'s component in <paramref name="s"/> (the world's check).</summary>
    internal bool IsBoundTo(ThingStores s, EntityId e) => ReferenceEquals(stores, s) && entity == e;

    // ---- alpha (and the update's 0x200 case) -------------------------------------------

    /// <summary>The model's alpha, 1 opaque.</summary>
    public float Alpha => D.Alpha;

    /// <summary>Whether an alpha ramp is running (bit 0x200).</summary>
    public bool AlphaRamping => D.AlphaRamping;

    /// <summary>Where the alpha is going: its ramp's target while one runs, else the alpha itself (a save's question).</summary>
    public float AlphaHeading { get { ref var d = ref D; return d.AlphaRamping ? d.AlphaTarget : d.Alpha; } }

    /// <summary>
    /// The alpha set. The alpha it already has stops any ramp and does nothing else. A ramp of 0 sets it
    /// at once. Otherwise it ramps there at a constant rate over <paramref name="rampMs"/>
    /// <b>milliseconds</b> (`× 0.001`) — a negative ramp is taken as it comes and runs the
    /// wrong way, never arriving.
    /// </summary>
    public void SetAlpha(float alpha, float rampMs)
    {
        ref var d = ref D;
        if (alpha == d.Alpha) { d.AlphaRamping = false; return; }
        if (rampMs == 0f) { d.Alpha = alpha; d.AlphaRamping = false; return; }
        d.AlphaTarget = alpha;
        d.AlphaRate = (alpha - d.Alpha) / (rampMs * 0.001f);
        d.AlphaRamping = true;
    }

    // ---- scale (and the 0x100 arm) ---------------------------------------

    /// <summary>The model's scale on each axis.</summary>
    public Vector3 Scale => D.Scale;

    /// <summary>Whether a scale ramp is running (bit 0x100).</summary>
    public bool ScaleRamping => D.ScaleRamping;

    /// <summary>Where the scale is going on its first axis: its ramp's end while one runs, else the scale (a save's question).</summary>
    public float ScaleHeading { get { ref var d = ref D; return d.ScaleRamping ? d.ScaleTo.X : d.Scale.X; } }

    /// <summary>Whether the model is drawn at anything but its own size (bit 0x800).</summary>
    public bool Scaled => D.Scaled;

    /// <summary>The engine's hold on a scale.</summary>
    public const float MinScale = 0.01f, MaxScale = 50f;

    /// <summary>
    /// The scale set, uniform: held to 0.01–50; a negative ramp sets it at once; otherwise it ramps from
    /// where it is over <paramref name="rampSeconds"/> <b>seconds</b> — and a ramp of 0 is an infinite
    /// rate, done at the next update, which is how the MODELSCALE effect sets it.
    /// </summary>
    public void SetScale(float scale, float rampSeconds)
    {
        float s = scale < MinScale ? MinScale : scale > MaxScale ? MaxScale : scale;
        if (rampSeconds < 0f)
        {
            ref var d = ref D;
            d.Scale = new Vector3(s);
            d.ScaleRamping = false;
            d.Scaled = s != 1f;
            return;
        }
        StartScale(new Vector3(s), rampSeconds);
    }

    /// <summary>
    /// The scale set, per axis: each held to 0.01–50; negative ramp sets it at once — and unlike the
    /// uniform form <b>does not update <see cref="Scaled"/></b>; otherwise the same ramp.
    /// </summary>
    public void SetScale(Vector3 scale, float rampSeconds)
    {
        var s = Vector3.Clamp(scale, new Vector3(MinScale), new Vector3(MaxScale));
        if (rampSeconds < 0f) { ref var d = ref D; d.Scale = s; d.ScaleRamping = false; return; }
        StartScale(s, rampSeconds);
    }

    void StartScale(Vector3 to, float rampSeconds)
    {
        ref var d = ref D;
        d.ScaleProgress = 0f;
        d.ScaleFrom = d.Scale;
        d.ScaleTo = to;
        d.ScaleRate = 1f / rampSeconds;
        d.ScaleRamping = true;
    }

    // ---- shell -------------------------------------------------

    /// <summary>The shell's material, or null when there is none (bit 0x40).</summary>
    public string? Shell
    {
        get
        {
            if (stores is not { } s) return ownShell;
            ref var d = ref D;
            return d.HasShell ? s.Names.Text(d.Shell) : null;
        }
        private set
        {
            if (stores is not { } s) { ownShell = value; return; }
            ref var d = ref D;
            d.HasShell = value is not null;
            d.Shell = value is null ? NameId.Empty : s.Names.Of(value);
        }
    }

    /// <summary>The shell's alpha now.</summary>
    public float ShellAlpha => D.ShellAlpha;
    /// <summary>The shell's flag bits as the model keeps them: 0x80, 0x4000 (fade in then out), 0x8000 (pulse).</summary>
    public uint ShellFlags => D.ShellFlags;
    /// <summary>Whether the shell's alpha is ramping (bit 0x400).</summary>
    public bool ShellRamping => D.ShellRamping;

    /// <summary>`SetShell`'s flag that fades the shell in and back out once (bit 0x4000).</summary>
    public const uint ShellInOut = 0x4000;
    /// <summary>`SetShell`'s flag that pulses the shell for ever (bit 0x8000).</summary>
    public const uint ShellPulse = 0x8000;
    /// <summary>`SetShell`'s flag the renderer reads and nothing else does (bit 0x80).</summary>
    public const uint ShellBit80 = 0x80;
    /// <summary>`SetShell`'s priority bits (0x3000): a shell whose bits are lower than the model's is refused — but the model never keeps any (<see cref="SetShell"/>).</summary>
    public const uint ShellPriority = 0x3000;

    /// <summary>
    /// The shell set. No ramp (0 or less) puts the shell straight at <paramref name="end"/>, <b>unclamped</b>,
    /// and stops a ramp; a ramp runs from <paramref name="start"/> to <paramref name="end"/>, each held
    /// to 0–1, over <paramref name="rampSeconds"/> seconds. The material is kept when it is the same
    /// name, else replaced — a <paramref name="exists"/> that says no turns the shell off instead.
    /// Then the shell is on and takes the three flag bits from <paramref name="flags"/>. The
    /// engine's `scale` argument is not here because it is never used.
    /// <para>The priority: first of all the shell set returns, changing nothing, when
    /// the new flags' <see cref="ShellPriority"/> bits are lower than the model's own (`flags & 0x3000`,
    /// unsigned). <b>The model never keeps them</b>: its flags start at 0 and neither this nor
    /// anything else in the model's code writes 0x1000 or 0x2000 into them — the shell set keeps 0x40, 0x80, 0x400,
    /// 0x4000 and 0x8000 only, and its children are called with the parent's word, priority bits and
    /// all, against their own empty ones. So the test is made and never refuses: a steered character's 0x5000
    /// (priority 1) is replaced by a script's shell of priority 0 as by any other. Faithful, and pinned
    /// (`StoryLeftoverTests`).</para>
    /// </summary>
    public void SetShell(string material, uint flags, float start, float end, float rampSeconds,
                         Func<string, bool>? exists = null)
    {
        if ((flags & ShellPriority) < (D.ShellFlags & ShellPriority)) return;
        bool missing = !string.Equals(Shell, material, StringComparison.OrdinalIgnoreCase)
                       && exists is not null && !exists(material);
        ref var d = ref D;
        d.ShellEffect = 0;                                                        // a new shell is whoever now says it is theirs (ours)
        if (rampSeconds <= 0f)
        {
            d.ShellAlpha = end;
            d.ShellRamping = false;
            d.ShellFlags &= ~(ShellInOut | ShellPulse);
        }
        else
        {
            d.ShellFrom = Math.Clamp(start, 0f, 1f);
            d.ShellTo = Math.Clamp(end, 0f, 1f);
            d.ShellRate = 1f / rampSeconds;
            d.ShellProgress = 0f;
            d.ShellRamping = true;
        }
        if (missing)
        {
            EndShell();
            return;
        }
        Shell = material;
        D.ShellFlags = flags & (ShellBit80 | ShellInOut | ShellPulse);
    }

    /// <summary>The shell off — material let go, alpha 0, the ramp stopped.</summary>
    public void EndShell()
    {
        Shell = null;
        ref var d = ref D;
        d.ShellEffect = 0;
        d.ShellAlpha = 0f;
        d.ShellRamping = false;
        d.ShellFlags &= ~ShellBit80;
    }

    // ---- whose shell it is, and the shell as it stands (Vitomir's own) ---------------------------------

    /// <summary>
    /// Vitomir's own: the GUID of the effect whose script set the shell now on the model (<see cref="EffectMade"/>),
    /// or 0 — a shell set by anything else (the steered character's flash, a line's, the console's), or none.
    /// 1.1 keeps no such record, and no save of its keeps a shell at all (the model's writer writes
    /// none; its reader clears the flag word). A save writes the shell with the effect
    /// (<c>Save.LoadedEffects</c>) for a load to put back (the repair <c>loadedeffects</c>).
    /// </summary>
    public int ShellEffect => D.ShellEffect;

    /// <summary>Says the shell now on the model is an effect's script's (<paramref name="effect"/>, its GUID); nothing with no shell on.</summary>
    public void ShellBy(int effect)
    {
        if (Shell is not null) D.ShellEffect = effect;
    }

    /// <summary>
    /// A shell as it stands, ramp and all: the material, the three flag bits the model keeps, the
    /// alpha now, and where its ramp is — from, to, the rate and how far along (the shell's tick's words).
    /// </summary>
    public readonly record struct ShellState(string Material, uint Flags, float Alpha, bool Ramping,
                                             float From, float To, float Rate, float Progress);

    /// <summary>
    /// Whether the shell on the model is on its way out with nobody's help: a ramp that ends at nothing
    /// (the shell's tick takes the shell off as it gets there) — a fade out, or a flash (<see cref="ShellInOut"/>) that
    /// started from nothing — and no pulse. A shell held at a level stays until something ends it.
    /// </summary>
    public bool ShellEndsByItself
    {
        get
        {
            if (Shell is null) return false;
            ref var d = ref D;
            return d.ShellRamping && (d.ShellFlags & ShellPulse) == 0
                   && ((d.ShellFlags & ShellInOut) != 0 ? d.ShellFrom == 0f : d.ShellTo == 0f);
        }
    }

    /// <summary>The shell on the model as it stands, or null with none.</summary>
    public ShellState? ShellNow
    {
        get
        {
            if (Shell is not { } material) return null;
            ref var d = ref D;
            return new ShellState(material, d.ShellFlags, d.ShellAlpha, d.ShellRamping, d.ShellFrom, d.ShellTo, d.ShellRate, d.ShellProgress);
        }
    }

    /// <summary>
    /// Vitomir's own: a shell put back exactly as <see cref="ShellNow"/> gave it — the same material and flags, the
    /// same alpha, its ramp where it was, so a flash half over ends when it would have and a pulse goes on —
    /// and marked the effect's again. Not the shell set: nothing is started, and the priority test is not made.
    /// </summary>
    public void PutShell(in ShellState shell, int effect)
    {
        Shell = shell.Material;
        ref var d = ref D;
        d.ShellFlags = shell.Flags & (ShellBit80 | ShellInOut | ShellPulse);
        d.ShellAlpha = shell.Alpha;
        d.ShellRamping = shell.Ramping;
        (d.ShellFrom, d.ShellTo, d.ShellRate, d.ShellProgress) = (shell.From, shell.To, shell.Rate, shell.Progress);
        d.ShellEffect = effect;
    }

    // ---- freeze ------------------------------------------------------------------------------

    /// <summary>Bit 0x20000: the keyframe mixer is not advanced; alpha, scale and shell still are.</summary>
    public bool Frozen
    {
        get => D.Frozen;
        set { ref var d = ref D; d.Frozen = value; d.FrozenEffect = 0; }       // whoever sets it now says whose it is (ours)
    }

    /// <summary>
    /// Vitomir's own: the GUID of the effect whose script froze the model (<c>FreezeAnimations</c> called inside an
    /// effect's stretch, <see cref="EffectMade.Current"/>), or 0 — frozen by nothing, or by something that is no
    /// effect (the console's <c>freeze</c>). 1.1 keeps no such record. Read by a save
    /// (<c>Save.LoadedEffects</c>) and by nothing else; unfreezing, or freezing again, clears it.
    /// </summary>
    public int FrozenEffect => D.FrozenEffect;

    /// <summary>Marks the freeze now on as <paramref name="effect"/>'s (Vitomir's own): nothing when the model is not frozen.</summary>
    public void FrozenBy(int effect)
    {
        ref var d = ref D;
        if (d.Frozen) d.FrozenEffect = effect;
    }

    // ---- the update --------------------------------------------------------------------------

    /// <summary>
    /// The per-frame half of the model's update, <paramref name="seconds"/> of it: the alpha ramp stops on its
    /// target from whichever side it approaches (and a zero rate simply stops); the scale ramp's
    /// progress climbs to 1, the scale following as a straight blend; the shell ramps as the shell's tick
    /// has it.
    /// </summary>
    public void Tick(float seconds)
    {
        ref var d = ref D;
        if (d.AlphaRamping)
        {
            if (d.AlphaRate == 0f) d.AlphaRamping = false;
            float a = seconds * d.AlphaRate + d.Alpha;
            d.Alpha = a;
            if ((d.AlphaRate > 0f && a >= d.AlphaTarget) || (d.AlphaRate < 0f && a <= d.AlphaTarget))
            {
                d.Alpha = d.AlphaTarget;
                d.AlphaRamping = false;
            }
        }
        if (d.ScaleRamping && !(seconds == 0f && float.IsInfinity(d.ScaleRate)))
        {
            float p = seconds * d.ScaleRate + d.ScaleProgress;
            if (p > 1f) p = 1f;
            d.ScaleProgress = p;
            d.Scale = p * (d.ScaleTo - d.ScaleFrom) + d.ScaleFrom;
            if (p >= 1f) d.ScaleRamping = false;
            d.Scaled = d.Scale != Vector3.One;
        }
        if (d.ShellRamping) TickShell(seconds);
    }

    /// <summary>The shell's tick.</summary>
    void TickShell(float seconds)
    {
        ref var d = ref D;
        if (d.ShellRate == 0f) { d.ShellRamping = false; return; }
        float p = seconds * d.ShellRate + d.ShellProgress;
        d.ShellProgress = p;
        if (p >= 1f)
        {
            d.ShellProgress = 1f;
            if ((d.ShellFlags & (ShellInOut | ShellPulse)) == 0)
            {
                d.ShellAlpha = d.ShellTo;
                d.ShellRamping = false;
                // Faded to nothing: the shell goes.
                if (d.ShellTo == 0f) EndShell();
                return;
            }
            (d.ShellFrom, d.ShellTo) = (d.ShellTo, d.ShellFrom);
            d.ShellFlags &= ~ShellInOut;
            d.ShellProgress = 0f;
        }
        d.ShellAlpha = (d.ShellTo - d.ShellFrom) * d.ShellProgress + d.ShellFrom;
    }

    /// <summary>Whether there is anything left for <see cref="Tick"/> to do.</summary>
    public bool Busy { get { ref var d = ref D; return d.AlphaRamping || d.ScaleRamping || d.ShellRamping; } }
}
