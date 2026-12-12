using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

public partial class MainWindow
{

    private record Options(bool Auto, int Hours, bool Notify);
    private Options options = new(true, 24, true);
    private bool autoCheck => options.Auto;
    private bool updatesOnly;
    private CancellationTokenSource? scan;
    private Dictionary<string, Result> results = new();
    private static string Local(string name) => Path.Combine(Path.GetDirectoryName(Preferences)!, name);
    private static string KeyFile => Local("nexus-key.dpapi");

    internal static void Store(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N");
        try { File.WriteAllBytes(temp, bytes); File.Move(temp, path, true); }
        finally { File.Delete(temp); }
    }

    internal static void WriteKey(string path, string key)
    {
        var bytes = Encoding.UTF8.GetBytes(key);
        try { Store(path, ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser)); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    internal static string ReadKey(string path)
    {
        var bytes = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
        try { return Encoding.UTF8.GetString(bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    private bool SaveKey(string? key)
    {
        try
        {
            if (key == null) File.Delete(KeyFile);
            else WriteKey(KeyFile, key);
            scan?.Cancel();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            MessageBox.Show(this, T("Schlüssel konnte nicht gespeichert oder gelöscht werden."));
            return false;
        }
    }

    private void LoadUpdates()
    {
        try { if (File.Exists(KeyFile)) nexusKey = ReadKey(KeyFile); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        { MessageBox.Show(this, T("Schlüssel nicht lesbar. Bitte Nexus erneut verbinden.")); }
        try
        {
            var saved = JsonSerializer.Deserialize<Options>(File.ReadAllBytes(Local("updates.json")));
            if (saved?.Hours is 0 or 6 or 24 or 72 or 168) options = saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        try
        {
            var stored = JsonSerializer.Deserialize<Dictionary<string, Result>>(File.ReadAllBytes(FileCache)) ?? new();
            results = stored.Where(x=>x.Value?.Files!=null && x.Value.Links!=null &&
                x.Value.Files.All(f=>f!=null) && x.Value.Links.All(l=>l!=null)).ToDictionary(x=>x.Key,x=>x.Value);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
    }

    private string? CheckId(ModRow m) => m.Removed || Parse(m.Version) == null ? null : NexusAddress(m)?.Segments[3].TrimEnd('/');
    internal static string? UpdateReason(string origin, bool linked, string installed, string? online)
    {
        if (origin == "mod.io") return T("Mods von mod.io werden nicht über Nexus geprüft.");
        if (!linked) return T("Nexus-ID fehlt. Über „Nexus-ID ändern“ kannst du die Mod verknüpfen.");
        if (string.IsNullOrWhiteSpace(installed)) return T("Die installierte Versionsnummer fehlt.");
        if (Parse(installed) == null) return T("Die installierte Version „{0}“ lässt sich nicht vergleichen.", installed);
        if (online == null) return null;
        if (string.IsNullOrWhiteSpace(online)) return T("Nexus liefert keine Versionsnummer.");
        return Parse(online) == null ? T("Die Nexus-Version „{0}“ lässt sich nicht vergleichen.", online) : null;
    }

    private void PublishCatalog(string id, Result value)
    {
        var related=mods.Where(m=>CheckId(m)==id).ToArray();
        var previous=related.Select(m=>OnlineFile(m,id)).ToArray();
        if (!RememberCatalog(id,value)) return;
        var changed=!previous.SequenceEqual(related.Select(m=>OnlineFile(m,id))) ||
            related.Any(m=>OnlineFile(m,id)==null && m.UpdateHint!=UnknownVariant);
        if (changed)
        {
            MarkUpdates();
            if (updatesOnly) ApplyFilter();
            else Library.Items.Refresh();
        }
        try { Store(FileCache,JsonSerializer.SerializeToUtf8Bytes(results)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { UpdateSummary.Text = T("Prüfergebnis konnte nicht gespeichert werden."); }
    }

    private void MarkUpdates(bool manual = false)
    {
        foreach (var m in mods)
        {
            m.UpdateMark = "";
            m.UpdateHint = null;
            var id = NexusAddress(m)?.Segments[3].TrimEnd('/');
            m.NexusModId = long.TryParse(id, out var number) ? number : null;
            if (m.Removed) continue;
            var resolved=OnlineFile(m,id);
            var online=resolved==null ? null : resolved.Version??"";
            m.UpdateHint = UpdateReason(m.Origin, id != null, m.Version, online);
            if(m.UpdateHint==null && resolved==null && id!=null && results.ContainsKey(id))m.UpdateHint=UnknownVariant;
            if (m.UpdateHint != null) m.UpdateMark = "?";
            else if (online != null && CompareNexusVersion(m.Version, online))
            {
                m.UpdateMark = "⬆";
                m.UpdateHint = T("Installiert: {0}",m.Version) + Environment.NewLine + T("Nexus-Version: {0}",online);
            }
        }
        int count = mods.Count(m => m.UpdateMark == "⬆");
        UpdateFilter.Content = (updatesOnly ? "✓ " : "") + T("Updates verfügbar") + (options.Notify || manual ? $" ({count})" : "");
        UpdateFilter.ToolTip = L("Beim Öffnen auf Nexus neu prüfen und Updates anzeigen.","Check Nexus now and show updates.","打开时重新检查 Nexus 并显示更新。") + Environment.NewLine + T("? = nicht prüfbar");
        if (scan == null || scan.IsCancellationRequested)
            UpdateSummary.Text = nexusKey == null ? T("Nexus verbinden") :
                results.Count == 0 && mods.Any(m => CheckId(m) != null) ? T("Noch nicht geprüft") :
                options.Notify || manual ? T("{0} Mod-Updates", count) : "";
    }

    private async void CheckUpdates(bool manual)
    {
        if (nexusKey is not string key) return;
        scan?.Cancel();
        using var owner = new CancellationTokenSource();
        scan = owner;
        var token = owner.Token;
        var ids = mods.Select(CheckId).OfType<string>().Distinct().Where(id => manual ||
            !results.TryGetValue(id, out var old) || old?.Files == null || old.At > DateTime.UtcNow ||
            DateTime.UtcNow - old.At >= TimeSpan.FromHours(options.Hours)).ToArray();
        string? error = null;
        int failed = 0;
        try
        {
            for (int i = 0; i < ids.Length; i++)
            {
                UpdateSummary.Text = T("Prüfe Nexus {0}/{1}", i + 1, ids.Length);
                if (updatesOnly && page != 1 && Library.Items.Count == 0) EmptyMessage.Text = UpdateSummary.Text;
                var id = ids[i];
                try
                {
                    if (i > 0) await Task.Delay(350, token);
                    var item = await ReadCatalog(NexusClient, id, key, token);
                    token.ThrowIfCancellationRequested();
                    RememberCatalog(id,item);
                }
                catch (HttpRequestException ex) when ((int?)ex.StatusCode is 404 or 410)
                { failed++; results.Remove(id); }
                catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or OperationCanceledException or FormatException or InvalidOperationException)
                {
                    error = ex is HttpRequestException h && (int?)h.StatusCode is 401 or 403
                        ? T("Nexus-Zugriff abgelehnt. Prüfe deinen API-Schlüssel.")
                        : T("Prüfung unvollständig · ältere Daten möglich");
                    break;
                }
            }
            if (token.IsCancellationRequested) return;
            if (ids.Length > 0)
                Store(FileCache, JsonSerializer.SerializeToUtf8Bytes(results));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { error = T("Prüfergebnis konnte nicht gespeichert werden."); }
        finally
        {
            if (scan == owner)
            {
                scan = null;
                if (!token.IsCancellationRequested)
                {
                    MarkUpdates(manual);
                    if (ids.Length > 0) { nexusSelection = null; ApplyFilter(); }
                    if (error != null) UpdateSummary.Text = error;
                    else if (failed > 0) UpdateSummary.Text += T(" · {0} nicht erreichbar", failed);
                }
            }
        }
    }

    private void ToggleUpdates(object sender, RoutedEventArgs e)
    {
        updatesOnly = !updatesOnly;
        MarkUpdates(true);
        ApplyFilter();
        if (updatesOnly && nexusKey != null) CheckUpdates(true);
    }

    private void OpenFiles(object sender, RoutedEventArgs e)
    {
        if (NexusAddress(Selection.Mod) is Uri uri)
            OpenNexusPage($"https://www.nexusmods.com/witcher3/mods/{uri.Segments[3].TrimEnd('/')}?tab=files");
    }

    private void UpdateOptions(object sender, RoutedEventArgs e)
    {
        var window = Dialog("Nexus Mods", 460, 420);
        var panel = new StackPanel { Margin = new Thickness(22) };
        window.Content = panel;
        var start = new CheckBox { Content = T("Beim Start nach Updates suchen"), IsChecked = autoCheck, Foreground = window.Foreground };
        var notify = new CheckBox { Content = T("Updateanzahl anzeigen"), IsChecked = options.Notify, Foreground = window.Foreground };
        int[] hours = [0,6,24,72,168];
        var interval = new ComboBox { ItemsSource = hours.Select(h => h == 0 ? T("Bei jedem Start") : T("Frühestens nach {0} Stunden", h)).ToArray(), SelectedIndex = Array.IndexOf(hours, options.Hours), Margin = new Thickness(0,10,0,10) };
        panel.Children.Add(start);
        panel.Children.Add(interval);
        panel.Children.Add(notify);
        void Add(string label, Action click, bool enabled = true)
        {
            var b = new Button { Content = T(label), IsEnabled = enabled, Margin = new Thickness(0,10,0,0) };
            b.Click += (_, _) => {
                var next = new Options(start.IsChecked == true, hours[interval.SelectedIndex], notify.IsChecked == true);
                try { Store(Local("updates.json"), JsonSerializer.SerializeToUtf8Bytes(next)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                { MessageBox.Show(window, T("Einstellungen konnten nicht gespeichert werden.")); return; }
                options = next;
                window.Close();
                MarkUpdates();
                click();
            };
            panel.Children.Add(b);
        }
        Add("Jetzt prüfen", () => CheckUpdates(true), nexusKey != null && scan == null);
        Add(nexusKey == null ? "Nexus verbinden" : "API-Schlüssel ändern", () => ConnectNexus(sender,e));
        Add("API-Schlüssel löschen", () => {
            if (MessageBox.Show(this,T("API-Schlüssel löschen") + "?", "Nexus", MessageBoxButton.YesNo) != MessageBoxResult.Yes || !SaveKey(null)) return;
            nexusKey = null;
            nexusSelection = null;
            nexusCache.Clear();
            UpdateSummary.Text = T("Nexus verbinden");
            Detail();
        }, File.Exists(KeyFile));
        Add("Speichern", () => {});
        window.ShowDialog();
    }
}


