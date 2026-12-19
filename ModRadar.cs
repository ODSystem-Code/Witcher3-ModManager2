using System.IO;
using static WitcherWerkstatt.MainWindow;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

// Rules are shipped with the application only after checking both original
// archives, exact versions and the functionality implemented by the files.
// Unknown or ambiguous evidence MUST never produce a finding.
internal record RadarFile(string Path, string Sha256);
internal record RadarVariant(long NexusId, string Version, RadarFile[] Files, string? Name = null);
internal record RadarRule(RadarVariant Left, RadarVariant Right, string German, string English, string Chinese,
    string GermanNote = "", string EnglishNote = "", string ChineseNote = "");
internal record RadarOverlap(string Left, string Right, string Feature, string SourceLeft, string SourceRight, string Note = "", string? InstalledProvider = null)
{
    internal string Description => (InstalledProvider is null ? $"{Left} · {Right} — {Feature}" :
        L("Bereits vorhanden in: ","Already provided by: ","已包含于：") + InstalledProvider + Environment.NewLine +
        L("Gemeinsame Funktion: ","Shared feature: ","共同功能：") + Feature + Environment.NewLine +
        L("Der Hinweis gilt unabhängig davon, ob die Funktion eingeschaltet ist.",
          "This notice applies regardless of whether the feature is switched on.",
          "无论该功能是否启用，均适用此提示。")) +
        (Note.Length == 0 ? "" : Environment.NewLine + Note) +
        $"{Environment.NewLine}{SourceLeft}{Environment.NewLine}{SourceRight}";
}

