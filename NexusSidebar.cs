using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

public partial class MainWindow
{
    private static readonly HttpClient NexusClient = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(12)
    };
    private static readonly Regex NexusId = new(@"^[1-9][0-9]{0,9}$", RegexOptions.CultureInvariant);
    private readonly Dictionary<string, (DateTime Timestamp, BitmapSource? Image)> nexusCache = new();
    private Dictionary<string, string>? nexusLinks;
    private string? nexusKey;
    private CancellationTokenSource? nexusRequest;
    private string? nexusSelection;
    private readonly string nexusLinksFile = Path.Combine(Path.GetDirectoryName(Preferences)!, "nexus-links.json");

    private Dictionary<string, string> NexusLinks =>
        nexusLinks ??= File.Exists(nexusLinksFile)
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(nexusLinksFile)) ?? new()
            : new();

    private string NexusLinkKey(ModRow mod) =>
        Path.GetFullPath(engine.Where.Game).ToUpperInvariant() + "|" + (mod.Receipt ?? mod.ExistingKey ?? mod.Origin + "/" + mod.Name);

    private Uri? NexusAddress(ModRow? mod)
    {
        if (mod is null || mod.Origin == "mod.io") return null;
        try
        {
            if (NexusLinks.TryGetValue(NexusLinkKey(mod), out var id) && NexusId.IsMatch(id))
                return new Uri($"https://www.nexusmods.com/witcher3/mods/{id}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // The archive or Redux link is still available if the optional overrides cannot be read.
        }
        return mod.NexusPage;
    }

    private void OpenNexusSite(object sender, RoutedEventArgs e) =>
        OpenNexusPage("https://www.nexusmods.com/games/witcher3");

    private void OpenNexusPage(string url) =>
        Run(() => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));

    private string? EditNexusValue(string title, string hint, Control input, bool linkToApi = false)
    {
        var dialog = Dialog(title, 480, linkToApi ? 275 : 220);
        dialog.ResizeMode = ResizeMode.NoResize;
        var form = new StackPanel { Margin = new Thickness(18) };
        form.Children.Add(new TextBlock { Text = T(hint), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        form.Children.Add(input);
        if (linkToApi)
        {
            var getKey = new Button { Content = T("Nexus API-Zugang öffnen"), Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            getKey.Click += (_, _) => OpenNexusPage("https://www.nexusmods.com/users/myaccount?tab=api");
            form.Children.Add(getKey);
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(new Button { Content = T("Abbrechen"), IsCancel = true, Margin = new Thickness(0, 0, 8, 0) });
        var save = new Button { Content = T("Speichern"), IsDefault = true, Style = (Style)Resources["Primary"] };
        save.Click += (_, _) => dialog.DialogResult = true;
        buttons.Children.Add(save);
        form.Children.Add(buttons);
        dialog.Content = form;
        dialog.Loaded += (_, _) => input.Focus();
        return dialog.ShowDialog() == true
            ? (input is PasswordBox password ? password.Password : ((TextBox)input).Text).Trim() : null;
    }

    private void EditNexusId(object sender, RoutedEventArgs e)
    {
        if (Selection.Mod is not { } mod) return;
        var input = new TextBox { Text = NexusAddress(mod)?.Segments.Last().TrimEnd('/') ?? "" };
        var value = EditNexusValue("Nexus-ID ändern", "Nexus-ID oder Witcher-3-Mod-Link eingeben. Ein leeres Feld entfernt die eigene Zuordnung.", input);
        if (value is null) return;
        if (value.Length > 0 && !NexusId.IsMatch(value))
        {
            if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
                uri.Host is "www.nexusmods.com" or "nexusmods.com")
            {
                var match = Regex.Match(uri.AbsolutePath, @"^/witcher3/mods/([1-9][0-9]{0,9})(?:/.*)?$");
                if (match.Success) value = match.Groups[1].Value;
            }
            if (!NexusId.IsMatch(value))
            {
                NexusStatus.Text = T("Bitte eine gültige Witcher-3-Nexus-ID eingeben.");
                return;
            }
        }
        Run(() =>
        {
            var copy = new Dictionary<string, string>(NexusLinks);
            var key = NexusLinkKey(mod);
            if (value.Length == 0) copy.Remove(key);
            else copy[key] = value;
            Directory.CreateDirectory(Path.GetDirectoryName(nexusLinksFile)!);
            var temp = nexusLinksFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonSerializer.Serialize(copy));
                File.Move(temp, nexusLinksFile, true);
            }
            finally { File.Delete(temp); }
            nexusLinks = copy;
            MarkUpdates();
            ApplyFilter();
            nexusSelection = null;
            Detail();
        });
    }

    private void ConnectNexus(object sender, RoutedEventArgs e)
    {
        var key = EditNexusValue("Nexus verbinden", "Gib deinen persönlichen Nexus-API-Schlüssel ein. Windows speichert ihn verschlüsselt für dein Benutzerkonto.", new PasswordBox(), linkToApi: true);
        if (string.IsNullOrWhiteSpace(key)) return;
        if (!SaveKey(key)) return;
        nexusKey = key;
        nexusCache.Clear();
        if (autoCheck) CheckUpdates(true);
        else MarkUpdates();
        nexusSelection = null;
        Detail();
    }

    private async void UpdateNexusCard(ModRow? mod)
    {
        if (NexusCard is null) return;
        var visible = mod is not null && mod.Origin != "mod.io";
        NexusCard.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        var address = NexusAddress(mod);
        var id = address?.Segments[3].TrimEnd('/');
        var selection = visible ? $"{NexusLinkKey(mod!)}|{id}|{mod!.ArchiveName}|{mod.Version}|{UiText.Current.Code}" : "";
        if (nexusSelection == selection) return;
        nexusSelection = selection;
        nexusRequest?.Cancel();
        if (!visible || mod is null) return;

        NexusCardName.Text = mod.DisplayName;
        NexusLocalVersion.Text = T("Installiert: {0}", mod.VersionText);
        NexusLiveVersion.Text = "";
        NexusStatus.Text = "";
        NexusImage.Source = null;
        NexusImageFrame.Visibility = Visibility.Collapsed;
        NexusCardOpen.Visibility = address is null ? Visibility.Collapsed : Visibility.Visible;
        NexusConnectButton.Visibility = address is not null && nexusKey is null ? Visibility.Visible : Visibility.Collapsed;
        if (id is null)
        {
            NexusStatus.Text = T("Keine Nexus-ID hinterlegt.");
            return;
        }
        var key = nexusKey;
        if (key is null) return;

        var request = new CancellationTokenSource();
        nexusRequest = request;
        try
        {
            if (!results.TryGetValue(id,out var catalog) || catalog.At>DateTime.UtcNow ||
                DateTime.UtcNow-catalog.At>TimeSpan.FromMinutes(10))
            {
                NexusStatus.Text=T("Nexus-Daten werden geladen …");
                var live=await ReadCatalog(NexusClient,id,key,request.Token);
                if(request.IsCancellationRequested)return;
                PublishCatalog(id,live);
                if(request.IsCancellationRequested || nexusSelection!=selection)return;
            }
            var file=OnlineFile(mod,id);
            var online=file?.Version??"";
            NexusLiveVersion.Text=T("Nexus-Version: {0}",online.Length==0?"—":online);
            if(file?.Category=="OPTIONAL") NexusLiveVersion.Text+=L(" · Optional"," · Optional"," · 可选");
            NexusLiveVersion.ToolTip=file?.Name;
            NexusStatus.Text=file==null ? UnknownVariant :
                CompareNexusVersion(mod.Version,online)?T("Neuere Versionsnummer auf Nexus."):"";
            // Artwork belongs to the page. It must never supply the package version.
            try
            {
                if(!nexusCache.TryGetValue(id,out var item) || DateTime.UtcNow-item.Timestamp>TimeSpan.FromMinutes(10))
                {
                    var image=await ReadNexusImage(NexusClient,id,key,request.Token);
                    if(request.IsCancellationRequested)return;
                    nexusCache[id]=item=(DateTime.UtcNow,image);
                }
                NexusImage.Source=item.Image;
                NexusImageFrame.Visibility=item.Image==null?Visibility.Collapsed:Visibility.Visible;
            }
            catch(Exception ex) when(ex is HttpRequestException or JsonException or IOException or OperationCanceledException or FormatException or InvalidOperationException) { }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (HttpRequestException ex) when (!request.IsCancellationRequested && (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden))
        {
            NexusStatus.Text = T("Nexus-Zugriff abgelehnt. Prüfe deinen API-Schlüssel.");
            NexusConnectButton.Visibility = Visibility.Visible;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or OperationCanceledException or FormatException or InvalidOperationException)
        {
            if (!request.IsCancellationRequested)
            {
                NexusStatus.Text = T("Nexus-Daten konnten nicht geladen werden.");
                NexusConnectButton.Visibility = Visibility.Visible;
            }
        }
        finally
        {
            if (ReferenceEquals(nexusRequest, request)) nexusRequest = null;
            request.Dispose();
        }
    }

    internal static bool CompareNexusVersion(string installed, string online)
    {
        return Parse(installed) is { } current && Parse(online) is { } latest && latest > current;
    }

    private static Version? Parse(string value)
        {
            var numeric = value.Trim().TrimStart('v', 'V');
            if (!Regex.IsMatch(numeric, @"^\d+(?:\.\d+){0,3}$")) return null;
            var parts = numeric.Split('.');
            return Version.TryParse(string.Join(".", parts.Concat(Enumerable.Repeat("0", 4 - parts.Length))), out var version) ? version : null;
        }
    private static async Task<BitmapSource?> ReadNexusImage(HttpClient client, string id, string key, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.nexusmods.com/v1/games/witcher3/mods/{id}.json");
        request.Headers.Add("apikey", key);
        var versionNumber = typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        request.Headers.UserAgent.ParseAdd($"WitcherWerkstatt/{versionNumber}");

        using var response = await client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var root = body.RootElement;

        BitmapSource? image = null;
        if (root.TryGetProperty("picture_url", out var picture) && picture.ValueKind == JsonValueKind.String &&
            Uri.TryCreate(picture.GetString(), UriKind.Absolute, out var url) && url.Scheme == "https" &&
            (url.Host.EndsWith(".nexusmods.com", StringComparison.OrdinalIgnoreCase) ||
             url.Host.EndsWith(".nexus-cdn.com", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                using var media = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
                if (media.IsSuccessStatusCode)
                {
                    await using var stream = await media.Content.ReadAsStreamAsync(token);
                    var bytes = new byte[3 * 1024 * 1024 + 1];
                    var length = await stream.ReadAtLeastAsync(bytes, bytes.Length, false, token);
                    if (length > 0 && length < bytes.Length)
                    {
                        using var data = new MemoryStream(bytes, 0, length);
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.DecodePixelWidth = 340;
                        bitmap.StreamSource = data;
                        bitmap.EndInit();
                        bitmap.Freeze();
                        image = bitmap;
                    }
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or NotSupportedException or FormatException) { }
        }
        return image;
    }
}

