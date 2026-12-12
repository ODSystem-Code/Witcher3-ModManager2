using System.IO;
using System.Text.RegularExpressions;
using static WitcherWerkstatt.MainWindow;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

internal sealed partial class Engine
{
    private static string? SourceId(string? url) =>
        Uri.TryCreate(url,UriKind.Absolute,out var page) &&
        Regex.Match(page.AbsolutePath,@"^/witcher3/mods/([1-9][0-9]*)(?:/|$)",RegexOptions.IgnoreCase) is { Success:true } match
            ? match.Groups[1].Value : null;

    private static Plan? CheckUpdate(Receipt old, string path, HashSet<string> roots,
        HashSet<string> paths, IReadOnlyDictionary<string,string>? assigned)
    {
        var incoming=SourceId(NexusArchiveSource(Path.GetFileNameWithoutExtension(path)).Url);
        var installed=assigned?.GetValueOrDefault(old.Id) ?? SourceId(old.Nexus) ?? SourceId(NexusArchiveSource(old.Name).Url);
        Plan Stop(string reason) => new(L("Update abgelehnt","Update blocked","更新已阻止"),[],Skipped:[],
            InstalledPackage:reason+Environment.NewLine+Environment.NewLine+old.Name+" → "+Path.GetFileName(path));
        if(installed!=null && incoming!=null && installed!=incoming)
            return Stop(L("Abweichende Nexus-ID","Nexus ID mismatch","Nexus ID 不匹配")+$"  {installed} → {incoming}");
        var prior=FolderRoots(old.Files).ToHashSet(IgnoreCase);
        // Packages containing only individual files have no mod/DLC root to compare.
        if(prior.Count==0 ? !paths.SetEquals(old.Files.Select(f=>f.Path)) : !roots.IsSupersetOf(prior))
            return Stop(L("Die bisherigen Mod- oder DLC-Ordner bzw. Einzeldateien fehlen im Archiv.",
                "The archive does not cover the original mod or DLC folders or standalone files.",
                "压缩包不包含原有模组、DLC 目录或独立文件。"));
        return null;
    }

    private Finding FileCheck(string? only=null)
    {
        string title=L("Dateivollständigkeit","File completeness","文件完整性");
        var before=HashFile(Manifest);
        var notes=new List<string>();
        var restore=new List<Change>();
        var reportItems=new List<RepairItem>();
        int total=0, missing=0;
        var available=new Dictionary<string,bool>(IgnoreCase);
        foreach(var package in Receipts().Where(p=>p.Enabled && (only==null || p.Id==only)))
        {
            foreach(var item in package.Files)
            {
                total++;
                var target=SafePath(locations.Game,item.Path);
                if(File.Exists(target))continue;
                missing++;
                string detail=package.Name+" · "+item.Path;
                if(Directory.Exists(target))
                {
                    notes.Add(detail+" · "+L("Ordner blockiert Zieldatei","Folder blocks target file","目录占用目标路径"));
                    continue;
                }
                if(!available.TryGetValue(item.Hash,out var valid))
                {
                    valid=Regex.IsMatch(item.Hash,"^[0-9A-F]{64}$") && HashFile(Blob(item.Hash))==item.Hash;
                    available.Add(item.Hash,valid);
                }
                if(!valid)
                {
                    notes.Add(detail+" · "+L("Originalarchiv erneut öffnen","Reopen original archive","重新打开原始压缩包")+" · "+
                        (package.ArchiveName??package.Name));
                    continue;
                }
                restore.Add(new(target,null,item.Hash));
                reportItems.Add(new(NexusArchiveSource(package.Name).Name,item.Path));
                notes.Add(detail+" · "+L("Wiederherstellbar","Recoverable","可恢复"));
            }
        }
        if(HashFile(Manifest)!=before)throw new IOException(T("Seit der Vorschau geändert: {0}",Manifest));
        var summary=total==0?L("Keine aktiven eigenen Pakete","No active managed packages","没有启用的托管包"):
            missing==0?total+L(" Dateien vorhanden"," files present"," 个文件存在"):
            missing+L(" fehlen"," missing"," 个缺失");
        var plan=restore.Count==0?null:new Plan(L("Fehlende Dateien wiederherstellen","Restore missing files","恢复缺失文件"),
            restore.ToArray(),ExpectedManifest:before,RepairItems:reportItems.ToArray());
        notes.Insert(0,L("Nur aktive eigene Pakete. Vorhandene Dateien bleiben unverändert.",
            "Active managed packages only. Existing files are left untouched.","仅检查已启用的托管包。不会更改现有文件。"));
        return new(title,summary,notes.ToArray(),missing>0,Restore:plan);
    }
}
