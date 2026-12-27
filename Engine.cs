using SharpCompress.Archives.SevenZip;
using SharpCompress.Readers;
using SharpCompress.Common.Rar;
using SharpCompress.Readers.Rar;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

internal record Locations(string Game, string Settings, string Redux, string Merger)
{
    public string Exe => Path.Combine(Game, "bin", "x64_dx12", "witcher3.exe");
    public string Ini => Path.Combine(Settings, "mods.settings");

    public static Locations Detect()
    {
        var vault = @"D:\Mods\Witcher3 ModManager";
        var dirs = Directory.Exists(vault) ? Directory.GetDirectories(vault) : [];
        var redux = dirs.Where(d => File.Exists(Path.Combine(d, "installed.xml"))).OrderDescending().FirstOrDefault() ?? "";
        var merger = dirs.Select(d => Path.Combine(d, "WitcherScriptMerger.exe")).FirstOrDefault(File.Exists) ?? "";
        var game = @"F:\SteamLibrary\steamapps\common\The Witcher 3";
        return new(game, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "The Witcher 3"), redux, merger);
    }
}

internal record Component(string Path, string Kind, bool Preserve = false);
internal record ModRow(string Name, string Origin, string Category, string Version, string Author, string Nexus,
    bool Enabled, int? Priority, string[] Folders, Component[] Parts, string? Receipt = null, bool CanToggle = false,
    string? ExistingKey = null, bool CanRemove = false, bool Removed = false, string? ArchiveName = null)
{
    public string Status => T(Removed ? "Deinstalliert" : Enabled ? "Aktiv" : "Inaktiv");
    public string OriginText => NexusPage is not null ? "Nexus Mods" : T(Origin);
    [JsonIgnore]
    internal Uri? NexusPage => Uri.TryCreate(Nexus, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        (uri.Host is "www.nexusmods.com" or "nexusmods.com") &&
        Regex.IsMatch(uri.AbsolutePath, @"^/witcher3/mods/[1-9]\d*(?:/.*)?$", RegexOptions.IgnoreCase) ? uri : null;
    public string PriorityText => Priority?.ToString() ?? T("Auto");
    [JsonIgnore] public string? UpdateHint { get; set; }
    [JsonIgnore] public long? NexusModId { get; set; }
    [JsonIgnore] public string UpdateMark { get; set; } = "";
    public string VersionText => string.IsNullOrWhiteSpace(Version) ? "—" : Version;
    public string CategoryText => string.IsNullOrWhiteSpace(Category) ? "—" : T(Category);
    public string DisplayName => Receipt is null ? Name : Engine.NexusArchiveSource(Name).Name;
    public string Monogram => new(DisplayName.Where(char.IsLetterOrDigit).Take(2).Select(char.ToUpperInvariant).ToArray());
}
internal record Payload(string Path, string Hash);
internal record Receipt(string Id, string Name, bool Enabled, Payload[] Files, string? Nexus = null, string? Version = null, string? ArchiveName = null, string? Category = null, string? Author = null);
internal record Change(string Path, string? Before, string? After);
internal record PackageUpdate(string FromVersion, string ToVersion);
internal record Plan(string Title, Change[] Changes, string[]? Protected = null, string[]? Skipped = null, string[]? SavedLocalFiles = null, string? InstalledPackage = null, bool Overwrite = false, string[]? SharedFiles = null, Plan? RemoveShared = null, PackageUpdate? Update = null, string? UpdateBackupFolder = null, string? ExpectedManifest = null, RepairItem[]? RepairItems = null, ReduxTransfer? Transfer = null, Change[]? ReadGuards = null);
internal record OrderRow(string Name, int? Priority, string Origin)
{
    public string OriginText => T(Origin);
    public string PriorityText => Priority?.ToString() ?? T("Auto");
}

internal sealed class ModSettings
{
    private readonly List<string> lines;
    private readonly string newline;
    private readonly Encoding encoding;
    private static readonly Regex Header = new(@"^\s*\[([^\]]+)\]\s*$");
    private static readonly Regex Setting = new(@"^\s*(Enabled|Priority)\s*=\s*([^;#]*)(.*)$", RegexOptions.IgnoreCase);

    public ModSettings(string file)
    {
        var data = File.Exists(file) ? File.ReadAllBytes(file) : [];
        using var reader = new StreamReader(new MemoryStream(data), new UTF8Encoding(false, true), true);
        var text = reader.ReadToEnd();
        encoding = reader.CurrentEncoding;
        newline = text.Contains("\r\n") || !text.Contains('\n') ? "\r\n" : "\n";
        lines = Regex.Split(text, @"\r?\n").ToList();
    }

    private (int Start, int End) Section(string name)
    {
        var start = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            var match = Header.Match(lines[i]);
            if (!match.Success) continue;
            if (start >= 0) return (start, i);
            if (match.Groups[1].Value.Equals(name, StringComparison.OrdinalIgnoreCase)) start = i;
        }
        return (start, lines.Count);
    }

    public (bool Enabled, int? Priority) Get(string name)
    {
        var (start, end) = Section(name);
        bool enabled = true;
        int? priority = null;
        if (start < 0) return (enabled, priority);
        for (int i = start + 1; i < end; i++)
        {
            var match = Setting.Match(lines[i]);
            if (!match.Success) continue;
            if (match.Groups[1].Value.Equals("Enabled", StringComparison.OrdinalIgnoreCase))
                enabled = match.Groups[2].Value.Trim() != "0" &&
                    !match.Groups[2].Value.Trim().Equals("false", StringComparison.OrdinalIgnoreCase);
            else if (int.TryParse(match.Groups[2].Value.Trim(), out int p)) priority = p;
        }
        return (enabled, priority);
    }

    public void Set(string name, string key, string? value)
    {
        var (start, end) = Section(name);
        if (start < 0)
        {
            if (value is null) return;
            if (lines.Count > 0 && lines[^1] != "") lines.Add("");
            lines.Add($"[{name}]");
            lines.Add($"{key}={value}");
            lines.Add("");
            return;
        }
        var found = new List<int>();
        for (int i = start + 1; i < end; i++)
        {
            var match = Setting.Match(lines[i]);
            if (match.Success && match.Groups[1].Value.Equals(key, StringComparison.OrdinalIgnoreCase)) found.Add(i);
        }
        if (value is null)
        {
            foreach (var i in found.AsEnumerable().Reverse())
            {
                var comment = Setting.Match(lines[i]).Groups[3].Value;
                if (comment.Length == 0) lines.RemoveAt(i);
                else lines[i] = comment;
            }
        }
        else if (found.Count == 0) lines.Insert(start + 1, $"{key}={value}");
        else foreach (var i in found)
        {
            var comment = Setting.Match(lines[i]).Groups[3].Value;
            lines[i] = $"{key}={value}" + (comment.Length == 0 ? "" : $" {comment}");
        }
    }

    public byte[] Bytes() => [.. encoding.GetPreamble(), .. encoding.GetBytes(string.Join(newline, lines))];
}

