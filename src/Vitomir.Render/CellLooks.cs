// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Diagnostics;
using EngineCamera = Vitomir.Engine.World.FreeCamera;
using LookCamera = Vitomir.Platform.Render.Modern.FreeCamera;

namespace Vitomir.Render;

/// <summary>
/// Vitomir's own. What the tools see a cooked level or a glTF scene by, beyond its manifest's sun: a look or a time of day
/// (<c>--look morning|chronicle|golden|dusk|level</c>, <c>--time-of-day h</c>, <c>--day n</c>), the graphics quality
/// (<c>--quality</c>, kept in <c>vitomir.ini</c>'s <c>[modern] quality</c>) and the clouds' options; <c>--view-gltf</c> and
/// <c>--probes-at</c> read it. With no look asked for, <see cref="DefaultLook"/>, the default light for new levels; <c>--look
/// level</c> keeps the level's own sun and the renderer's defaults instead.
/// </summary>
internal static class CellLooks
{
    /// <summary>The look cell levels are seen in when none is asked for: <c>morning</c>.</summary>
    public const string DefaultLook = "morning";

    /// <summary>The name that keeps the level's own sun (its manifest's) and no look.</summary>
    public const string LevelsOwn = "level";

    /// <summary>The look asked for (<see cref="ModernLooks.Names"/> or <see cref="LevelsOwn"/>), or null for <see cref="DefaultLook"/>.</summary>
    public static string? Look { get; set; }

    /// <summary>The hour to put the sun at (over Prague, on the level's day; <see cref="ModernSettings.TimeOfDay"/>), or null.</summary>
    public static float? TimeOfDay { get; set; }
    /// <summary>The day of the year to put the sun on whatever the level's date says (<c>--day n</c>, for testing; Vitomir's own), or null.</summary>
    public static int? Day { get; set; }

    /// <summary>The clouds' cover 0..1 (<c>--clouds</c>), the wind as a bearing it blows from and meters a second (<c>--wind</c>), the sky's march steps (<c>--cloud-steps</c>); null keeps the look's.</summary>
    public static float? CloudCover { get; set; }
    public static (float From, float Speed)? Wind { get; set; }
    public static int? CloudSteps { get; set; }
    /// <summary>Where in their drift the clouds start, seconds (<c>--cloud-time</c>; <see cref="ModernCloudSettings.ClockOffset"/>), or null.</summary>
    public static float? CloudTime { get; set; }

    /// <summary>The graphics quality asked for (<c>--quality low|medium|high|ultra|auto</c>; <see cref="ModernQualities"/>), or null.</summary>
    public static string? Quality { get; set; }
    /// <summary>Whether a quality asked for is kept in the player's <c>vitomir.ini</c> (a windowed run; not a still or a replay).</summary>
    public static bool RememberQuality { get; set; }
    /// <summary>The preset in force, once <see cref="ResolveQuality"/> has run (or a test sets it); null keeps the renderer's defaults (medium's).</summary>
    public static ModernQualityPreset? Preset { get; set; }
    /// <summary>The sky's clouds at half resolution (<c>--cloud-pass half|full</c>; <see cref="ModernCloudSettings.HalfResolution"/>), or null.</summary>
    public static bool? CloudsHalf { get; set; }
    /// <summary>Temporal anti-aliasing on or off whatever the preset says (<c>--taa</c>, <c>--no-taa</c>), or null.</summary>
    public static bool? Taa { get; set; }
    /// <summary>The level's light probes on or off whatever the preset says (<c>--probes on|off</c>; Vitomir's own), or null.</summary>
    public static bool? Probes { get; set; }
    /// <summary>A scale on the probes' bounced light (<c>--probe-bounce x</c>; Vitomir's own), or null.</summary>
    public static float? ProbeBounce { get; set; }
    /// <summary>The exposure whatever the look says (<c>--exposure x</c>; Vitomir's own), or null.</summary>
    public static float? Exposure { get; set; }
    /// <summary>
    /// The reach of the screen's ambient occlusion in meters whatever the settings say, 0 turning it off
    /// (<c>--ao-radius m</c>; Vitomir's own: for telling what the occlusion takes from the probes' light), or null.
    /// </summary>
    public static float? AoRadius { get; set; }
    /// <summary>Hex tiling on or off whatever the quality says (<c>--tiling hex|plain</c>; Vitomir's own), or null.</summary>
    public static bool? Tiling { get; set; }

