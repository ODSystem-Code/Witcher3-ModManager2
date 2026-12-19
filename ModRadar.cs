using System.IO;
using static WitcherWerkstatt.MainWindow;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

// Rules are shipped with the application only after checking both original
// archives, exact versions, feature behavior and activation conditions.
// Unknown or ambiguous evidence MUST never produce a finding.
internal record RadarFile(string Path, string Sha256);
internal record RadarIniProof(string Section, string Key, string[] ActiveValues);
internal record RadarActivation(bool AlwaysOn, string? SettingsPath = null, string? SettingsSha256 = null, bool InGameFolder = false, RadarIniProof? Ini = null);
internal record RadarVariant(long NexusId, string Version, RadarFile[] Files, RadarActivation Activation);
internal record RadarRule(RadarVariant Left, RadarVariant Right, string German, string English, string Chinese,
    string GermanNote = "", string EnglishNote = "", string ChineseNote = "");
internal record RadarOverlap(string Left, string Right, string Feature, string SourceLeft, string SourceRight, string Note = "")
{
    internal string Description => $"{Left} · {Right} — {Feature}" +
        (Note.Length == 0 ? "" : Environment.NewLine + Note) +
        $"{Environment.NewLine}{SourceLeft}{Environment.NewLine}{SourceRight}";
}

internal sealed partial class Engine
{
    // Do not add a rule merely because two Nexus descriptions use similar words.
    // Only the specific shared behavior described by each rule is verified.
    // Differences in protection, surrounding features and runtime compatibility
    // are not treated as equivalence.
    private static readonly RadarRule[] VerifiedRadarRules =
    [
        new(
            new(15778,"2.0",
            [
                new("mods/modAlmightyGeralt/content/scripts/local/ag_config.ws","a6207aeb647fbcb9dca4c08d9f433a81fa97ea9ba32def1ab6294d00207b2e53"),
                new("mods/modAlmightyGeralt/content/scripts/local/ag_core.ws","17c0982558b0a65cbc8de87fc7e1cd885621e48af8451bc830ef893570c916af"),
                new("mods/modAlmightyGeralt/content/scripts/local/ag_world.ws","8caeea78125c86969cc330cdeeb4c8ff22043954281fa8abeef5bba3e98d6d37"),
                new("bin/config/r4game/user_config_matrix/pc/AlmightyGeralt.xml","9cc808f77abd171963265d977494346ed06cb27b1ed42c2fff23c666f3947b46")
            ],new(false,"dx12user.settings",Ini:new("AG_Freedom","fastTravelAnywhere",["true","1"]))),
            new(14369,"1.0.2",
            [
                new("mods/modFastTravelAnywhereNG/content/scripts/local/fast_travel_anywhere/fta_main.ws","3f5c79035b4dc641602e130af939873778ff444558161f7a14d556473c7bf07d"),
                new("mods/modFastTravelAnywhereNG/content/info.json","ebd347a624cc98894defb2aa5c87ad6553a767bd9b896bcd44464801880e24e0")
            ],new(true)),
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "Fast Travel Anywhere NG hat zusätzliche Sperren, etwa bei aktiven Questzielen in Innenräumen, Dialogen oder nahe deaktivierten Wegweisern. Die Mods sind nicht vollständig austauschbar. Der Hinweis bestätigt die gemeinsame Skriptfunktion, keinen Spiel-Kompatibilitätstest.",
            "Fast Travel Anywhere NG has additional restrictions, for example near active quest objectives indoors, during dialogue or near disabled signposts. The mods are not fully interchangeable. This confirms shared script functionality, not a game compatibility test.",
            "Fast Travel Anywhere NG 还有额外限制，例如室内存在活跃任务目标、对话期间或附近路牌被禁用时。两者并非完全可互换。此提示仅确认共同脚本功能，不代表游戏兼容性测试。")
    ];
    internal static int RadarRuleCount => VerifiedRadarRules.Length;

