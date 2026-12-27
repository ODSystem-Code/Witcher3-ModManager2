using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Xml.Linq;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

internal record ReduxTransfer(string Name, string Version, string Nexus, string BackupFolder, Component[] Parts, Payload[] Files);

internal sealed partial class Engine
{
    private static IOException ReduxStop(string reason) => new(T("Redux-Übernahme abgelehnt: {0}", reason));

    // Do not change another manager's database while it may be using it.
    private void EnsureReduxClosed()
    {
        if (string.IsNullOrWhiteSpace(locations.Redux) || !Directory.Exists(locations.Redux))
            throw ReduxStop(T("Redux-Ordner nicht gefunden."));
        var names = Directory.EnumerateFiles(locations.Redux, "*.exe", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileNameWithoutExtension).OfType<string>().ToHashSet(IgnoreCase);
        names.UnionWith(["Witcher3ModManager", "Witcher3-ModManager", "Witcher3ModManagerRedux",
            "Witcher 3 Mod Manager", "ModManagerRedux"]);
        foreach (var proc in Process.GetProcesses())
        {
            using (proc)
            {
                try
                {
                    if (proc.Id != Environment.ProcessId && names.Contains(proc.ProcessName))
                        throw ReduxStop(T("Bitte Redux und seine Hilfsprogramme vollständig schließen."));
                }
                catch (InvalidOperationException) { }
            }
        }
    }

    private static Component? ReduxPart(XElement item)
    {
        if (item.Name.Namespace != XNamespace.None) return null;
        var kind = item.Name.LocalName;
        var value = item.Value.Trim();
        var path = kind switch
        {
            "data" => "mods/" + value,
            "dlc" => "dlc/" + value,
            "bin" => value,
            "menu" or "ini" => (string?)item.Attribute("path"),
            "key" => value,
            _ => null
        };
        if (string.IsNullOrWhiteSpace(path)) return null;
        var original = kind == "menu" && bool.TryParse((string?)item.Attribute("original"), out var flag) && flag;
        return new(Relative(path), kind == "key" ? "Taste" : kind, original);
    }

    private static string ReduxClaim(Component part)
    {
        var path = part.Path;
        if (part.Kind == "data" && path.StartsWith("mods/~", StringComparison.OrdinalIgnoreCase))
            path = "mods/" + path[6..];
        return path;
    }

    private static bool ReduxOverlaps(Component a, Component b)
    {
        var x = ReduxClaim(a);
        var y = ReduxClaim(b);
        return IgnoreCase.Equals(x, y) ||
            (a.Kind is "data" or "dlc" && y.StartsWith(x + "/", StringComparison.OrdinalIgnoreCase)) ||
            (b.Kind is "data" or "dlc" && x.StartsWith(y + "/", StringComparison.OrdinalIgnoreCase));
    }