internal sealed partial class Engine
{
    // Do not add a rule merely because two Nexus descriptions use similar words.
    // Only the specific shared behavior described by each rule is verified.
    // Differences in protection, surrounding features and runtime compatibility
    // are not treated as equivalence.
    private static readonly RadarVariant AgTravel = new(15778,"2.0",
            [
                new("mods/modAlmightyGeralt/content/scripts/local/ag_config.ws","a6207aeb647fbcb9dca4c08d9f433a81fa97ea9ba32def1ab6294d00207b2e53"),
                new("mods/modAlmightyGeralt/content/scripts/local/ag_core.ws","17c0982558b0a65cbc8de87fc7e1cd885621e48af8451bc830ef893570c916af"),
                new("mods/modAlmightyGeralt/content/scripts/local/ag_world.ws","8caeea78125c86969cc330cdeeb4c8ff22043954281fa8abeef5bba3e98d6d37"),
                new("bin/config/r4game/user_config_matrix/pc/AlmightyGeralt.xml","9cc808f77abd171963265d977494346ed06cb27b1ed42c2fff23c666f3947b46")
            ],"Almighty Geralt");
    private static readonly RadarVariant AgMapIcons = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/qol/revealMapIcons.ws","8972cc97861cb940cbd528d2cadcdb89a5e60b38c9e965eaf9396aa51e91938e")]
    };
    private static readonly RadarVariant AgMarker = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/ag_progress.ws","acda9b2361771f8549bc48f61539497d25db83fae525bec5df52984b0141b61e")]
    };
    private static readonly RadarVariant FastTravelNg = new(14369,"1.0.2",
            [
                new("mods/modFastTravelAnywhereNG/content/scripts/local/fast_travel_anywhere/fta_main.ws","3f5c79035b4dc641602e130af939873778ff444558161f7a14d556473c7bf07d"),
                new("mods/modFastTravelAnywhereNG/content/info.json","ebd347a624cc98894defb2aa5c87ad6553a767bd9b896bcd44464801880e24e0")
            ],"Fast Travel Anywhere NG");
    private static readonly RadarVariant Aqm = new(13087,"1.12.0",
    [
        new("mods/modAllQuestMarkersOnMapRemaster/content/scripts/local/AllQuestMarkersOnMapRemaster.ws","58165e8b9f1af315db56fd75d3358a49b0ea32b143fbc15d7cc226843f6d730b"),
        new("bin/config/r4game/user_config_matrix/pc/AllQuestMarkersOnMapRemaster.xml","9ecc522436921bb3860e5a47990cbe1985f720cc7d7d924f2efeefb5b1deee28")
    ],"All Quest Markers on Map Remaster");

    private static readonly RadarRule[] VerifiedRadarRules =
    [
        new(AgTravel, FastTravelNg,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "Fast Travel Anywhere NG hat zusätzliche Sperren, etwa bei aktiven Questzielen in Innenräumen, Dialogen oder nahe deaktivierten Wegweisern. Die Mods sind nicht vollständig austauschbar. Der Hinweis bestätigt die gemeinsame Skriptfunktion, keinen Spiel-Kompatibilitätstest.",
            "Fast Travel Anywhere NG has additional restrictions, for example near active quest objectives indoors, during dialogue or near disabled signposts. The mods are not fully interchangeable. This confirms shared script functionality, not a game compatibility test.",
            "Fast Travel Anywhere NG 还有额外限制，例如室内存在活跃任务目标、对话期间或附近路牌被禁用时。两者并非完全可互换。此提示仅确认共同脚本功能，不代表游戏兼容性测试。"),
        new(AgTravel, Aqm,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "All Quest Markers on Map Remaster bietet weitere Reiseoptionen und Questmarker. Die Prüfungen unterscheiden sich; kein vollständiger Ersatz und kein Spieltest.",
            "All Quest Markers on Map Remaster offers additional travel options and quest markers. Restrictions differ; not a full replacement or game test.",
            "All Quest Markers on Map Remaster 还提供其他旅行选项和任务标记。限制条件不同；并非完全替代，也未经游戏测试。"),
        new(FastTravelNg, Aqm,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "Die Reise- und Schutzoptionen unterscheiden sich. All Quest Markers on Map Remaster enthält weitere Karten- und Questfunktionen. Kein vollständiger Ersatz und kein Spieltest.",
            "Travel and safety options differ. All Quest Markers on Map Remaster includes additional map and quest features. Not a full replacement or game test.",
            "旅行选项及保护条件不同。All Quest Markers on Map Remaster 还包含其他地图和任务功能。并非完全替代，也未经游戏测试。"),
        new(AgMapIcons, Aqm,
            "Tatsächliche Kartensymbole für noch nicht besuchte Orte statt Fragezeichen, z. B. Banditenlager.",
            "Actual map icons for unvisited locations instead of question marks, e.g. bandit camps.",
            "以实际地图图标代替未到访地点的问号，例如强盗营地。",
            "Almighty Geralt ändert dabei auch den Entdeckungsstatus; All Quest Markers on Map Remaster kann die Symbole anders darstellen, ohne Orte zwingend als entdeckt zu markieren. Kein vollständiger Ersatz und kein Spieltest.",
            "Almighty Geralt also changes discovery status; All Quest Markers on Map Remaster can change icon appearance without necessarily marking locations discovered. Not a full replacement or game test.",
            "Almighty Geralt 还会改变发现状态；All Quest Markers on Map Remaster 可改变图标显示而不一定将地点标记为已发现。并非完全替代，也未经游戏测试。"),
        new(AgMarker, Aqm,
            "Teleportieren zu einer selbst gesetzten Kartenmarkierung (normale Erkundung).",
            "Teleport to a custom map marker (normal exploration).",
            "普通探索时传送到自定义地图标记。",
            "Almighty Geralt verwendet eine Aktion für die erste oder letzte Markierung; All Quest Markers on Map Remaster erlaubt die Auswahl über die Karte. Einschränkungen unterscheiden sich. Kein vollständiger Ersatz und kein Spieltest.",
            "Almighty Geralt uses an action for the first or last marker; All Quest Markers on Map Remaster allows selection from the map. Restrictions differ. Not a full replacement or game test.",
            "Almighty Geralt 对第一个或最后一个标记执行传送操作；All Quest Markers on Map Remaster 可在地图上选择标记。限制不同。并非完全替代，也未经游戏测试。")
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
        v.Files.All(f => ValidProof(f.Sha256));
    private static bool IdentityCompatible(ModRow row, RadarVariant v) =>
        (string.IsNullOrWhiteSpace(row.Nexus) ||
            row.NexusPage?.AbsolutePath == $"/witcher3/mods/{v.NexusId}") &&
        (string.IsNullOrWhiteSpace(row.Version) ||
            string.Equals(row.Version,v.Version,StringComparison.Ordinal));

    // Missing metadata on manually installed mods must not hide an exact match.
    // The full verified capability fingerprint and expected folder are required;
    // contradictory IDs/versions always disqualify the match.
    private static string Label(ModRow row, RadarVariant v)
    {
        var name = v.Name ?? row.DisplayName;
        return row.NexusPage?.AbsolutePath == $"/witcher3/mods/{v.NexusId}" && row.Version == v.Version
            ? $"{name} ({v.Version})"
            : $"{name} ({L("Dateien entsprechen Version ","files match version ","文件匹配版本 ")}{v.Version})";
    }

    private bool VerifiedInstalled(ModRow row, RadarVariant v)
    {
        // This is a feature availability check, not an activation or conflict
        // check. An in-game toggle and load-order status do not change which
        // functionality the physically installed and verified files contain.
        if (!ValidVariant(v) || row.Removed || !IdentityCompatible(row,v)) return false;
        try
        {
            foreach (var file in v.Files)
            {
                if (ProofFolder(file) is { } folder &&
                    (!row.Folders.Contains(folder, IgnoreCase) || !row.Parts.Any(p => ClaimsFile(p,file.Path)))) return false;
                // Shared menu XML is checked by exact path and digest, not by
                // inferred ownership; the own mod folder proves the association.
                if (!SameProof(HashFile(SafePath(locations.Game,file.Path)),file.Sha256)) return false;
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
        {
            return false; // missing, inaccessible, malformed or linked evidence
        }
    }

    private static bool VerifiedArchive(Receipt receipt, RadarVariant v)
    {
        // Archive content is compared without assuming a feature is active.
        if (!ValidVariant(v) ||
            !string.Equals(receipt.Nexus,RadarSource(v.NexusId),StringComparison.Ordinal) ||
            !string.Equals(receipt.Version,v.Version,StringComparison.Ordinal)) return false;
        return v.Files.All(f => receipt.Files.Count(p => IgnoreCase.Equals(p.Path,f.Path) &&
            SameProof(p.Hash,f.Sha256)) == 1);
    }

    internal RadarOverlap[] RadarCompare(ModRow[] rows, Receipt? incoming = null, RadarRule[]? rules = null)
    {
        var results = new List<RadarOverlap>();
        foreach (var rule in rules ?? VerifiedRadarRules)
        {
            if (rule.Left.NexusId == rule.Right.NexusId) continue;
            var left = rows.Where(r => VerifiedInstalled(r,rule.Left)).Take(2).ToArray();
            var right = rows.Where(r => VerifiedInstalled(r,rule.Right)).Take(2).ToArray();
            string? first = null, second = null, installed = null;
            if (incoming is null)
            {
                if (left.Length == 1 && right.Length == 1 && left[0] != right[0])
                { first = Label(left[0],rule.Left); second = Label(right[0],rule.Right); }
            }
            else if (VerifiedArchive(incoming,rule.Left) && right.Length == 1 && left.Length == 0)
            { first = $"{rule.Left.Name ?? NexusArchiveSource(incoming.Name).Name} ({rule.Left.Version})"; second = Label(right[0],rule.Right); installed = second; }
            else if (VerifiedArchive(incoming,rule.Right) && left.Length == 1 && right.Length == 0)
            { first = Label(left[0],rule.Left); second = $"{rule.Right.Name ?? NexusArchiveSource(incoming.Name).Name} ({rule.Right.Version})"; installed = first; }
            if (first is not null && second is not null)
                results.Add(new(first,second,
                    L(rule.German,rule.English,rule.Chinese),RadarSource(rule.Left.NexusId),RadarSource(rule.Right.NexusId),
                    L(rule.GermanNote,rule.EnglishNote,rule.ChineseNote),installed));
        }
        return results.Distinct().ToArray();
    }

    private RadarOverlap[] RadarForImport(Receipt incoming)
    {
        if (RadarRuleCount == 0) return [];
        try
        {
            var (rows, _) = Scan();
            return RadarCompare(rows,incoming);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or System.Xml.XmlException or ArgumentException)
        {
            // Radar is advisory and never blocks installation on missing evidence.
            return [];
        }
    }
}