    private static string RadarSource(long id) => $"https://www.nexusmods.com/witcher3/mods/{id}";
    private static bool ValidProof(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);
    private static bool SameProof(string? actual, string expected) =>
        ValidProof(expected) && string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
    private static string? ProofFolder(RadarFile file)
    {
        var parts = file.Path.Split('/');
        return parts.Length >= 4 && IgnoreCase.Equals(parts[0], "mods") && IsModFolder(parts[1])
            ? parts[1] : null;
    }
    private static bool ValidVariant(RadarVariant v) =>
        v.NexusId > 0 && !string.IsNullOrWhiteSpace(v.Version) &&
        v.Files.Length > 0 && v.Files.Any(f => ProofFolder(f) is not null) &&
        v.Files.All(f => ValidProof(f.Sha256)) &&
        (v.Activation.AlwaysOn
            ? v.Activation.SettingsPath is null && v.Activation.SettingsSha256 is null && v.Activation.Ini is null
            : !string.IsNullOrWhiteSpace(v.Activation.SettingsPath) &&
                (v.Activation.Ini is { } ini
                    ? v.Activation.SettingsSha256 is null && ValidIniProof(ini)
                    : ValidProof(v.Activation.SettingsSha256)));

    private static bool ValidIniProof(RadarIniProof proof) =>
        !string.IsNullOrWhiteSpace(proof.Section) && !string.IsNullOrWhiteSpace(proof.Key) &&
        proof.Section.IndexOfAny(['[',']','\r','\n']) < 0 && proof.Key.IndexOfAny(['=','\r','\n']) < 0 &&
        proof.ActiveValues.Length > 0 && proof.ActiveValues.All(v => !string.IsNullOrWhiteSpace(v));

    // An exact section/key/value check is less brittle than hashing all settings.
    // Reject duplicate sections and keys (including case variants), malformed
    // headers, unsupported values, and missing evidence instead of guessing.
    private static bool VerifiedIni(string path, RadarIniProof proof)
    {
        if (!ValidIniProof(proof) || !File.Exists(path) || new FileInfo(path).Length > 4 * 1024 * 1024) return false;
        int sections = 0, keys = 0;
        bool inside = false;
        string? value = null;
        using var reader = new StreamReader(path, new System.Text.UTF8Encoding(false,true), true);
        while (reader.ReadLine() is { } line)
        {
            if (line.Contains('\0') || line.Contains('\uFFFD')) return false;
            var t = line.Trim();
            if (t.Length == 0 || t.StartsWith(';') || t.StartsWith('#')) continue;
            if (t.StartsWith('['))
            {
                if (!t.EndsWith(']') || t.Length < 3 || t[1..^1].IndexOfAny(['[',']']) >= 0) return false;
                var section = t[1..^1].Trim();
                inside = IgnoreCase.Equals(section,proof.Section);
                if (inside && (++sections > 1 || !string.Equals(section,proof.Section,StringComparison.Ordinal))) return false;
                continue;
            }
            if (!inside) continue;
            int eq = t.IndexOf('=');
            if (eq <= 0) return false;
            var key = t[..eq].Trim();
            if (!IgnoreCase.Equals(key,proof.Key)) continue;
            if (++keys > 1 || !string.Equals(key,proof.Key,StringComparison.Ordinal)) return false;
            value = t[(eq+1)..].Trim();
        }
        return sections == 1 && keys == 1 && value is not null &&
            proof.ActiveValues.Contains(value,StringComparer.Ordinal);
    }
    private static bool SameIdentity(ModRow row, RadarVariant v) =>
        row.NexusPage?.AbsolutePath == $"/witcher3/mods/{v.NexusId}" &&
        string.Equals(row.Version, v.Version, StringComparison.Ordinal);

