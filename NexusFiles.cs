using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace WitcherWerkstatt;

public partial class MainWindow
{
    private record NexusFile(
        [property:JsonPropertyName("file_id")] long Id,
        [property:JsonPropertyName("category_name")] string? Category,
        [property:JsonPropertyName("name")] string? Name,
        [property:JsonPropertyName("file_name")] string? Archive,
        [property:JsonPropertyName("version")] string? Version)
    {
        [JsonIgnore] public bool Available => Category is "MAIN" or "OPTIONAL" or "UPDATE" or "MISCELLANEOUS" or "MISC";
    }
    private record FileLink(
        [property:JsonPropertyName("old_file_id")] long From,
        [property:JsonPropertyName("new_file_id")] long To);
    private record Result(DateTime At, NexusFile[] Files, FileLink[] Links);
    private static string FileCache => Local("nexus-files.json");
    private static string UnknownVariant => L("Nexus-Datei nicht eindeutig zugeordnet. Bitte die Dateiliste prüfen.",
        "No unique Nexus file match. Check the files tab.","无法唯一匹配 Nexus 文件，请查看文件列表。");

    private static async Task<Result> ReadCatalog(HttpClient client,string id,string key,CancellationToken token)
    {
        var started=DateTime.UtcNow;
        using var request=new HttpRequestMessage(HttpMethod.Get,$"https://api.nexusmods.com/v1/games/witcher3/mods/{id}/files.json");
        request.Headers.Add("apikey",key);
        request.Headers.UserAgent.ParseAdd($"WitcherWerkstatt/{typeof(MainWindow).Assembly.GetName().Version!.ToString(3)}");
        using var response=await client.SendAsync(request,token);
        response.EnsureSuccessStatusCode();
        using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var root=doc.RootElement;
        if(!root.TryGetProperty("files",out var files)||files.ValueKind!=JsonValueKind.Array)throw new JsonException();
        var links=root.TryGetProperty("file_updates",out var updates)&&updates.ValueKind==JsonValueKind.Array
            ? updates.Deserialize<FileLink[]>() : null;
        return new(started,files.Deserialize<NexusFile[]>()!.Where(f=>f!=null&&f.Id>0).ToArray(),
            (links??[]).Where(l=>l!=null&&l.From>0&&l.To>0).ToArray());
    }

    private static string Stem(string? archive)
    {
        var name=Regex.Replace(archive??"", @"\.(zip|7z|rar)$","",RegexOptions.IgnoreCase);
        return Regex.Replace(name,@"\s+\(\d+\)$","").Trim();
    }

    private static NexusFile? ResolveFile(ModRow mod,Result catalog)
    {
        static bool Same(string? a,string? b)=>!string.IsNullOrWhiteSpace(a) &&
            string.Equals(a.Trim(),b?.Trim(),StringComparison.OrdinalIgnoreCase);
        var archive=Stem(mod.ArchiveName??mod.Name);
        var exact=catalog.Files.Where(f=>Same(archive,Stem(f.Archive))).ToArray();
        if(exact.Length>1)return null;
        var file=exact.FirstOrDefault();
        var visited=new HashSet<long>();
        // File IDs change on upload. Follow only unambiguous publisher-provided links.
        while(file!=null)
        {
            if(!visited.Add(file.Id))return null;
            var next=catalog.Links.Where(l=>l.From==file.Id).Select(l=>l.To).Distinct().ToArray();
            if(next.Length==0)break;
            if(next.Length!=1)return null;
            var targets=catalog.Files.Where(f=>f.Id==next[0]).ToArray();
            if(targets.Length!=1)return null;
            file=targets[0];
        }
        if(file?.Available==true)return file;
        // An archived file without a link may have a uniquely named current counterpart.
        // Never substitute a page's primary version for an unrelated variant.
        var label=file?.Name??Engine.NexusArchiveSource(archive).Name;
        var matches=catalog.Files.Where(f=>f.Available && (Same(label,f.Name) ||
            Same(label,Engine.NexusArchiveSource(Stem(f.Archive)).Name))).Take(2).ToArray();
        return matches.Length==1?matches[0]:null;
    }

    private NexusFile? OnlineFile(ModRow mod,string? id) =>
        id!=null && results.GetValueOrDefault(id) is Result catalog ? ResolveFile(mod,catalog) : null;

    private bool RememberCatalog(string id,Result value)
    {
        if(results.GetValueOrDefault(id) is { } prior && prior.At>value.At && prior.At<=DateTime.UtcNow)return false;
        results[id]=value;
        return true;
    }
}
