// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Net;
using System.Text.RegularExpressions;
using Vitomir.Platform.Presentation;

namespace Vitomir.Platform.Reports;

/// <summary>
/// What a bug report leaves out of the text it carries, since a report is posted in public: the player's Windows folder becomes
/// <c>%USERPROFILE%</c>, their Windows user name <c>%USERNAME%</c>, and the computer's name <c>%COMPUTERNAME%</c>; every network address
/// with its port, and every host name typed to join a game, becomes <c>(hidden)</c>. The loopback and the unspecified address stay, since
/// they say nothing about the player's network. [Q397]
/// </summary>
public sealed partial class Redaction
{
    /// <summary>The words that stand for what was removed.</summary>
    public const string ProfileWord = StreamerMode.ProfileWord, UserWord = "%USERNAME%", MachineWord = "%COMPUTERNAME%", Hidden = StreamerMode.Hidden;

    // Names that are also ordinary words in Vitomir's logs: replaced only where they are a whole folder in a path.
    static readonly HashSet<string> Ordinary = new(StringComparer.OrdinalIgnoreCase)
        { "user", "users", "admin", "administrator", "owner", "player", "game", "games", "home", "guest", "default", "public", "pc", "desktop", "local", "vitomir" };

    readonly string? profile, userName, machineName;
    readonly Regex? machine, user;
    readonly string[] secrets;

    /// <summary>
    /// Makes a redaction for <paramref name="profile"/> (the player's Windows folder, or null), <paramref name="userName"/>,
    /// <paramref name="machineName"/> and the <paramref name="secrets"/> (host names typed to join a game). A name shorter than three
    /// characters isn't accepted, since it would hide parts of ordinary words.
    /// </summary>
    public Redaction(string? profile, string? userName, string? machineName, IEnumerable<string>? secrets = null)
    {
        string root = (profile ?? "").TrimEnd('\\', '/');
        this.profile = root.Length < 3 ? null : root;
        this.userName = userName;
        this.machineName = machineName;
        machine = NameRegex(machineName);
        user = NameRegex(userName);
        this.secrets = [.. (secrets ?? []).SelectMany(StreamerMode.SecretForms).Distinct(StringComparer.OrdinalIgnoreCase)
                                          .OrderByDescending(s => s.Length)];
    }

    /// <summary>Returns the redaction for the player on this computer, with <paramref name="secrets"/> also hidden.</summary>
    public static Redaction ThisMachine(IEnumerable<string>? secrets = null) =>
        new(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName, Environment.MachineName, secrets);

    /// <summary>Returns the same redaction with <paramref name="more"/> secrets also hidden.</summary>
    public Redaction With(IEnumerable<string> more) => new(profile, userName, machineName, [.. secrets, .. more]);

    /// <summary>
    /// Returns <paramref name="text"/> with what this redaction removes replaced. With <paramref name="addresses"/> false, network
    /// addresses are left alone (the launcher's own report, which holds none but does hold driver versions that look like one).
    /// </summary>
    public string Apply(string text, bool addresses = true)
    {
        if (string.IsNullOrEmpty(text)) return text;
        foreach (var secret in secrets) text = Replace(text, secret, Hidden);
        if (profile is not null)
        {
            text = Folder(text, profile);
            if (profile.Contains('\\')) text = Folder(text, profile.Replace('\\', '/'));
        }
        if (machine is { } m) text = m.Replace(text, MachineWord);
        if (user is { } u) text = u.Replace(text, UserWord);
        return addresses ? StreamerMode.Mask(text, null, null, Kept) : text;
    }

    /// <summary>Returns every host name given to <c>--join</c> in <paramref name="text"/> (a log's command lines).</summary>
    public static IEnumerable<string> JoinedHosts(string text)
    {
        foreach (Match m in JoinArgument().Matches(text)) yield return m.Groups[1].Value.Trim('"', '\'');
    }

    /// <summary>Returns every address a game's settings kept as the last one joined (<c>lastaddress=…</c> in its <c>vitomir.ini</c>).</summary>
    public static IEnumerable<string> LastAddresses(string text)
    {
        foreach (Match m in LastAddress().Matches(text)) yield return m.Groups[1].Value.Trim();
    }

    /// <summary>
    /// Returns <paramref name="texts"/> redacted by <paramref name="redaction"/> together, with every host name any of them joined
    /// by (<see cref="JoinedHosts"/>, <see cref="LastAddresses"/>) hidden in all of them.
    /// </summary>
    public static IReadOnlyList<string> All(IReadOnlyList<string> texts, Redaction redaction)
    {
        var with = redaction.With(texts.SelectMany(t => JoinedHosts(t).Concat(LastAddresses(t))));
        return [.. texts.Select(t => with.Apply(t))];
    }

    /// <summary>Returns true for an address that says nothing about the player's network: the loopback or the unspecified address.</summary>
    public static bool Kept(string address)
    {
        string a = address.Trim();
        if (a.StartsWith('['))
        {
            int close = a.IndexOf(']');
            a = close > 0 ? a[1..close] : a;
        }
        else if (a.Count(c => c == ':') == 1) a = a[..a.IndexOf(':')];       // an IPv4 address with its port
        int zone = a.IndexOf('%');
        if (zone > 0) a = a[..zone];
        if (!IPAddress.TryParse(a, out var ip))
        {
            // A bare IPv6 address with a port after its IPv4 part (::ffff:127.0.0.1:5000).
            int last = a.LastIndexOf(':');
            if (last <= 0 || !IPAddress.TryParse(a[..last], out ip)) return false;
        }
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any);
    }

    /// <summary>Replaces the player's folder where it is a whole folder (in any case): Anna's folder, never Annabel's.</summary>
    static string Folder(string text, string folder) =>
        Regex.Replace(text, Regex.Escape(folder) + @"(?![\w.-])", ProfileWord.Replace("$", "$$"), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static string Replace(string text, string what, string with)
    {
        int at = text.IndexOf(what, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return text;
        var sb = new System.Text.StringBuilder(text.Length);
        int from = 0;
        while (at >= 0)
        {
            sb.Append(text, from, at - from).Append(with);
            from = at + what.Length;
            at = text.IndexOf(what, from, StringComparison.OrdinalIgnoreCase);
        }
        return sb.Append(text, from, text.Length - from).ToString();
    }

    /// <summary>Returns a pattern for a name as a whole word (in any case), or, for a name that is also an ordinary word, only as a whole folder in a path.</summary>
    static Regex? NameRegex(string? name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length < 3) return null;
        string n = Regex.Escape(name);
        return Ordinary.Contains(name)
            ? new Regex(@"(?<=[\\/])" + n + @"(?=[\\/]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline)
            : new Regex(@"(?<![\p{L}\p{N}_])" + n + @"(?![\p{L}\p{N}_])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    [GeneratedRegex(@"--join[ =]+(""[^""]+""|\S+)", RegexOptions.CultureInvariant)]
    private static partial Regex JoinArgument();

    [GeneratedRegex(@"^\s*lastaddress\s*=\s*(.+?)\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex LastAddress();
}
