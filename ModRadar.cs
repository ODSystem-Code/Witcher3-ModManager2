using System.IO;
using static WitcherWerkstatt.MainWindow;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

// Rules are shipped with the application only after checking both original
// archives, exact versions, feature behavior and activation conditions.
// Unknown or ambiguous evidence MUST never produce a finding.
internal record RadarFile(string Path, string Sha256);
internal record RadarActivation(bool AlwaysOn, string? SettingsPath = null, string? SettingsSha256 = null, bool InGameFolder = false);
internal record RadarVariant(long NexusId, string Version, RadarFile[] Files, RadarActivation Activation);
internal record RadarRule(RadarVariant Left, RadarVariant Right, string German, string English, string Chinese);
internal record RadarOverlap(string Left, string Right, string Feature, string SourceLeft, string SourceRight)
{
    internal string Description => $"{Left} · {Right} — {Feature}{Environment.NewLine}{SourceLeft}{Environment.NewLine}{SourceRight}";
}

internal sealed partial class Engine
{
    // Do not add a rule merely because two Nexus descriptions use similar words.
    // Almighty Geralt is a research candidate, NOT a verified rule yet.
    private static readonly RadarRule[] VerifiedRadarRules = [];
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
            ? v.Activation.SettingsPath is null && v.Activation.SettingsSha256 is null
            : !string.IsNullOrWhiteSpace(v.Activation.SettingsPath) && ValidProof(v.Activation.SettingsSha256));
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
                SameProof(HashFile(settings),v.Activation.SettingsSha256!);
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
                    L(rule.German,rule.English,rule.Chinese),RadarSource(rule.Left.NexusId),RadarSource(rule.Right.NexusId)));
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