    /// <summary>
    /// Works out the quality preset for this run, once: the option, else the player's <c>vitomir.ini</c> (<c>[modern] quality</c>),
    /// else the GPU (the platform renderer's <see cref="ModernQualities.Resolve"/>); a choice made on the command line is kept
    /// in the ini for the next run when <see cref="RememberQuality"/> (a played or viewed window, not a still, a bench or a replay).
    /// </summary>
    public static ModernQualityPreset ResolveQuality(Gpu gpu)
    {
        if (Preset is { } known) return known;
        var path = Diag.UserSettingsPath;
        var q = ModernQualities.Resolve(Quality, KeptQuality(IniFile.Read(path)), ModernQualities.AdapterName(gpu), out var why);
        if (why == "kept in the settings") why = $"[{ModernQualities.Section}] {ModernQualities.Key} in vitomir.ini";
        Console.WriteLine($"quality: {ModernQualities.Name(q)} ({why})");
        if (RememberQuality && Quality is not null && ModernQualities.Check(Quality) && !SettingsFile.Replaying)
        {
            try { SettingsFile.Set(path, ModernQualities.Section, ModernQualities.Key, ModernQualities.Parse(Quality) is { } chosen ? ModernQualities.Name(chosen) : "auto"); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"quality: not kept in {path}: {e.Message}"); }
        }
        return Preset = ModernQualityPreset.For(q);
    }

    /// <summary>Returns what the player's <c>vitomir.ini</c> keeps for the quality (<c>[modern] quality</c>, as written), or null.</summary>
    public static string? KeptQuality(IniFile ini) => ini[ModernQualities.Section + "." + ModernQualities.Key];

    /// <summary>Keeps <paramref name="quality"/> in <paramref name="settingsPath"/>, the file's other lines left as they are.</summary>
    public static void KeepQuality(string settingsPath, ModernQuality quality) =>
        SettingsFile.Set(settingsPath, ModernQualities.Section, ModernQualities.Key, ModernQualities.Name(quality));

    /// <summary>The streamer's settings: the quality's, then the environment's (<see cref="ModernStreamSettings.FromEnvironment(ModernQualityPreset?)"/>).</summary>
    public static ModernStreamSettings StreamSettings() => ModernStreamSettings.FromEnvironment(Preset);

    /// <summary>The look to apply: the one asked for, else the default.</summary>
    public static string LookName => Look ?? DefaultLook;

    /// <summary>
    /// By night (the dusk look), the stops it lifts the picture over the day's, for a level's areas to count their night
    /// from (<see cref="Vitomir.Formats.L2.L2Area.StopsBy"/>; Vitomir's own); 0 when an exposure is asked for outright
    /// (<c>--exposure</c>), which no look lifts; null by day.
    /// </summary>
    public static float? NightLift =>
        string.Equals(LookName, "dusk", StringComparison.OrdinalIgnoreCase) ? (Exposure is null ? ModernLooks.NightLiftStops : 0f) : null;

    /// <summary>The day asked for, the look, then the quality preset, then the time of day and the clouds' options, over settings already read from the level (its date among them).</summary>
    public static void Apply(ModernSettings settings)
    {
        var name = LookName;
        if (Day is { } day) settings.Day = Math.Clamp(day, 1, 365);   // before the look, which follows the date
        if (!string.Equals(name, LevelsOwn, StringComparison.OrdinalIgnoreCase) && !ModernLooks.Apply(settings, name))
            Console.Error.WriteLine($"look: no look named {name}; the looks are {string.Join(", ", ModernLooks.Names)}, {LevelsOwn}");
        Preset?.Apply(settings);   // the quality's cost settings (ours); the options below override it
        if (CloudsHalf is { } half) settings.Clouds.HalfResolution = half;
        if (Taa is { } taa) settings.Taa = taa;
        if (TimeOfDay is { } hour) { settings.NorthYaw = settings.LevelNorthYaw; settings.TimeOfDay(hour, settings.Day); }   // the real sky's sun: by the level's compass
        if (CloudCover is { } cover) settings.Clouds.Cover = Math.Clamp(cover, 0f, 1f);
        if (Wind is { } wind) (settings.Clouds.WindFrom, settings.Clouds.WindSpeed) = wind;
        if (CloudSteps is { } steps) settings.Clouds.Steps = Math.Clamp(steps, 0, 64);
        if (CloudTime is { } time) settings.Clouds.ClockOffset = time;
        if (Probes is { } probes) settings.Probes = probes;
        if (ProbeBounce is { } bounce) settings.ProbeBounce = MathF.Max(bounce, 0f);
        if (Exposure is { } exposure) settings.Exposure = MathF.Max(exposure, 0f);
        if (Tiling is { } hex) settings.HexTiling = hex;
        if (AoRadius is { } reach) { if (reach > 0f) settings.AoRadiusMetres = reach; else settings.AmbientOcclusion = false; }
    }

    /// <summary>
    /// The modern path's settings for a cooked level's manifest (its <c>extras.modern</c>: the sun's bearing and height, exposure,
    /// haze; its compass and its date) over the renderer's defaults, then the look (<see cref="Apply"/>); <c>VITOMIR_CELL_SUN</c>
    /// (az,el) over all, for a look without a re-cook (a harness aid). What <c>--probes-at</c> lights its sums with.
    /// </summary>
    public static ModernSettings SettingsFor(Vitomir.Formats.L2.L2Manifest manifest)
    {
        var s = new ModernSettings();
        if (manifest.Extras["modern"] is System.Text.Json.Nodes.JsonObject m)
        {
            float? F(string key) => m[key] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue(out double d) ? (float)d : null;
            s.SunAzimuth = F("sunAzimuth") ?? s.SunAzimuth;
            s.SunElevation = F("sunElevation") ?? s.SunElevation;
            s.NorthYaw = F("northYaw") ?? s.NorthYaw;
            s.LevelNorthYaw = s.NorthYaw;
            s.Exposure = F("exposure") ?? s.Exposure;
            s.HazeVisibilityMetres = F("hazeVisibility") ?? s.HazeVisibilityMetres;
        }
        if (manifest.North is { } north) s.NorthYaw = s.LevelNorthYaw = north.Yaw;   // the level's compass (ours)
        var date = Vitomir.Formats.L2.L2Date.Of(manifest);   // the level's date (ours): what the morning's sun follows
        (s.Day, s.Hour) = (date.DayOfYear, date.Hour);
        Apply(s);   // --look, --time-of-day, --day (ours)
        if (Environment.GetEnvironmentVariable("VITOMIR_CELL_SUN") is { Length: > 0 } sun)
        {
            var p = sun.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            (s.SunAzimuth, s.SunElevation) = (p[0], p[1]);
        }
        return s;
    }

    /// <summary>
    /// The renderer's eye for a tool's camera (the platform renderer's <see cref="LookCamera"/>: its place, turn, roll and
    /// near plane, and its vertical angle from the camera's 4:3 one).
    /// </summary>
    internal static LookCamera Eye(EngineCamera c) => new()
    {
        Position = c.Position, Yaw = c.Yaw, Pitch = c.Pitch, Roll = c.Roll, Near = c.Near,
        VerticalFov = 2f * MathF.Atan(MathF.Tan(c.HorizontalFov43 * MathF.PI / 360f) * 3f / 4f),
    };
}
