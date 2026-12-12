using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace WitcherWerkstatt;

internal record HuntMod(string Name, string[] Folders, DateTime Changed);
internal record HuntStep(int[] Active, bool Failed);
internal record Hunt(string Ini, string? Original, string? Expected, string Backup, HuntMod[] Mods,
    int[] Pool, int[] Active, HuntStep[] History, bool Paused = false, bool Done = false, bool Outside = false)
{
    // First establish whether the fault survives without any selected candidates.
    // Then try removing progressively smaller chunks, keeping a reproducing subset.
    public Hunt Answer(bool failed)
    {
        if (Done || Paused) throw new InvalidOperationException();
        HuntStep[] log = [.. History, new(Active, failed)];
        var next = this with { History = log };
        if (failed && Active.Length == 0) return next with { Done = true, Outside = true };
        int[] pool = failed ? Active : Pool;
        next = next with { Pool = pool };
        for (int n = 2; pool.Length > 1; n = Math.Min(pool.Length, n * 2))
        {
            for (int i = n - 1; i >= 0; i--)
            {
                int start = pool.Length * i / n, end = pool.Length * (i + 1) / n;
                int[] trial = [..pool[..start], ..pool[end..]];
                if (!log.Any(h => h.Active.SequenceEqual(trial))) return next with { Active = trial };
            }
            if (n == pool.Length) break;
        }
        return next with { Done = true, Active = pool };
    }
}

internal sealed partial class Engine
{
    private string Session => SafePath(state, "hunt.json");
    internal bool Hunting => File.Exists(Session);
    internal Hunt? CurrentHunt() => Read<Hunt>(Session);
    internal string HuntRoot => SafePath(state, "Hexersinne");

    internal HuntMod[] Candidates()
    {
        var (rows, order) = Scan();
        var active = order.Where(r => r.Origin == "Spielordner").Select(r => r.Name).ToHashSet(IgnoreCase);
        var groups = new List<HuntMod>();
        foreach (var m in rows.Where(m => m.Enabled && !m.Removed))
        {
            var names = m.Folders.Where(active.Contains).Distinct(IgnoreCase).ToArray();
            if (names.Length == 0 || names.Any(f => f.Contains("MergedFiles", StringComparison.OrdinalIgnoreCase)
                || f.IndexOfAny(['[',']','\r','\n']) >= 0)) continue;
            var date = names.Max(f => {
                var path = SafePath(locations.Game, "mods/" + f);
                return new[] { Directory.GetCreationTimeUtc(path), Directory.GetLastWriteTimeUtc(path) }.Max();
            });
            var related = groups.Where(g => g.Folders.Intersect(names, IgnoreCase).Any()).ToArray();
            foreach (var old in related) groups.Remove(old);
            groups.Add(new(string.Join(" + ", related.Select(g => g.Name).Append(m.DisplayName)),
                names.Concat(related.SelectMany(g => g.Folders)).Distinct(IgnoreCase).ToArray(), date));
        }
        return groups.OrderByDescending(g => g.Changed).ToArray();
    }

