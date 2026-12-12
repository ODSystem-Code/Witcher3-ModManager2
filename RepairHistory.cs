using System.IO;
using System.Text.Json;

namespace WitcherWerkstatt;

internal record RepairItem(string? Mod, string File);
internal record RepairReport(DateTimeOffset When, RepairItem[] Items, bool Success, string? Error);

internal sealed partial class Engine
{
    private const int ReportLimit = 10;
    private string ReportFile => SafePath(state,"repair-history.json");
    internal bool ReportWriteFailed { get; private set; }

    internal RepairReport[] History()
    {
        var entries=Read<RepairReport[]>(ReportFile) ?? [];
        if(entries.Any(r=>r?.Items is not {Length:>0} || r.Items.Any(i=>string.IsNullOrEmpty(i?.File))))
            throw new JsonException();
        return entries.Take(ReportLimit).ToArray();
    }

    // Called with the per-installation lock held. Logging cannot undo a successful repair.
    private void TrackRepair(RepairItem[] items, Action operation)
    {
        ReportWriteFailed=false;
        Exception? failure=null;
        try { operation(); }
        catch(Exception ex) { failure=ex; throw; }
        finally
        {
            try
            {
                var report=new RepairReport(DateTimeOffset.Now,items,failure==null,failure?.Message);
                var latest=History().Prepend(report).Take(ReportLimit).ToArray();
                MainWindow.Store(ReportFile,JsonSerializer.SerializeToUtf8Bytes(latest,Json));
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
            { ReportWriteFailed=true; }
        }
    }
}