internal sealed partial class Engine(Locations locations, string state)
{
    private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    static Engine()
    {
        // Permit common solid 7z dictionaries while keeping decompression history bounded.
        SharpCompress.Common.DictionarySizeLimits.Lzma2 = 256L << 20;
    }

    public Locations Where => locations;
    private string Manifest => Path.Combine(state, "packages.json");
    private string Journal => Path.Combine(state, "pending.json");
    private string Blobs => Path.Combine(state, "objects");

    public static string StateFor(string game)
    {
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(game).ToUpperInvariant())))[..16];
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WitcherWerkstatt", id);
    }

    private static T? Read<T>(string file) => File.Exists(file) ? JsonSerializer.Deserialize<T>(File.ReadAllBytes(file)) : default;
    private bool BelongsToCurrentInstallation(string path) =>
        File.Exists(path) && File.GetLastWriteTimeUtc(path) >= Directory.GetCreationTimeUtc(locations.Game);

    private Receipt[] Receipts() => BelongsToCurrentInstallation(Manifest)
        ? Read<Receipt[]>(Manifest) ?? []
        : [];
    private static string Relative(string path) => path.Replace('\\', '/');
    private static string? HashFile(string path)
    {
        if (!File.Exists(path)) return null;
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static string[] Pieces(string raw)
    {
        var result = Relative(raw).Split('/');
        if (result.Any(p => p.Length == 0 || p is "." or ".." || p.EndsWith('.') || p.EndsWith(' ') ||
            p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            Regex.IsMatch(p.Split('.')[0], @"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])$", RegexOptions.IgnoreCase)))
            throw new InvalidDataException(T("Ungültiger Archivpfad: {0}", raw));
        return result;
    }

    private static string SafePath(string root, string relative)
    {
        var path = Path.GetFullPath(root);
        if ((Directory.Exists(path) || File.Exists(path)) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException(T("Verknüpfter Stammordner: {0}", path));
        foreach (var piece in Pieces(relative))
        {
            path = Path.Combine(path, piece);
            try
            {
                if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                    throw new IOException(T("Verknüpfter Pfad: {0}", path));
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
        return path;
    }

    private static bool IsModFolder(string name) => name.StartsWith("mod", StringComparison.OrdinalIgnoreCase) && name.Length > 3;
    private static string[] Folders(IEnumerable<Payload> files) => files.Select(f => f.Path.Split('/'))
        .Where(p => IgnoreCase.Equals(p[0], "mods")).Select(p => p[1]).Distinct(IgnoreCase).ToArray();

    public (ModRow[] Mods, OrderRow[] Order) Scan()
    {
        if (!File.Exists(locations.Exe)) throw new IOException(T("Bitte den Witcher-3-Spielordner in den Pfaden auswählen."));
        var gameMods = Path.Combine(locations.Game, "mods");
        var folders = Directory.Exists(gameMods)
            ? Directory.GetDirectories(gameMods).Select(Path.GetFileName).OfType<string>()
                .Where(n => IsModFolder(n.TrimStart('~')) && !n.StartsWith('.')).ToArray() : [];
        var settings = new ModSettings(locations.Ini);
        var current = new HashSet<string>(folders, IgnoreCase);
        var claimed = new HashSet<string>(IgnoreCase);
        var rows = new List<ModRow>();
        var all = Receipts();
        foreach (var receipt in all)
        {
            var names = Folders(receipt.Files);
            claimed.UnionWith(names);
            var priorities = names.Select(n => settings.Get(n).Priority).Distinct().ToArray();
            var parts = receipt.Files.Select(f => new Component(f.Path, f.Path.Split('/')[0])).ToArray();
            var source = NexusArchiveSource(receipt.Name);
            rows.Add(new(receipt.Name, "Werkstatt", receipt.Category ?? "Lokales Paket", receipt.Version ?? source.Version, receipt.Author ?? "",
                receipt.Nexus ?? source.Url, receipt.Enabled,
                priorities.Length == 1 ? priorities[0] : null, names, parts, receipt.Id, true, ArchiveName: receipt.ArchiveName ?? receipt.Name));
        }

        var installed = Path.Combine(locations.Redux, "installed.xml");
        var metadata = Path.Combine(locations.Redux, "mod_metadata.json");
        using var meta = locations.Redux.Length > 0 && File.Exists(metadata) ? JsonDocument.Parse(File.ReadAllBytes(metadata)) : null;
        if (locations.Redux.Length > 0 && File.Exists(installed))
        {
            foreach (var entry in XDocument.Load(installed).Root!.Elements("mod"))
            {
                var name = (string?)entry.Attribute("name") ?? T("Unbenannt");
                var names = entry.Elements("data").Select(t => t.Value.Trim()).Where(n => IsModFolder(n.TrimStart('~')) &&
                    n.IndexOfAny(['/', '\\', ':', '[', ']', '\r', '\n']) < 0).Distinct(IgnoreCase).ToArray();
                var parts = new List<Component>();
                foreach (var part in entry.Elements())
                {
                    var path = part.Name.LocalName switch
                    {
                        "data" => $"mods/{part.Value}", "dlc" => $"dlc/{part.Value}", "bin" => part.Value,
                        "menu" or "ini" => (string?)part.Attribute("path"), "key" => part.Value, _ => null
                    };
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        var originalMenu = part.Name.LocalName == "menu" &&
                            bool.TryParse((string?)part.Attribute("original"), out var original) && original;
                        parts.Add(new(Relative(path), part.Name.LocalName == "key" ? "Taste" : part.Name.LocalName, originalMenu));
                    }
                }
                var folderPresent = names.Any(current.Contains);
                var otherPresent = parts.Any(p => IsImportedModComponent(p) && ImportedPartExists(p.Path));
                if (!folderPresent && !otherPresent) continue;
                claimed.UnionWith(names.Select(n => n.TrimStart('~')));
                var enabled = folderPresent ? names.Any(n => current.Contains(n) && !n.StartsWith('~') && settings.Get(n).Enabled)
                    : otherPresent;
                var priorities = names.Select(n => settings.Get(n).Priority).Distinct().ToArray();
                JsonElement item = default;
                meta?.RootElement.TryGetProperty(name, out item);
                string Get(string key) => item.ValueKind == JsonValueKind.Object && item.TryGetProperty(key, out var value)
                    ? value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.ToString() : "";
                var nexus = Get("mod_page_url");
                var nexusDomain = Get("nexus_game_domain");
                if (string.IsNullOrWhiteSpace(nexus) && (nexusDomain is "" or "witcher3") &&
                    long.TryParse(Get("nexus_mod_id"), out long nexusId) && nexusId > 0)
                    nexus = $"https://www.nexusmods.com/witcher3/mods/{nexusId}";
                rows.Add(new(name, "Redux", Get("category"), Get("installed_version"), Get("author"), nexus, enabled,
                    priorities.Length == 1 ? priorities[0] : null, names, parts.Distinct().ToArray(), ExistingKey: $"redux/{name}"));
            }
        }

        foreach (var folder in folders.Where(f => !claimed.Contains(f.TrimStart('~'))))
        {
            var (enabled, priority) = settings.Get(folder);
            var parts = new List<Component> { new($"mods/{folder}", "data") };
            var menu = $"bin/config/r4game/user_config_matrix/pc/{folder}.xml";
            if (!folder.StartsWith('~') && ImportedPartExists(menu)) parts.Add(new(menu, "menu"));
            rows.Add(new(folder, "Spielordner", "", "", "", "", !folder.StartsWith('~') && enabled,
                priority, [folder], [.. parts], ExistingKey: $"folder/{folder}"));
        }
        AnnotateExisting(rows);

        var order = folders.Where(n => !n.StartsWith('~') && settings.Get(n).Enabled)
            .Select(n => new OrderRow(n, settings.Get(n).Priority, "Spielordner")).ToList();
        var modio = Path.Combine(locations.Settings, "modioModsConfig.json");
        if (BelongsToCurrentInstallation(modio))
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(modio));
            if (document.RootElement.TryGetProperty("mod", out var item) && item.ValueKind == JsonValueKind.Object &&
                item.TryGetProperty("modID", out var id))
            {
                var name = $"mod.io · {id}";
                var enabled = item.TryGetProperty("isEnabled", out var status) && status.ValueKind == JsonValueKind.True;
                int? priority = item.TryGetProperty("priority", out var value) && value.TryGetInt32(out int parsed) ? parsed : null;
                rows.Add(new(name, "mod.io", "", "", "", "", enabled, priority, [], []));
                if (enabled) order.Add(new(name, priority, "mod.io"));
            }
        }
        return (rows.OrderBy(r => r.Name, IgnoreCase).ToArray(), order.OrderBy(r => r.Priority ?? int.MaxValue)
            .ThenBy(r => r.Name, IgnoreCase).ToArray());
    }

    private bool ImportedPartExists(string path, bool fileOnly = false)
    {
        try
        {
            var full = SafePath(locations.Game, path);
            return File.Exists(full) || (!fileOnly && Directory.Exists(full));
        }
        catch (IOException) { return false; }
    }

    private void Ready()
    {
        if (!File.Exists(locations.Exe)) throw new IOException(T("Der gewählte Ordner enthält keine DX12-Spielinstallation."));
        if (Process.GetProcessesByName("witcher3").Any()) throw new IOException(T("Bitte Witcher 3 vor dieser Änderung schließen."));
    }

    private string Blob(string hash) => SafePath(Blobs, hash);
    private string Put(Stream data)
    {
        Directory.CreateDirectory(Blobs);
        var temp = Path.Combine(Blobs, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                data.CopyTo(output);
                output.Flush(true);
            }
            var hash = HashFile(temp)!;
            var target = Blob(hash);
            try { File.Move(temp, target); }
            catch (IOException) when (File.Exists(target))
            {
                // A verified, freshly read copy can replenish a damaged cache object.
                if (HashFile(target) != hash) File.Move(temp,target,true);
            }
            return hash;
        }
        finally { File.Delete(temp); }
    }

    private string Put(byte[] bytes) => Put(new MemoryStream(bytes, false));
    private string? SaveIfPresent(string path)
    {
        if (Directory.Exists(path)) throw new IOException(T("Ein Ordner blockiert die Datei: {0}", path));
        if (!File.Exists(path)) return null;
        using var data = File.OpenRead(path);
        return Put(data);
    }

    private static string? Target(string raw, out string? skipReason)
    {
        var p = Pieces(raw);
        skipReason = null;
        for (int i = 0; i < p.Length - 1; i++)
        {
            var head = p[i].ToLowerInvariant();
            if (head == "mods" && p.Length > i + 2 && IsModFolder(p[i + 1]) &&
                ((IgnoreCase.Equals(p[i + 2], "content") && p.Length > i + 3) ||
                 (p.Length == i + 3 && (p[i + 2].ToLowerInvariant() is "input.settings.txt" or "version.txt" or "potp_achievements.xml" or "third-party-notices.txt" ||
                    Path.GetExtension(p[i + 2]).ToLowerInvariant() is ".md" or ".pdf"))))
                return string.Join('/', p.Skip(i));
            if (head == "dlc" && p.Length > i + 3 && IgnoreCase.Equals(p[i + 2], "content"))
                return string.Join('/', p.Skip(i));
            if (head == "bin" && p.Length > i + 2)
            {
                var section = p[i + 1].ToLowerInvariant();
                var leaf = p[^1].ToLowerInvariant();
                if (section == "x64_dx12" && leaf is not ("witcher3.exe" or "dx12filelist.txt") &&
                    new[] { ".dll", ".asi", ".addon64", ".ini", ".json", ".txt", ".hlsl", ".cso", ".dxbc", ".dxil", ".bin", ".toml", ".yaml", ".yml", ".fx", ".fxh", ".png", ".dds" }
                        .Contains(Path.GetExtension(leaf)))
                    return string.Join('/', p.Skip(i));
                // Mods may bundle fonts and documentation in their own DX12 subdirectory.
                if (section == "x64_dx12" && p.Length > i + 3 && Path.GetExtension(leaf) is ".ttf" or ".md")
                    return string.Join('/', p.Skip(i));
                if (section == "config" && p.Length > i + 3 && leaf is not ("dx12filelist.txt" or "dx11filelist.txt") &&
                    Path.GetExtension(leaf) is ".xml" or ".ini")
                    return string.Join('/', p.Skip(i));
                skipReason = T("Dieses bin-Ziel wird nicht automatisch installiert: {0}", raw);
                return null;
            }
            if (IsModFolder(p[i]) && p.Length > i + 2 && IgnoreCase.Equals(p[i + 1], "content"))
                return "mods/" + string.Join('/', p.Skip(i));
            if (IsModFolder(p[i]) && p.Length == i + 2 && p[i + 1].ToLowerInvariant() is "input.settings.txt" or "version.txt")
                return "mods/" + string.Join('/', p.Skip(i));
        }
        if (p.Length <= 2 && p[^1].Equals("LICENSE", StringComparison.OrdinalIgnoreCase))
            return null;
        if (Path.GetExtension(raw).ToLowerInvariant() is ".txt" or ".md" or ".pdf" && p.Length <= 2 &&
            !Regex.IsMatch(p[^1], @"input\.settings|user\.settings|filelist", RegexOptions.IgnoreCase))
            return null;
        if (Path.GetExtension(raw).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" && p.Length <= 2)
            return null;
        skipReason = T("Archivlayout nicht eindeutig unterstützt: {0}", raw);
        return null;
    }

    private static bool ZipLink(ZipArchiveEntry entry) =>
        (entry.ExternalAttributes >> 16 & 0xF000) == 0xA000 ||
        (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0;

    internal static (ZipArchiveEntry Entry, string Destination)[] MapArchive(ZipArchive archive) =>
        [.. MapEntries(archive.Entries.Select(entry => (entry, entry.FullName, ZipLink(entry), entry.Name.Length == 0)))];

    private static IEnumerable<(TEntry Entry, string Destination)> MapEntries<TEntry>(
        IEnumerable<(TEntry Entry, string Path, bool IsLink, bool IsDirectory)> entries,
        List<string>? skipped = null, List<string>? unsupported = null)
    {
        var destinations = new HashSet<string>(IgnoreCase);
        foreach (var (entry, path, isLink, isDirectory) in entries)
        {
            if (isLink) throw new InvalidDataException(T("Archiv enthält eine Verknüpfung: {0}", path));
            if (isDirectory) continue;
            var destination = Target(path, out var skipReason);
            if (destination is null)
            {
                skipped?.Add(skipReason ?? T("Begleitdatei: {0}", path));
                if (skipReason is not null) unsupported?.Add(skipReason);
                continue;
            }
            if (!destinations.Add(destination)) throw new InvalidDataException(T("Doppeltes Ziel im Archiv: {0}", destination));
            yield return (entry, destination);
        }
        if (destinations.Count == 0 && skipped is null)
            throw new InvalidDataException(T("Im Archiv wurden keine installierbaren Dateien gefunden."));
        foreach (var path in destinations)
            for (int end = path.LastIndexOf('/'); end > 0; end = path.LastIndexOf('/', end - 1))
                if (destinations.Contains(path[..end])) throw new InvalidDataException(T("Datei blockiert einen Ordner im Archiv: {0}", path[..end]));
    }

    internal static bool IsModArchive(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".zip" or ".rar" or ".7z";

    private static IEnumerable<(Func<Stream> Entry, string Path, bool IsLink, bool IsDirectory)> ArchiveEntries(string path)
    {
        var extension = Path.GetExtension(path);
        if (extension.Equals(".rar", StringComparison.OrdinalIgnoreCase))
        {
            using var input = File.OpenRead(path);
            using var reader = RarReader.OpenReader(input);
            foreach (var entry in ReadEntries(reader)) yield return entry;
            yield break;
        }
        if (extension.Equals(".7z", StringComparison.OrdinalIgnoreCase))
        {
            using var input = File.OpenRead(path);
            using var sevenZip = SevenZipArchive.OpenArchive(input);
            using var reader = sevenZip.ExtractAllEntries();
            foreach (var entry in ReadEntries(reader)) yield return entry;
            yield break;
        }

        using var archive = ZipFile.OpenRead(path);
        foreach (var entry in archive.Entries)
            yield return (entry.Open, entry.FullName, ZipLink(entry), entry.Name.Length == 0);
    }

    private static IEnumerable<(Func<Stream> Entry, string Path, bool IsLink, bool IsDirectory)> ReadEntries(IReader reader)
    {
        // Stream entries in archive order for solid RAR and 7z archives.
        while (reader.MoveToNextEntry())
        {
            var entry = reader.Entry;
            var name = entry.Key ?? throw new InvalidDataException(T("Archiv enthält einen Eintrag ohne Namen."));
            if (entry.IsEncrypted) throw new InvalidDataException(T("Das Archiv ist passwortgeschützt."));
            var attrs = entry.Attrib.GetValueOrDefault();
            var isLink = entry is RarEntry { IsRedir: true } || entry.LinkTarget is not null ||
                (attrs & 0xF000) == 0xA000 || (attrs >> 16 & 0xF000) == 0xA000 ||
                (attrs & (int)FileAttributes.ReparsePoint) != 0;
            yield return (() => reader.OpenEntryStream(), name, isLink, entry.IsDirectory);
        }
    }

    public Plan ImportArchive(string path, string? update = null, IReadOnlyDictionary<string,string>? assigned = null)
    {
        Ready();
        var initialManifest = HashFile(Manifest);
        var all = Receipts();
        var old = update is null ? null : all.Single(r => r.Id == update);
        if (!IsModArchive(path)) throw new InvalidDataException(T("Wähle ein ZIP-, RAR- oder 7z-Archiv."));
        var skipped = new List<string>();
        var unsupported = new List<string>();
        var files = new List<Payload>();
        foreach (var (open, destination) in MapEntries(ArchiveEntries(path), skipped, unsupported))
        {
            _ = SafePath(locations.Game, destination);
            using var stream = open();
            files.Add(new(destination, Put(stream)));
        }
        if (files.Count == 0)
            return new Plan("Im Archiv wurden keine installierbaren Dateien gefunden.", [], Skipped: [.. skipped]);

        var paths = files.Select(file => file.Path).ToHashSet(IgnoreCase);
        var roots = FolderRoots(files).ToHashSet(IgnoreCase);
        if (update is null)
        {
            var matches = all.Where(package =>
            {
                var packageRoots = FolderRoots(package.Files).ToArray();
                return roots.Overlaps(packageRoots) ||
                    (roots.Count == 0 && packageRoots.Length == 0 && paths.SetEquals(package.Files.Select(file => file.Path)));
            }).ToArray();
            if (matches.Length > 1)
                return new Plan("Mehrere installierte Pakete passen zum Archiv.", [], Skipped: [],
                    InstalledPackage: string.Join(Environment.NewLine, matches.Select(package => package.Name)));
            old = matches.SingleOrDefault();
            if (old is not null && !roots.IsSupersetOf(FolderRoots(old.Files)))
                return new Plan("Das Archiv passt nur zu einem Teil des installierten Pakets.", [],
                    Skipped: [.. skipped], InstalledPackage: old.Name);
        }

        if (old is not null)
        {
            if (CheckUpdate(old,path,roots,paths,assigned) is Plan rejected) return rejected;
            if (old.Enabled)
            {
                var filesCheck = FileCheck(old.Id);
                if (filesCheck.Warning)
                {
                    if (filesCheck.Restore is Plan recovery)
                        return recovery with { InstalledPackage = MainWindow.L("Zuerst werden nur fehlende Dateien repariert. Für ein Versionsupdate öffne das Archiv danach erneut.","Only missing files will be restored. Reopen the archive afterwards to update.","先恢复缺失文件，之后请重新打开压缩包以更新。") + Environment.NewLine + string.Join(Environment.NewLine,filesCheck.Notes) };
                    return new Plan(filesCheck.Title, [], Skipped: [], InstalledPackage: string.Join(Environment.NewLine,filesCheck.Notes));
                }
            }
            var previous = old.Files.ToDictionary(file => file.Path, file => file.Hash, IgnoreCase);
            if (previous.Count == files.Count && files.All(file => previous.GetValueOrDefault(file.Path) == file.Hash))
                return new Plan("Diese Mod ist bereits installiert.", [], Skipped: [.. skipped], InstalledPackage: old.Name);
            if (unsupported.Count > 0)
                return new Plan("Update enthält nicht unterstützte Dateien", [], Skipped: [.. skipped], InstalledPackage: old.Name);
        }
        else
        {
            var existing = roots.Concat(paths)
                .Where(relative =>
                {
                    var full = SafePath(locations.Game, relative);
                    return File.Exists(full) || Directory.Exists(full);
                }).OrderBy(relative => relative.Length).ToArray();
            if (existing.Length > 0)
            {
                var existingRoots = existing.Where(roots.Contains).ToArray();
                var visible = existing.Where(relative => !existingRoots.Any(root =>
                    relative.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase)));
                return new Plan("Dateien dieser Mod sind bereits vorhanden.", [], Skipped: [.. skipped],
                    InstalledPackage: string.Join(Environment.NewLine, visible));
            }
        }

        var id = old?.Id ?? Guid.NewGuid().ToString("N");
        var archiveName = Path.GetFileNameWithoutExtension(path);
        var source = NexusArchiveSource(archiveName);
        var oldUrl = old is null ? "" : old.Nexus ?? NexusArchiveSource(old.Name).Url;
        var newReceipt = new Receipt(id, old?.Name ?? archiveName, old?.Enabled ?? true, [.. files],
            source.Url.Length > 0 ? source.Url : oldUrl, source.Version, Path.GetFileName(path), old?.Category, old?.Author);
        return Package(all, initialManifest, old, newReceipt, old is null ? "Paket installieren" : "Paket aktualisieren",
            backUpUpdateEdits: old?.Enabled == true)
            with
            {
                Skipped = [.. skipped],
                InstalledPackage = old is null ? null : NexusArchiveSource(old.Name).Name,
                Overwrite = old is not null,
                Update = old is null ? null : new(old.Version ?? NexusArchiveSource(old.Name).Version, source.Version)
            };
    }

    internal static (string Name, string Url, string Version) NexusArchiveSource(string name)
    {
        var match = Regex.Match(name,
            @"\s(?<id>[1-9]\d*)\s+(?<version>\S+)\s+20\d{2}-\d{2}-\d{2}T[\d-]+Z\s+[A-Za-z0-9]+$");
        if (!match.Success)
            match = Regex.Match(name, @"-(?<id>[1-9]\d*)-(?<version>[^-]+(?:-[^-]+)*)-[1-9]\d{9}$");
        return match.Success && match.Index > 0
            ? (name[..match.Index].TrimEnd(), $"https://www.nexusmods.com/witcher3/mods/{match.Groups["id"].Value}",
                match.Groups["version"].Value)
            : (name, "", "");
    }

    public Plan ChangePackage(string id, bool remove)
    {
        Ready();
        var before = HashFile(Manifest);
        var packages = Receipts();
        var old = packages.Single(r => r.Id == id);
        if (!remove)
            return Package(packages, before, old, old with { Enabled = !old.Enabled },
                old.Enabled ? "Paket deaktivieren" : "Paket aktivieren", saveLocalEdits: old.Enabled);

        var roots = FolderRoots(old.Files).ToHashSet(IgnoreCase);
        var otherParts = Scan().Mods.Where(row => row.Receipt != id && !row.Removed &&
            !(row.Origin == "Redux" && old.Name.StartsWith(row.Name, StringComparison.OrdinalIgnoreCase) &&
              row.Parts.Any(p => roots.Contains(p.Path))))
            .SelectMany(row => row.Parts).ToArray();
        var present = old.Files.Where(file => ImportedPartExists(file.Path, fileOnly: true)).ToArray();
        var protectedPaths = present.Where(file => otherParts.Any(p => p.Preserve && ClaimsFile(p, file.Path)))
            .Select(file => file.Path).ToHashSet(IgnoreCase);
        var shared = present.Where(file => old.Enabled && !protectedPaths.Contains(file.Path) &&
            otherParts.Any(p => ClaimsFile(p, file.Path))).Select(file => file.Path).ToArray();

        var tracked = old.Files.Select(file => file.Path).ToHashSet(IgnoreCase);
        var unmanaged = roots.SelectMany(path => ExistingFiles(new(path, path.Split('/')[0] == "mods" ? "data" : "dlc")))
            .Where(file => !tracked.Contains(file));
        var retained = protectedPaths.Concat(unmanaged).Distinct(IgnoreCase).ToArray();
        if (!old.Enabled) protectedPaths.UnionWith(present.Select(file => file.Path));
        var keep = Package(packages, before, old, null, "Paket entfernen",
            keepPaths: protectedPaths.Concat(shared).ToHashSet(IgnoreCase)) with { Protected = [.. retained.Concat(protectedPaths).Distinct(IgnoreCase)] };
        return shared.Length == 0 ? keep : keep with
        {
            SharedFiles = shared,
            RemoveShared = Package(packages, before, old, null, "Paket entfernen", keepPaths: protectedPaths) with { Protected = retained }
        };
    }

    private void ValidateOwnership(Receipt[] others, Receipt? old, Payload[] latest)
    {
        var occupied = others.SelectMany(r => r.Files).Select(f => f.Path).ToHashSet(IgnoreCase);
        var occupiedRoots = others.SelectMany(r => FolderRoots(r.Files))
            .Concat(Directory.Exists(Path.Combine(locations.Game, "mods"))
                ? Directory.GetDirectories(Path.Combine(locations.Game, "mods"))
                    .Select(n => "mods/" + Path.GetFileName(n)) : [])
            .Concat(Directory.Exists(Path.Combine(locations.Game, "dlc"))
                ? Directory.GetDirectories(Path.Combine(locations.Game, "dlc"))
                    .Select(n => "dlc/" + Path.GetFileName(n)) : []).ToHashSet(IgnoreCase);
        var retained = FolderRoots(old?.Files ?? []).ToHashSet(IgnoreCase);
        foreach (var root in FolderRoots(latest))
            if (!retained.Contains(root) && occupiedRoots.Contains(root))
                throw new IOException(T("Ordner bereits vorhanden oder reserviert: {0}", root));
        foreach (var file in latest)
            if (occupied.Contains(file.Path)) throw new IOException(T("Datei gehört zu einem anderen Werkstatt-Paket: {0}", file.Path));
    }

    private Plan Package(Receipt[] all, string? manifestHash, Receipt? old, Receipt? next, string title, bool saveLocalEdits = false, HashSet<string>? keepPaths = null, bool backUpUpdateEdits = false)
    {
        var others = all.Where(r => r.Id != old?.Id).ToArray();
        var latest = next?.Files ?? [];
        ValidateOwnership(others, old, latest);
        var before = (old?.Files ?? []).ToDictionary(f => f.Path, f => old!.Enabled ? f.Hash : null, IgnoreCase);
        var after = latest.ToDictionary(f => f.Path, f => next!.Enabled ? f.Hash : null, IgnoreCase);
        var changes = new List<Change>();
        var localEdits = new Dictionary<string, string>(IgnoreCase);
        var backedUp = new List<string>();
        string? backupRelative = null;
        foreach (var path in before.Keys.Union(after.Keys, IgnoreCase))
        {
            if (keepPaths?.Contains(path) == true) continue;
            var full = SafePath(locations.Game, path);
            var was = before.GetValueOrDefault(path);
            var now = after.GetValueOrDefault(path);
            var actual = HashFile(full);
            if ((saveLocalEdits || backUpUpdateEdits) && was is not null && actual is not null && actual != was)
            {
                var current = SaveIfPresent(full) ??
                    throw new IOException(T("Seit der Vorschau geändert: {0}", path));
                if (current != actual)
                    throw new IOException(T("Seit der Vorschau geändert: {0}", path));
                if (saveLocalEdits || now == was)
                {
                    localEdits.Add(path, current);
                    if (backUpUpdateEdits) now = current;
                }
                else if (now != current)
                {
                    backupRelative ??= "update-backups/" + Guid.NewGuid().ToString("N");
                    var backupFile = SafePath(state, $"{backupRelative}/{path}");
                    changes.Add(new(backupFile, null, current));
                    backedUp.Add(path);
                }
                was = current;
            }
            if (keepPaths is not null && actual is null && !Directory.Exists(full)) continue;
            if (actual != was || Directory.Exists(full))
                throw new IOException(T("Dateikonflikt bei {0}. Die Datei ist fremd oder wurde seit dem Import geändert.", path));
            if (was != now) changes.Add(new(full, was, now));
        }
        // Managed mod folders use mods.settings so an empty directory never appears active.
        var iniBefore = SaveIfPresent(locations.Ini);
        var settings = new ModSettings(locations.Ini);
        var oldFolders = Folders(old?.Files ?? []);
        var newFolders = Folders(latest);
        foreach (var folder in oldFolders.Union(newFolders, IgnoreCase))
            settings.Set(folder, "Enabled", next is not null && next.Enabled && newFolders.Contains(folder, IgnoreCase) ? "1" : "0");
        if (oldFolders.Length > 0 || newFolders.Length > 0)
            changes.Add(new(locations.Ini, iniBefore, Put(settings.Bytes())));
        if (next is not null && localEdits.Count > 0)
            next = next with { Files = [.. latest.Select(file => localEdits.TryGetValue(file.Path, out var hash)
                ? file with { Hash = hash } : file)] };
        var result = next is null ? others : [.. others, next];
        changes.Add(new(Manifest, manifestHash, Put(JsonSerializer.SerializeToUtf8Bytes(result, Json))));
        return new(title, [.. changes.Where(c => c.Before != c.After)],
            SavedLocalFiles: backUpUpdateEdits ? [.. backedUp] : [.. localEdits.Keys],
            UpdateBackupFolder: backupRelative is null ? null : SafePath(state, backupRelative));
    }

    private static IEnumerable<string> FolderRoots(IEnumerable<Payload> paths) => paths.Select(f => f.Path.Split('/'))
        .Where(p => p.Length > 1 && (IgnoreCase.Equals(p[0], "mods") || IgnoreCase.Equals(p[0], "dlc")))
        .Select(p => $"{p[0].ToLowerInvariant()}/{p[1]}").Distinct(IgnoreCase);

    public Plan ChangeSettings(string[] folders, string key, string? value)
    {
        Ready();
        if (folders.Length == 0) throw new InvalidOperationException(T("Dieses Paket hat keine Mod-Ordner für mods.settings."));
        var before = SaveIfPresent(locations.Ini);
        var ini = new ModSettings(locations.Ini);
        foreach (var folder in folders)
        {
            if (!IsModFolder(folder) || folder.IndexOfAny(['[', ']', '/', '\\', '\r', '\n']) >= 0)
                throw new InvalidDataException(T("Ungültiger Mod-Ordner: {0}", folder));
            ini.Set(folder, key, value);
        }
        return new(key == "Priority" ? "Priorität ändern" : "Mod-Status ändern", [new(locations.Ini, before, Put(ini.Bytes()))]);
    }

    private void Write(string path, string? hash, bool replace = true)
    {
        if (hash is null) { File.Delete(path); return; }
        var source = Blob(hash);
        if (HashFile(source) != hash) throw new IOException(T("Sicherung fehlt oder ist beschädigt: {0}", hash));
        AtomicCopy(source, path, replace);
    }

    private static void AtomicCopy(string source, string destination, bool replace = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var from = File.OpenRead(source))
            using (var to = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                from.CopyTo(to);
                to.Flush(true);
            }
            File.Move(temp, destination, replace);
        }
        finally { File.Delete(temp); }
    }

    private FileStream Lock()
    {
        Directory.CreateDirectory(state);
        return new FileStream(Path.Combine(state, "operation.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    public void Recover()
    {
        if (!BelongsToCurrentInstallation(Journal)) return;
        Ready();
        using var gate = Lock();
        if (Read<Change[]>(Journal) is { } pending) Rollback(pending);
    }

    private void CheckTarget(string path)
    {
        if (IgnoreCase.Equals(path, locations.Ini))
        {
            _ = SafePath(locations.Settings, "mods.settings");
            return;
        }
        if (IgnoreCase.Equals(path, Session)) return;
        if (IgnoreCase.Equals(path, Manifest))
        {
            _ = SafePath(state, "packages.json");
            return;
        }
        if (IgnoreCase.Equals(path, ExistingManifest))
        {
            _ = SafePath(state, "existing.json");
            return;
        }
        // Only the two exact Redux data files may be changed by a transfer or its recovery.
        if (locations.Redux.Length > 0 && new[] { "installed.xml", "mod_metadata.json" }
            .Any(name => IgnoreCase.Equals(Path.GetFullPath(Path.Combine(locations.Redux, name)), path)))
        {
            _ = SafePath(locations.Redux, Path.GetFileName(path));
            return;
        }
        var statePath = Relative(Path.GetRelativePath(state, path));
        var backupParts = statePath.Split('/');
        if (backupParts.Length >= 4 && (IgnoreCase.Equals(backupParts[0], "update-backups") || IgnoreCase.Equals(backupParts[0], "redux-backups")) &&
            Guid.TryParseExact(backupParts[1], "N", out _) &&
            IgnoreCase.Equals(SafePath(state, statePath), path)) return;
        var relative = Path.GetRelativePath(locations.Game, path);
        if (!IgnoreCase.Equals(SafePath(locations.Game, relative), path)) throw new IOException(T("Ungültiges Änderungsziel: {0}", path));
    }

    private void Rollback(Change[] changes)
    {
        foreach (var change in changes)
        {
            CheckTarget(change.Path);
            var now = HashFile(change.Path);
            if (now != change.Before && now != change.After)
                throw new IOException(T("Wiederherstellung angehalten: {0} wurde extern geändert.", change.Path));
        }
        foreach (var change in changes.Reverse())
            if (HashFile(change.Path) != change.Before) Write(change.Path, change.Before);
        File.Delete(Journal);
        Prune(changes);
    }

    // Only directories made empty by known package files are eligible.
    private void Prune(IEnumerable<Change> changes)
    {
        foreach (var item in changes.Where(c => !File.Exists(c.Path)))
        {
            var relative = Relative(Path.GetRelativePath(locations.Game, item.Path));
            if (!relative.StartsWith("mods/", StringComparison.OrdinalIgnoreCase) &&
                !relative.StartsWith("dlc/", StringComparison.OrdinalIgnoreCase)) continue;
            var dir = Path.GetDirectoryName(item.Path);
            while (dir is not null && Relative(Path.GetRelativePath(locations.Game, dir)).Contains('/'))
            {
                try { Directory.Delete(dir); }
                catch (IOException) { break; }
                catch (UnauthorizedAccessException) { break; }
                dir = Path.GetDirectoryName(dir);
            }
        }
    }

    public void Apply(Plan plan)
    {
        Ready();
        using var gate = Lock();
        if (Hunting) throw new IOException("Hexersinne · Bitte zuerst die Diagnose beenden.");
        if (plan.RepairItems is { Length: > 0 } items)
            TrackRepair(items,()=>ApplyLocked(plan));
        else ApplyLocked(plan);
    }

    private void ApplyLocked(Plan plan)
    {
        if (plan.ExpectedManifest != null && HashFile(Manifest) != plan.ExpectedManifest)
            throw new IOException(T("Seit der Vorschau geändert: {0}",Manifest));
        if (BelongsToCurrentInstallation(Journal)) throw new IOException(T("Eine frühere Änderung muss zuerst wiederhergestellt werden."));
        if (plan.Transfer is { } transfer)
            ValidateReduxTransfer(transfer, plan.ReadGuards ?? []);
        foreach (var change in plan.Changes)
        {
            CheckTarget(change.Path);
            if (HashFile(change.Path) != change.Before || Directory.Exists(change.Path))
                throw new IOException(T("Seit der Vorschau geändert: {0}", change.Path));
        }
        AtomicCopy(Blob(Put(JsonSerializer.SerializeToUtf8Bytes(plan.Changes, Json))), Journal);
        try
        {
            var transferValidated = false;
            foreach (var change in plan.Changes)
            {
                if (plan.Transfer is { } pendingTransfer && !transferValidated &&
                    !change.Path.StartsWith(pendingTransfer.BackupFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    ValidateReduxTransfer(pendingTransfer, plan.ReadGuards ?? []);
                    transferValidated = true;
                }
                if (change.Before != null && HashFile(change.Path) != change.Before)
                    throw new IOException(T("Seit der Vorschau geändert: {0}", change.Path));
                Write(change.Path, change.After, change.Before != null);
            }
            File.Delete(Journal);
        }
        catch
        {
            Rollback(plan.Changes);
            throw;
        }
        Prune(plan.Changes);
    }
}