    // Check current on-disk files, not just receipt hashes or folder names.
    private bool VerifiedInstalled(ModRow row, RadarVariant v, HashSet<string> activeFolders)
    {
        if (!ValidVariant(v) || !row.Enabled || row.Removed || !SameIdentity(row,v)) return false;
        try
        {
            foreach (var file in v.Files)
            {
                if (ProofFolder(file) is { } folder &&
                    (!activeFolders.Contains(folder) || !row.Folders.Contains(folder, IgnoreCase))) return false;
                if (!row.Parts.Any(p => ClaimsFile(p,file.Path))) return false;
                if (!SameProof(HashFile(SafePath(locations.Game,file.Path)),file.Sha256)) return false;
            }
            if (v.Activation.AlwaysOn) return true;
            var settings = SafePath(v.Activation.InGameFolder ? locations.Game : locations.Settings,v.Activation.SettingsPath!);
            return BelongsToCurrentInstallation(settings) &&
                (v.Activation.Ini is { } ini ? VerifiedIni(settings,ini) : SameProof(HashFile(settings),v.Activation.SettingsSha256!));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
        {
            return false; // missing, inaccessible, malformed or linked evidence
        }
    }

    private static bool VerifiedArchive(Receipt receipt, RadarVariant v)
    {
        // An optional feature in a not-yet-installed archive cannot be assumed on.
        if (!ValidVariant(v) || !receipt.Enabled || !v.Activation.AlwaysOn ||
            !string.Equals(receipt.Nexus,RadarSource(v.NexusId),StringComparison.Ordinal) ||
            !string.Equals(receipt.Version,v.Version,StringComparison.Ordinal)) return false;
        return v.Files.All(f => receipt.Files.Count(p => IgnoreCase.Equals(p.Path,f.Path) &&
            SameProof(p.Hash,f.Sha256)) == 1);
    }

    internal RadarOverlap[] RadarCompare(ModRow[] rows, OrderRow[] order, Receipt? incoming = null, RadarRule[]? rules = null)
    {
        var activeFolders = order.Where(r => r.Origin == "Spielordner").Select(r => r.Name).ToHashSet(IgnoreCase);
        var results = new List<RadarOverlap>();
        foreach (var rule in rules ?? VerifiedRadarRules)
        {
            if (rule.Left.NexusId == rule.Right.NexusId) continue;
            var left = rows.Where(r => VerifiedInstalled(r,rule.Left,activeFolders)).Take(2).ToArray();
            var right = rows.Where(r => VerifiedInstalled(r,rule.Right,activeFolders)).Take(2).ToArray();
            string? first = null, second = null;
            if (incoming is null)
            {
                if (left.Length == 1 && right.Length == 1 && left[0] != right[0])
                { first = left[0].DisplayName; second = right[0].DisplayName; }
            }
            else if (VerifiedArchive(incoming,rule.Left) && right.Length == 1 && left.Length == 0)
            { first = NexusArchiveSource(incoming.Name).Name; second = right[0].DisplayName; }
            else if (VerifiedArchive(incoming,rule.Right) && left.Length == 1 && right.Length == 0)
            { first = left[0].DisplayName; second = NexusArchiveSource(incoming.Name).Name; }
            if (first is not null && second is not null)
                results.Add(new($"{first} ({rule.Left.Version})",$"{second} ({rule.Right.Version})",
                    L(rule.German,rule.English,rule.Chinese),RadarSource(rule.Left.NexusId),RadarSource(rule.Right.NexusId),
                    L(rule.GermanNote,rule.EnglishNote,rule.ChineseNote)));
        }
        return results.Distinct().ToArray();
    }

    private RadarOverlap[] RadarForImport(Receipt incoming)
    {
        if (RadarRuleCount == 0) return [];
        try
        {
            var (rows, order) = Scan();
            return RadarCompare(rows,order,incoming);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or System.Xml.XmlException or ArgumentException)
        {
            // Radar is advisory and never blocks installation on missing evidence.
            return [];
        }
    }
}