    public Plan TakeOverRedux(string key)
    {
        Ready();
        EnsureReduxClosed();
        var index = SafePath(locations.Redux, "installed.xml");
        var metadata = SafePath(locations.Redux, "mod_metadata.json");
        var ini = SafePath(locations.Settings, "mods.settings");
        var indexHash = SaveIfPresent(index) ?? throw ReduxStop(T("Im Redux-Ordner fehlt installed.xml."));
        var metadataHash = SaveIfPresent(metadata);
        var iniHash = SaveIfPresent(ini);
        var manifestHash = HashFile(Manifest);
        var existingHash = HashFile(ExistingManifest);
        var doc = XDocument.Load(Blob(indexHash), LoadOptions.PreserveWhitespace);
        var root = doc.Root ?? throw ReduxStop(T("Redux-Verwaltung nicht eindeutig lesbar."));
        if (root.Name.Namespace != XNamespace.None || !root.Elements("mod").Any())
            throw ReduxStop(T("Redux-Verwaltung nicht eindeutig lesbar."));
        var entries = root.Elements("mod").ToArray();
        var selected = entries.Where(entry => IgnoreCase.Equals("redux/" + (string?)entry.Attribute("name"), key)).ToArray();
        if (selected.Length != 1 || string.IsNullOrWhiteSpace((string?)selected[0].Attribute("name")))
            throw ReduxStop(T("Redux-Eintrag fehlt oder ist nicht eindeutig."));
        var entry = selected[0];
        var name = (string)entry.Attribute("name")!;
        var backups = ExistingBackups();
        if (backups.Any(b => IgnoreCase.Equals(b.Row.ExistingKey, key) && b.ForgottenFiles is null))
            throw ReduxStop(T("Bitte zuerst den bisherigen Mod-Zustand vollständig wiederherstellen."));
        var rows = Scan().Mods;
        var matching = rows.Where(r => r.Origin == "Redux" && IgnoreCase.Equals(r.ExistingKey, key)).ToArray();
        if (matching.Length != 1 || matching[0].Removed)
            throw ReduxStop(T("Redux-Eintrag fehlt oder ist nicht eindeutig."));
        var row = matching[0];
        if (!row.Enabled || (bool.TryParse((string?)entry.Attribute("enabled"), out var enabled) && !enabled))
            throw ReduxStop(T("Bitte die Mod vor der Übernahme in Redux vollständig aktivieren."));

        var parts = new List<Component>();
        foreach (var element in entry.Elements())
        {
            var part = ReduxPart(element);
            if (part is null || !Ownable(part) ||
                (part.Kind == "menu" && (!bool.TryParse((string?)element.Attribute("original"), out var original) || original)))
                throw ReduxStop(T("Geschützter oder unbekannter Bestandteil: {0}", part?.Path ?? element.Name.LocalName));
            _ = SafePath(locations.Game, part.Path);
            if (parts.Any(p => ReduxOverlaps(p, part)))
                throw ReduxStop(T("Redux-Eintrag enthält überlappende Bestandteile: {0}", part.Path));
            parts.Add(part);
        }
        if (parts.Count == 0) throw ReduxStop(T("Keine eindeutig zugeordneten Mod-Dateien gefunden."));
        var settings = new ModSettings(ini);
        foreach (var part in parts.Where(p => p.Kind == "data"))
            if (!settings.Get(part.Path.Split('/')[1]).Enabled)
                throw ReduxStop(T("Bitte die Mod vor der Übernahme in Redux vollständig aktivieren."));

        // The raw Redux index includes even disabled entries not currently visible in the library.
        var external = entries.Where(other => other != entry)
            .SelectMany(other => other.Elements().Select(ReduxPart).OfType<Component>());
        var otherClaims = external.Concat(rows.Where(r => !IgnoreCase.Equals(r.ExistingKey, key))
                .SelectMany(r => r.Parts))
            .Concat(backups.Where(b => !IgnoreCase.Equals(b.Row.ExistingKey, key) && b.ForgottenFiles is null)
                .SelectMany(b => b.Row.Parts)).ToArray();
        foreach (var part in parts)
            if (otherClaims.Any(other => ReduxOverlaps(part, other)))
                throw ReduxStop(T("Gemeinsam genutzter oder bereits verwalteter Bestandteil: {0}", part.Path));

        var files = new List<Payload>();
        foreach (var part in parts)
        {
            var full = SafePath(locations.Game, part.Path);
            if (part.Kind is "data" or "dlc" ? !Directory.Exists(full) : !File.Exists(full))
                throw ReduxStop(T("Datei oder Ordner fehlt: {0}", part.Path));
            var found = ExistingFiles(part).ToArray();
            if (found.Length == 0) throw ReduxStop(T("Datei oder Ordner fehlt: {0}", part.Path));
            foreach (var relative in found)
            {
                if (!IgnoreCase.Equals(Target(relative, out _), relative))
                    throw ReduxStop(T("Geschützter oder unbekannter Bestandteil: {0}", relative));
                var path = SafePath(locations.Game, relative);
                var hash = SaveIfPresent(path) ?? throw ReduxStop(T("Datei oder Ordner fehlt: {0}", relative));
                files.Add(new(relative, hash));
            }
        }
        var all = Receipts();
        var claimedRoots = FolderRoots(all.SelectMany(p => p.Files)).ToHashSet(IgnoreCase);
        var claimedPaths = all.SelectMany(p => p.Files).Select(f => f.Path).ToHashSet(IgnoreCase);
        if (FolderRoots(files).Any(claimedRoots.Contains) || files.Any(file => claimedPaths.Contains(file.Path)))
            throw ReduxStop(T("Die Mod überschneidet sich mit einem bereits verwalteten Paket."));

        var id = Guid.NewGuid().ToString("N");
        var backupRelative = "redux-backups/" + id;
        var backupFolder = SafePath(state, backupRelative);
        var changes = new List<Change>();
        var guards = new List<Change>();
        void Backup(string relative, string? hash)
        {
            if (hash is not null) changes.Add(new(SafePath(state, backupRelative + "/" + relative), null, hash));
        }
        void Guard(string path, string? hash) => guards.Add(new(path, hash, hash));
        Backup("redux/installed.xml", indexHash);
        Backup("redux/mod_metadata.json", metadataHash);
        Backup("settings/mods.settings", iniHash);
        Backup("manager/packages.json", manifestHash);
        Guard(index, indexHash);
        Guard(metadata, metadataHash);
        Guard(ini, iniHash);
        Guard(Manifest, manifestHash);
        Guard(ExistingManifest, existingHash);
        foreach (var file in files)
        {
            Backup("game/" + file.Path, file.Hash);
            Guard(SafePath(locations.Game, file.Path), file.Hash);
        }

        // Preserve the rest of the Redux database, including its unrelated entries and keys.
        // Remove exactly the selected ownership record only after the backup is written.
        entry.Remove();
        using var updatedXml = new MemoryStream();
        doc.Save(updatedXml, SaveOptions.DisableFormatting);
        changes.Add(new(index, indexHash, Put(updatedXml.ToArray())));
        if (metadataHash is not null)
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(Blob(metadataHash)));
            if (json.RootElement.ValueKind != JsonValueKind.Object)
                throw ReduxStop(T("Redux-Verwaltung nicht eindeutig lesbar."));
            var properties = json.RootElement.EnumerateObject().ToArray();
            if (properties.Count(p => IgnoreCase.Equals(p.Name, name)) > 1)
                throw ReduxStop(T("Redux-Verwaltung nicht eindeutig lesbar."));
            if (properties.Any(p => IgnoreCase.Equals(p.Name, name)))
            {
                using var buffer = new MemoryStream();
                using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
                {
                    writer.WriteStartObject();
                    foreach (var property in properties.Where(p => !IgnoreCase.Equals(p.Name, name)))
                        property.WriteTo(writer);
                    writer.WriteEndObject();
                }
                changes.Add(new(metadata, metadataHash, Put(buffer.ToArray())));
            }
        }
        var nexus = row.NexusPage?.AbsoluteUri ?? "";
        var receipt = new Receipt(id, name, true, files.ToArray(), nexus, row.Version, null, row.Category, row.Author);
        changes.Add(new(Manifest, manifestHash, Put(JsonSerializer.SerializeToUtf8Bytes(all.Append(receipt).ToArray(), Json))));
        var transfer = new ReduxTransfer(name, row.Version, nexus, backupFolder, parts.ToArray(), files.ToArray());
        var plan = new Plan("Von Redux übernehmen", changes.ToArray(), Transfer: transfer, ReadGuards: guards.ToArray());
        ValidateReduxTransfer(transfer, plan.ReadGuards!);
        return plan;
    }

    private void ValidateReduxTransfer(ReduxTransfer transfer, Change[] guards)
    {
        EnsureReduxClosed();
        foreach (var guard in guards)
        {
            CheckTarget(guard.Path);
            if (Directory.Exists(guard.Path) || HashFile(guard.Path) != guard.Before)
                throw new IOException(T("Seit der Vorschau geändert: {0}", guard.Path));
        }
        // Checking only hashes is insufficient: also reject files added since the preview.
        var current = transfer.Parts.SelectMany(ExistingFiles).ToHashSet(IgnoreCase);
        if (!current.SetEquals(transfer.Files.Select(file => file.Path)))
            throw ReduxStop(T("Seit der Vorschau hat sich die Mod-Dateiliste geändert."));
    }
}
