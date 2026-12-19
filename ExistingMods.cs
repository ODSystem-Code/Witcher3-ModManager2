using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

internal enum ExistingAction { Toggle, Remove, Restore, Forget }
internal record ExistingBackup(ModRow Row, bool Removed, Payload[] Parked, string[]? ForgottenFiles = null);

internal sealed partial class Engine
{
    private string ExistingManifest => Path.Combine(state, "existing.json");
    private ExistingBackup[] ExistingBackups() => BelongsToCurrentInstallation(ExistingManifest)
        ? Read<ExistingBackup[]>(ExistingManifest) ?? [] : [];

    private static bool IsImportedModComponent(Component part)
    {
        if (part.Preserve) return false;
        return part.Kind switch
        {
            "dlc" => !Regex.IsMatch(Path.GetFileName(part.Path), @"^dlc\d+$", RegexOptions.IgnoreCase),
            "menu" => Ownable(part),
            "bin" or "ini" => true,
            _ => false
        };
    }

    private void AnnotateExisting(List<ModRow> rows)
    {
        var backups = ExistingBackups();
        var dx12 = Path.Combine(locations.Game, "bin", "x64_dx12");
        var claimed = rows.SelectMany(m => m.Parts).Where(p => p.Kind == "bin")
            .Select(p => p.Path).ToHashSet(IgnoreCase);
        if (Directory.Exists(dx12))
        {
            foreach (var file in Directory.EnumerateFiles(dx12))
            {
                var name = Path.GetFileName(file);
                var extension = Path.GetExtension(file);
                var path = $"bin/x64_dx12/{name}";
                if (IgnoreCase.Equals(extension, ".asi") || IgnoreCase.Equals(extension, ".addon64"))
                    if (!claimed.Contains(path))
                        rows.Add(new(name, "Spielordner", "", "", "", "", true, null, [], [new(path, "bin")],
                            ExistingKey: $"file/{path}"));
            }
        }

        // Forgetting drops the restore payload. Remember only files already present at
        // that moment, so stale Redux entries with shared/protected parts cannot
        // resurrect the removed row. A new physical installation is shown again.
        foreach (var forgotten in backups.Where(b => b.ForgottenFiles is not null))
        {
            var index = rows.FindIndex(r => IgnoreCase.Equals(r.ExistingKey, forgotten.Row.ExistingKey));
            if (index >= 0 && !HasNewExistingFiles(rows[index], forgotten.ForgottenFiles!))
                rows.RemoveAt(index);
        }
        backups = backups.Where(b => b.ForgottenFiles is null).ToArray();

        foreach (var backup in backups)
        {
            var index = rows.FindIndex(r => IgnoreCase.Equals(r.ExistingKey, backup.Row.ExistingKey));
            if (index < 0)
                rows.Add(backup.Row);
            else
                rows[index] = rows[index] with
                {
                    Parts = rows[index].Parts.Concat(backup.Row.Parts).DistinctBy(p => p.Path, IgnoreCase).ToArray()
                };
        }
        var owners = rows.Where(r => !backups.Any(b => b.Removed && IgnoreCase.Equals(b.Row.ExistingKey, r.ExistingKey)))
            .SelectMany(r => r.Parts.Where(p => p.Kind != "Taste").DistinctBy(p => p.Path, IgnoreCase))
            .GroupBy(p => p.Path, IgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), IgnoreCase);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.ExistingKey is null) continue;
            var backup = backups.FirstOrDefault(b => IgnoreCase.Equals(b.Row.ExistingKey, row.ExistingKey));
            var available = row.Parts.Any(p => Ownable(p, owners) && ImportedPartExists(p.Path));
            var restore = backup?.Removed == true;
            rows[i] = row with
            {
                Enabled = backup is null ? row.Enabled : false,
                CanToggle = !restore && (available || backup?.Parked.Length > 0),
                CanRemove = !restore && (row.Parts.Any(p => Ownable(p) && ImportedPartExists(p.Path)) || backup?.Parked.Length > 0),
                Removed = restore
            };
        }
    }

    private string[] PresentExistingFiles(ModRow row) =>
        row.Parts.Where(p => Ownable(p)).SelectMany(ExistingFiles).Distinct(IgnoreCase).ToArray();

    private bool HasNewExistingFiles(ModRow row, string[] retained)
    {
        try
        {
            return PresentExistingFiles(row).Except(retained, IgnoreCase).Any();
        }
        // Do not hide a real entry when its contents cannot be inspected.
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    private static bool Ownable(Component p, IReadOnlyDictionary<string, int>? owners = null)
    {
        if (p.Preserve || owners?.GetValueOrDefault(p.Path) > 1) return false;
        var path = p.Path.ToLowerInvariant();
        var parts = path.Split('/');
        var name = parts[^1];
        return p.Kind switch
        {
            "data" => parts.Length == 2 && parts[0] == "mods" && IsModFolder(name) &&
                !name.StartsWith("mod0000_merged", StringComparison.OrdinalIgnoreCase),
            "dlc" => parts.Length == 2 && parts[0] == "dlc" && name.StartsWith("dlc", StringComparison.OrdinalIgnoreCase) &&
                !Regex.IsMatch(name, @"^dlc\d+$"),
            "menu" => parts.Length == 6 && path.StartsWith("bin/config/r4game/user_config_matrix/pc/", StringComparison.Ordinal) &&
                name.EndsWith(".xml", StringComparison.Ordinal) &&
                name is not ("audio.xml" or "display.xml" or "gameplay.xml" or "gamma.xml" or "graphics.xml" or "hdr.xml" or
                "hidden.xml" or "hud.xml" or "info.xml" or "input.xml" or "localization.xml" or "moduleconfig.xml"),
            "bin" => parts.Length >= 3 && path.StartsWith("bin/x64_dx12/", StringComparison.Ordinal) &&
                (Path.GetExtension(name) is ".asi" or ".addon64" or ".hlsl" or ".txt" or ".dxbc" or ".dxil" or ".fx" ||
                 name == "w3loadfix.dll") && !name.StartsWith("reshade", StringComparison.Ordinal),
            _ => false
        };
    }

    private IEnumerable<string> ExistingFiles(Component part)
    {
        var root = SafePath(locations.Game, part.Path);
        if (part.Kind is not ("data" or "dlc"))
        {
            if (File.Exists(root)) yield return part.Path;
            yield break;
        }
        if (!Directory.Exists(root)) yield break;
        foreach (var path in Walk(root))
            yield return Relative(Path.GetRelativePath(locations.Game, path));

        static IEnumerable<string> Walk(string dir)
        {
            foreach (var child in Directory.EnumerateFileSystemEntries(dir))
            {
                var attributes = File.GetAttributes(child);
                if (attributes.HasFlag(FileAttributes.ReparsePoint))
                    throw new IOException(T("Verknüpfter Pfad: {0}", child));
                if (attributes.HasFlag(FileAttributes.Directory))
                {
                    foreach (var path in Walk(child)) yield return path;
                }
                else yield return child;
            }
        }
    }

    public Plan ChangeExisting(string key, ExistingAction action)
    {
        Ready();
        var priorManifest = HashFile(ExistingManifest);
        var backups = ExistingBackups();
        var restorePoint = backups.FirstOrDefault(b => b.ForgottenFiles is null && IgnoreCase.Equals(b.Row.ExistingKey, key));
        var (rows, _) = Scan();
        var row = rows.FirstOrDefault(r => IgnoreCase.Equals(r.ExistingKey, key)) ??
            throw new InvalidOperationException(T("Der Eintrag ist inzwischen nicht mehr vorhanden."));
        if ((action == ExistingAction.Toggle && !row.CanToggle) || (action == ExistingAction.Remove && !row.CanRemove) ||
            (action == ExistingAction.Restore && !row.Removed) ||
            (action == ExistingAction.Forget && (!row.Removed || restorePoint?.Removed != true)))
            throw new InvalidOperationException(T("Für diesen Eintrag ist die gewählte Aktion nicht verfügbar."));

        if (action == ExistingAction.Forget)
        {
            // Only change our own manifest; do not touch the game, settings, Redux
            // metadata or shared content-addressed blobs.
            var remaining = backups.Where(b => !IgnoreCase.Equals(b.Row.ExistingKey, key)).ToList();
            // If one of the removed files has already returned, treat it as a new
            // installation rather than hiding it as a retained shared file.
            var retainedFiles = PresentExistingFiles(row).Except(restorePoint!.Parked.Select(f => f.Path), IgnoreCase).ToArray();
            remaining.Add(new(row, false, [], retainedFiles));
            var after = Put(JsonSerializer.SerializeToUtf8Bytes(remaining, Json));
            return new("Endgültig entfernen", [new(ExistingManifest, priorManifest, after)]);
        }

        var removing = action == ExistingAction.Remove;
        var enabling = action == ExistingAction.Restore || action == ExistingAction.Toggle && !row.Enabled;
        var owners = rows.Where(r => !r.Removed).SelectMany(r => r.Parts.Where(p => p.Kind != "Taste").DistinctBy(p => p.Path, IgnoreCase))
            .GroupBy(p => p.Path, IgnoreCase).ToDictionary(g => g.Key, g => g.Count(), IgnoreCase);
        if (row.Removed)
            foreach (var part in row.Parts.Where(p => p.Kind != "Taste").DistinctBy(p => p.Path, IgnoreCase))
                owners[part.Path] = owners.GetValueOrDefault(part.Path) + 1;
        var otherParts = rows.Where(r => !r.Removed && !IgnoreCase.Equals(r.ExistingKey, key))
            .SelectMany(r => r.Parts).ToArray();
        var ownable = row.Parts.Where(p => Ownable(p, owners)).ToArray();
        var retained = row.Parts.Where(p => !Ownable(p, owners)).Select(p => p.Path).Distinct(IgnoreCase).ToArray();
        var shared = Array.Empty<string>();
        var candidates = Array.Empty<string>();
        if (removing)
        {
            candidates = row.Parts.Where(p => Ownable(p)).SelectMany(ExistingFiles).Distinct(IgnoreCase).ToArray();
            var protectedPaths = otherParts.Where(p => p.Preserve).ToArray();
            var protectedFiles = candidates.Where(file => protectedPaths.Any(p => ClaimsFile(p, file))).ToArray();
            candidates = candidates.Except(protectedFiles, IgnoreCase).ToArray();
            shared = candidates.Where(file => otherParts.Any(p => ClaimsFile(p, file))).ToArray();
            retained = row.Parts.Where(p => !Ownable(p)).Select(p => p.Path).Concat(protectedFiles)
                .Distinct(IgnoreCase).ToArray();
        }

        var keep = BuildPlan(removeShared: false);
        return shared.Length == 0 ? keep : keep with { SharedFiles = shared, RemoveShared = BuildPlan(removeShared: true) };

        Plan BuildPlan(bool removeShared)
        {
            var parked = (restorePoint?.Parked ?? []).ToDictionary(f => f.Path, f => f.Hash, IgnoreCase);
            var changes = new List<Change>();
            if (enabling)
            {
                foreach (var file in parked)
                {
                    if (!row.Parts.Any(p => Ownable(p) && ClaimsFile(p, file.Key)))
                        throw new IOException(T("Datei gehört zu einem anderen Werkstatt-Paket: {0}", file.Key));
                    var full = SafePath(locations.Game, file.Key);
                    if (File.Exists(full) || Directory.Exists(full))
                        throw new IOException(T("Dateikonflikt bei {0}. Die Datei ist bereits vorhanden.", file.Key));
                    changes.Add(new(full, null, file.Value));
                }
            }
            else
            {
                var removeFiles = removing ? (removeShared ? candidates : candidates.Except(shared, IgnoreCase)) :
                    ownable.Where(p => p.Kind != "data").SelectMany(ExistingFiles).Distinct(IgnoreCase);
                foreach (var relative in removeFiles)
                {
                    var full = SafePath(locations.Game, relative);
                    if (parked.ContainsKey(relative))
                        throw new IOException(T("Dateikonflikt bei {0}. Die Datei ist bereits vorhanden.", relative));
                    var hash = SaveIfPresent(full) ?? throw new IOException(T("Seit der Vorschau geändert: {0}", relative));
                    parked.Add(relative, hash);
                    changes.Add(new(full, hash, null));
                }
            }
            var data = (removeShared ? row.Parts.Where(p => Ownable(p)) : ownable).Where(p => p.Kind == "data").Select(p => p.Path.Split('/')[1]).ToArray();
            if (data.Length > 0)
            {
                var iniBefore = SaveIfPresent(locations.Ini);
                var ini = new ModSettings(locations.Ini);
                foreach (var folder in data) ini.Set(folder, "Enabled", enabling ? "1" : "0");
                changes.Add(new(locations.Ini, iniBefore, Put(ini.Bytes())));
            }
            var remaining = backups.Where(b => !IgnoreCase.Equals(b.Row.ExistingKey, key)).ToList();
            if (!enabling && (removing || parked.Count > 0))
                remaining.Add(new(row, removing, parked.Select(f => new Payload(f.Key, f.Value)).ToArray()));
            var newManifest = remaining.Count == 0 ? null : Put(JsonSerializer.SerializeToUtf8Bytes(remaining, Json));
            changes.Add(new(ExistingManifest, priorManifest, newManifest));
            var title = action switch
            {
                ExistingAction.Remove => "Mod deinstallieren",
                ExistingAction.Restore => "Mod wiederherstellen",
                _ => enabling ? "Mod aktivieren" : "Mod deaktivieren"
            };
            return new(title, [.. changes.Where(c => c.Before != c.After)], retained);
        }
    }

    private static bool ClaimsFile(Component part, string file) =>
        part.Kind != "Taste" && (IgnoreCase.Equals(part.Path, file) ||
            (part.Kind is "data" or "dlc" && file.StartsWith(part.Path + "/", StringComparison.OrdinalIgnoreCase)));
}