    private string BackupHunt()
    {
        var folder = SafePath(HuntRoot, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        if (File.Exists(locations.Ini)) File.Copy(locations.Ini, Path.Combine(folder,"mods.settings"));
        var saves = SafePath(locations.Settings, "gamesaves");
        if (Path.GetRelativePath(saves, folder).Split(Path.DirectorySeparatorChar)[0] != ".." &&
            !Path.IsPathRooted(Path.GetRelativePath(saves,folder))) throw new IOException("Sicherung im Spielstandordner nicht möglich.");
        if (Directory.Exists(saves))
        {
            using var zip = ZipFile.Open(Path.Combine(folder,"gamesaves.zip"), ZipArchiveMode.Create);
            void CopySaves(string dir)
            {
                foreach (var path in Directory.EnumerateFileSystemEntries(dir))
                {
                    var relative = Path.GetRelativePath(saves, path);
                    _ = SafePath(saves, relative);
                    if (Directory.Exists(path)) CopySaves(path);
                    else zip.CreateEntryFromFile(path, Relative(relative), CompressionLevel.NoCompression);
                }
            }
            CopySaves(saves);
        }
        return folder;
    }

    internal Hunt StartHunt(HuntMod[] selected)
    {
        Ready();
        using var gate = Lock();
        if (Hunting || selected.Length == 0) throw new IOException("Hexersinne · Auswahl prüfen.");
        CheckTarget(locations.Ini);
        var original = SaveIfPresent(locations.Ini);
        var valid = Candidates().SelectMany(m => m.Folders).ToHashSet(IgnoreCase);
        if (selected.SelectMany(m => m.Folders).Any(f => !valid.Remove(f))) throw new IOException("Mod-Liste geändert.");
        var backup = BackupHunt();
        if (HashFile(Path.Combine(backup,"mods.settings")) != original) throw new IOException("mods.settings geändert.");
        var hunt = new Hunt(locations.Ini, original, original, backup, selected,
            Enumerable.Range(0,selected.Length).ToArray(), [], []);
        return WriteHunt(hunt, null);
    }

    internal Hunt? Advance(Hunt old, string action, string? approvedExternal = null)
    {
        Ready();
        using var gate = Lock();
        var prior = SaveIfPresent(Session);
        if (prior == null || JsonSerializer.Serialize(CurrentHunt()) != JsonSerializer.Serialize(old) ||
            !IgnoreCase.Equals(old.Ini, locations.Ini)) throw new IOException("Hexersinne · Sitzung geändert.");
        // A paused or finished session has already restored the original settings.
        if (action == "end" && (old.Paused || old.Done))
        {
            ApplyLocked(new("Hexersinne",[new(Session,prior,null)]));
            return null;
        }
        if (action == "end" && old.Expected != HashFile(locations.Ini))
        {
            // Explicit restore after an external edit: keep the external version separately.
            var now = SaveIfPresent(locations.Ini);
            if (approvedExternal != (now ?? "-"))
                throw new IOException("mods.settings wurde extern geändert. Bitte erneut prüfen.");
            if (now != null) File.Copy(Blob(now), Path.Combine(HuntRoot, "extern-" + Guid.NewGuid().ToString("N") + ".settings"));
            old = old with { Expected = now };
        }
        if (action == "end")
        {
            ApplyLocked(new("Hexersinne", [new(locations.Ini, old.Expected, old.Original),new(Session,prior,null)]));
            return null;
        }
        if (action == "back" && old.History.Length > 0)
        {
            var previous = old with { Pool = Enumerable.Range(0, old.Mods.Length).ToArray(),
                Active = [], History = [], Done = false, Outside = false, Paused = false };
            foreach (var answer in old.History.SkipLast(1)) previous = previous.Answer(answer.Failed);
            return WriteHunt(previous, prior);
        }
        return WriteHunt(action switch {
            "pause" => old with { Paused = true },
            "resume" => old with { Paused = false },
            "yes" => old.Answer(true),
            "no" => old.Answer(false),
            _ => throw new InvalidOperationException()
        }, prior);
    }

    internal string? ExternalSettings(Hunt h)
    {
        var hash=HashFile(locations.Ini);
        return hash==h.Expected ? null : hash??"-";
    }
    internal bool HuntChanged(Hunt h) => ExternalSettings(h)!=null;

    private Hunt WriteHunt(Hunt h, string? prior)
    {
        if (HuntChanged(h)) throw new IOException("mods.settings wurde extern geändert. Bitte „Wiederherstellen“ wählen.");
        string? target = h.Original;
        if (!h.Paused && !h.Done)
        {
            var ini = new ModSettings(h.Original == null ? Path.Combine(state, Guid.NewGuid().ToString("N")) : Blob(h.Original));
            for (int i=0; i<h.Mods.Length; i++)
                if (!h.Active.Contains(i))
                    foreach (var f in h.Mods[i].Folders)
                    {
                        if (!IsModFolder(f) || f.IndexOfAny(['[',']','/','\\','\r','\n']) >= 0) throw new InvalidDataException(f);
                        ini.Set(f,"Enabled","0");
                    }
            target = Put(ini.Bytes());
        }
        var result = h with { Expected = target };
        ApplyLocked(new("Hexersinne", [new(locations.Ini,h.Expected,target),new(Session,prior,Put(JsonSerializer.SerializeToUtf8Bytes(result,Json)))]));
        return result;
    }
}
