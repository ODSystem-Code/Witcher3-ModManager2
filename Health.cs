using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Security.Cryptography;
using static WitcherWerkstatt.MainWindow;

namespace WitcherWerkstatt;

internal record Repair(string File,string Hash,byte[] Bytes,string[] Differences);
internal record Finding(string Title,string Summary,string[] Notes,bool Warning=false,Repair? Fix=null,Plan? Restore=null,RadarGroup[]? RadarGroups=null)
{
    internal IEnumerable<string> ReportNotes => Notes.Concat((RadarGroups ?? []).Select(g=>g.Description));
}
internal sealed partial class Engine
{
    internal Finding[] Inspect()
    {
        var list=new List<Finding>();
        string ok=L("Keine Auffälligkeiten","No issues found","未见异常");
        string unknown=L("Nicht geprüft","Not checked","未检查");
        void Check(string title,Func<Finding> inspect)
        {
            try { list.Add(inspect() with {Title=title}); }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or System.Xml.XmlException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {list.Add(new(title,unknown,[ex.GetType().Name+" · "+L("Datei oder Zugriff prüfen.","Check file or permissions.","请检查文件和权限。")],true));}
        }
        Check(L("Spielinstallation","Game installation","游戏安装"),()=>{
            if(!File.Exists(locations.Exe))return new("","witcher3.exe · "+L("fehlt","missing","缺失"),[L("Spielordner unter „Pfade und Import“ auswählen.","Choose a game folder in Paths and Import.","请选择游戏目录。")],true);
            var build=System.Diagnostics.FileVersionInfo.GetVersionInfo(locations.Exe).ProductVersion?.Split('(')[0].Trim();
            return new("","DX12   ·   "+(build=="5.0.0.1145604"?"5.02":build??"—"),["witcher3.exe"]);
        });
        if(!File.Exists(locations.Exe))return list.ToArray();
        var (rows,order)=Scan();
        var folders=order.Where(r=>r.Origin=="Spielordner").Select(r=>r.Name).ToHashSet(IgnoreCase);
        var active=rows.Where(r=>r.Enabled && !r.Removed).ToArray();
        Check("mods.settings",()=>SettingsCheck(ok));
        Check("Mod-Radar",()=>{
            var overlaps = RadarCompare(rows);
            var summary = overlaps.Length > 0 ? overlaps.Length + (overlaps.Length==1 ? L(" gemeinsame Funktion"," shared feature"," 项共同功能") : L(" gemeinsame Funktionen"," shared features"," 项共同功能")) :
                RadarRuleCount == 0 ? L("Noch keine verifizierten Regeln","No verified rules yet","尚无已验证规则") :
                L("Keine bestätigten Überschneidungen","No confirmed overlaps","无已确认重叠");
            return new("",summary,overlaps.Length==0?[]:[L("Vergleicht vorhandene Funktionen unabhängig von ihrem aktuellen Schalterzustand.","Compares provided features regardless of their current toggle state.","比较已提供的功能，不受当前开关状态影响。")],overlaps.Length>0,RadarGroups:RadarGroup.Group(overlaps));
        });
        Check(L("Dateivollständigkeit","File completeness","文件完整性"),()=>FileCheck());
        Check(L("Mod-Ordner","Mod folders","模组目录"),()=>{
            var missing=active.Where(r=>r.Receipt==null).SelectMany(r=>r.Folders).Where(f=>!f.StartsWith('~') && !Directory.Exists(SafePath(locations.Game,"mods/"+f))).Distinct(IgnoreCase).ToArray();
            var disabled=active.Where(m=>m.Receipt!=null).SelectMany(m=>m.Folders).Where(f=>!folders.Contains(f)&&Directory.Exists(SafePath(locations.Game,"mods/"+f))).Select(f=>f+" · "+L("Paket aktiv, Ordner deaktiviert","Package enabled, folder disabled","包启用但目录禁用")).ToArray();
            return new("",missing.Length>0?L("Ordner fehlen","Missing folders","目录缺失"):disabled.Length>0?L("Status prüfen","Check status","检查状态"):folders.Count+" "+L("aktiv","active","启用"),[..missing,..disabled],missing.Length+disabled.Length>0);
        });
        Check(L("Mod-Menüs","Mod menus","模组菜单"),()=>MenuCheck(active,ok));
        Check(L("Abhängigkeiten","Dependencies","依赖关系"),()=>{
            var names=new HashSet<string>(folders,IgnoreCase);
            var links=new List<(string folder,string needed)>();
            var notes=new List<string>();
            int count=0;
            foreach(var folder in folders)
            {
                var file=SafePath(locations.Game,"mods/"+folder+"/content/info.json");
                if(!File.Exists(file))continue;
                using var doc=JsonDocument.Parse(File.ReadAllText(file));
                var root=doc.RootElement;
                if(root.TryGetProperty("name",out var name)&&name.ValueKind==JsonValueKind.String)names.Add(name.GetString()!);
                if(!root.TryGetProperty("dependencies",out var deps)||deps.ValueKind!=JsonValueKind.Array)continue;
                count++;
                foreach(var dep in deps.EnumerateArray())
                {
                    var value=dep.ValueKind==JsonValueKind.String?dep.GetString():
                        dep.ValueKind==JsonValueKind.Object && dep.TryGetProperty("name",out var d)&&d.ValueKind==JsonValueKind.String?d.GetString():null;
                    if(!string.IsNullOrWhiteSpace(value))links.Add((folder,value));
                    else notes.Add(folder+" · "+L("Unbekanntes Format","Unknown format","未知格式"));
                }
            }
            foreach(var (folder,needed) in links)
                if(!names.Contains(needed)&&!names.Contains("mod"+needed))notes.Add(folder+" → "+needed);
            bool warn=notes.Count>0;
            notes.Add(L("Nur namentlich angegebene Abhängigkeiten in content/info.json. Andere Voraussetzungen bitte auf der Mod-Seite prüfen.","Only named dependencies in content/info.json. Check the mod page for other requirements.","仅检查 content/info.json 中的具名依赖。其他要求请查看模组页面。"));
            return new("",warn?L("Zuordnung prüfen","Review references","请检查依赖"):count+" / "+folders.Count+" · info.json",notes.ToArray(),warn);
        });
        Check(L("Ladereihenfolge","Load order","加载顺序"),()=>{
            var duplicates=order.Where(r=>r.Priority>0).GroupBy(r=>r.Priority).Where(g=>g.Count()>1).Select(g=>g.Key+"  ·  "+string.Join(", ",g.Select(m=>m.Name))).ToArray();
            return new("",duplicates.Length==0?ok:L("Gleiche Priorität","Shared priorities","优先级重复"),duplicates,duplicates.Length>0);
        });
        Check("Script Merger",()=>{
            var merges=folders.Where(f=>f.Contains("MergedFiles",StringComparison.OrdinalIgnoreCase)).ToArray();
            if(merges.Length==0)return new("",L("Keine aktiven MergedFiles","No active MergedFiles","无启用的合并目录"),[]);
            var targets=new Dictionary<string,DateTime>(IgnoreCase);
            foreach(var merge in merges)
            {
                var root=SafePath(locations.Game,"mods/"+merge);
                foreach(var path in Directory.EnumerateFiles(root,"*.ws",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false}))
                {
                    var relative=Relative(Path.GetRelativePath(root,path));
                    var time=File.GetLastWriteTimeUtc(path);
                    if(!targets.TryGetValue(relative,out var old)||time<old)targets[relative]=time;
                }
            }
            var newer=new List<string>();
            int compared=0;
            foreach(var folder in folders.Except(merges,IgnoreCase))
            foreach(var (relative,stamp) in targets)
            {
                var source=SafePath(locations.Game,"mods/"+folder+"/"+relative);
                if(!File.Exists(source))continue;
                compared++;
                if(File.GetLastWriteTimeUtc(source)>stamp)newer.Add(folder+" · "+relative);
            }
            return new("",compared==0?unknown:newer.Count>0?L("Neuere Skripte","Newer scripts","脚本较新"):ok,
                [..newer,compared+" · "+L("Quelldateien mit gleichem Pfad verglichen. Nur Zeitstempel geprüft.","Source files compared at matching paths. Timestamps only.","仅比较相同路径的源文件时间戳。")],newer.Count>0);
        });
        Check(L("Tastenzuweisungen","Key bindings","按键绑定"),()=>{
            var input=SafePath(locations.Settings,"input.settings");
            if(!File.Exists(input))return new("",unknown,["input.settings · —"]);
            var map=Keys(input).ToLookup(p=>p.Key,p=>p.Action,IgnoreCase);
            var notes=new List<string>();
            int templates=0;
            foreach(var f in folders)
            {
                var template=SafePath(locations.Game,"mods/"+f+"/input.settings.txt");
                if(!File.Exists(template))continue;
                templates++;
                foreach(var (key,action) in Keys(template))
                {
                    var current=map[key].Distinct(IgnoreCase).ToArray();
                    if(current.Length>0&&!current.Contains(action,IgnoreCase))
                        notes.Add(f+" · "+key+"  "+string.Join(", ",current)+" ↔ "+action);
                }
            }
            bool warn=notes.Count>0;
            notes.Add(L("Vergleich der Mod-Vorlagen mit input.settings im selben Spielkontext. Eigene Belegungen können abweichen.","Checks templates against input.settings in the same context. Custom bindings can differ.","按相同场景比较按键模板与 input.settings，自定义设置可能不同。"));
            return new("",warn?L("Abweichende Belegung","Different bindings","按键不同"):templates+" "+L("Vorlagen","templates","个模板"),notes.ToArray(),warn);
        });
        Check(L("Sicherungen","Backups","备份"),()=>{
            var count=new[]{HuntRoot,SafePath(state,"update-backups")}.Where(Directory.Exists).Sum(d=>Directory.GetDirectories(d).Length);
            return new("",count+" "+L("Sicherungsordner","backup folders","个备份目录"),[L("Hexersinne, Updates und Reparaturen. Der Inhalt wurde nicht validiert.","Senses, updates and repairs. Contents not verified.","诊断、更新和修复备份，未验证内容。")]);
        });
        return list.ToArray();
    }

    private static IEnumerable<(string Key,string Action)> Keys(string path)
    {
        string section="";
        foreach(var raw in File.ReadLines(path))
        {
            var line=raw.Trim();
            if(line.StartsWith('[')){section=line;continue;}
            var m=Regex.Match(line,@"^(IK_\w+)\s*=\s*\(\s*Action\s*=\s*([^,\)]+)",RegexOptions.IgnoreCase);
            if(m.Success&&section!=""&&!IgnoreCase.Equals(m.Groups[1].Value,"IK_None"))
                yield return (section+" "+m.Groups[1].Value,m.Groups[2].Value.Trim());
        }
    }

    private static Repair? EditText(string path,Func<string,string> edit,List<string> differences)
    {
        var bytes=File.ReadAllBytes(path);
        using var reader=new StreamReader(new MemoryStream(bytes),new UTF8Encoding(false,true),true);
        var original=reader.ReadToEnd();
        var encoding=reader.CurrentEncoding;
        var changed=edit(original);
        if(original==changed)return null;
        byte[] Encode(string value)=>[..encoding.GetPreamble(),..encoding.GetBytes(value)];
        if(!bytes.SequenceEqual(Encode(original)))throw new InvalidDataException();
        return new(path,Convert.ToHexString(SHA256.HashData(bytes)),Encode(changed),differences.ToArray());
    }

    private Finding SettingsCheck(string ok)
    {
        CheckTarget(locations.Ini);
        var path=locations.Ini;
        if(!File.Exists(path))return new("",L("Keine Datei","No file","无文件"),[]);
        string section="";
        var diff=new List<string>();
        var issues=new List<string>();
        var seen=new HashSet<string>(IgnoreCase);
        var fix=EditText(path,text=>Regex.Replace(text,@"[^\r\n]+",match=>{
            var line=match.Value;
            var head=Regex.Match(line,@"^\s*\[([^\]]+)\]\s*$");
            if(head.Success){section=head.Groups[1].Value;return line;}
            var m=Regex.Match(line,@"^(\s*Enabled\s*=\s*)([^;#]*?)(\s*(?:[;#].*)?)$",RegexOptions.IgnoreCase);
            if(!m.Success)return line;
            var value=m.Groups[2].Value;
            if(section==""||!seen.Add(section))issues.Add(section+" · Enabled ×2 / ?");
            if(value is "0" or "1")return line;
            if(!bool.TryParse(value,out var on)){issues.Add(section+" · Enabled="+value);return line;}
            var number=on?"1":"0";
            diff.Add(section+" · "+value+" → "+number);
            return m.Groups[1].Value+number+m.Groups[3].Value;
        }),diff);
        if(issues.Count>0)return new("",L("Einträge prüfen","Review entries","检查条目"),issues.ToArray(),true);
        return new("",fix==null?ok:L("Optional · Zahlenformat","Optional · Numeric format","可选 · 数字格式"),
            fix==null?[]:[L("true und false sind gültig. Nur für ältere Werkzeuge bei Bedarf in 1 und 0 umwandeln.","true and false are valid. Convert only for older tools.","true 和 false 有效，仅在旧工具需要时转换。")],false,fix);
    }

    private Finding MenuCheck(ModRow[] active,string ok)
    {
        const string prefix="bin/config/r4game/user_config_matrix/pc/";
        var directory=SafePath(locations.Game,prefix.TrimEnd('/'));
        if(!Directory.Exists(directory))return new("",L("Menüordner fehlt","Menu folder missing","缺少菜单目录"),[prefix],true);
        var issues=new List<string>();
        var valid=new List<string>();
        var known=active.SelectMany(r=>r.Parts).Select(p=>Relative(p.Path)).Where(p=>p.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&p.EndsWith(".xml",StringComparison.OrdinalIgnoreCase)).Distinct(IgnoreCase).ToArray();
        foreach(var name in known)
            if(!File.Exists(SafePath(locations.Game,name)))issues.Add("XML · "+Path.GetFileName(name)+" · "+L("fehlt","missing","缺失"));
        foreach(var path in Directory.EnumerateFiles(directory,"*.xml"))
        {
            var name=Path.GetFileName(path);
            try
            {
                _=XDocument.Load(SafePath(directory,name));
                if(known.Contains(prefix+name,IgnoreCase))valid.Add(name);
            }
            catch(System.Xml.XmlException ex){issues.Add(name+" · XML · "+ex.LineNumber);}
        }
        var file=SafePath(directory,"dx12filelist.txt");
        Repair? fix=null;
        if(File.Exists(file))
        {
            var diff=new List<string>();
            fix=EditText(file,text=>{
                var lines=text.Split('\n').Select(l=>l.Trim().TrimEnd(';')).ToHashSet(IgnoreCase);
                if(!lines.Any(l=>l.EndsWith(".xml",StringComparison.OrdinalIgnoreCase)))return text;
                var nl=text.Contains("\r\n")?"\r\n":"\n";
                var suffix=text.Split('\n').Any(l=>l.Trim().EndsWith(".xml;",StringComparison.OrdinalIgnoreCase))?";":"";
                foreach(var name in valid.Where(n=>!lines.Contains(n)))diff.Add(name);
                if(diff.Count==0)return text;
                issues.AddRange(diff.Select(n=>"dx12filelist.txt   +   "+n));
                return text+(text.EndsWith('\n')?"":nl)+string.Join(nl,diff.Select(n=>n+suffix))+nl;
            },diff);
        }
        return new("",issues.Count==0?ok:L("Menüs prüfen","Check menus","检查菜单"),issues.ToArray(),issues.Count>0,fix);
    }

    internal string RepairHealth(Repair fix)
    {
        Ready();
        using var gate=Lock();
        if(Hunting)throw new IOException("Hexersinne");
        var menu=SafePath(locations.Game,"bin/config/r4game/user_config_matrix/pc/dx12filelist.txt");
        if(!IgnoreCase.Equals(fix.File,locations.Ini)&&!IgnoreCase.Equals(fix.File,menu))throw new InvalidDataException();
        CheckTarget(fix.File);

        var dir=SafePath(state,"update-backups/"+Guid.NewGuid().ToString("N")+"/system");
        var backup=Path.Combine(dir,Path.GetFileName(fix.File));
        TrackRepair([new(null,Path.GetFileName(fix.File))],()=>{
            if(SaveIfPresent(fix.File)!=fix.Hash)throw new IOException("Datei geändert · "+Path.GetFileName(fix.File));
            ApplyLocked(new("Systemprüfung",[new(backup,null,fix.Hash),new(fix.File,fix.Hash,Put(fix.Bytes))]));
        });
        return dir;
    }
}
