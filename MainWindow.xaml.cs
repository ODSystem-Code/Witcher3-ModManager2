using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

public partial class MainWindow : Window
{
    private static readonly string Preferences = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WitcherWerkstatt", "locations.json");
    private Engine engine;
    private ModRow[] mods = [];
    private OrderRow[] order = [];
    private int page;
    private bool activeOnly;
    private bool busy;
    private double? autoNameWidth;
    private double? autoCategoryWidth;
    private double? autoOrderNameWidth;
    private (ModRow? Mod, OrderRow? Order) Selection => (Library.SelectedItem as ModRow, Order.SelectedItem as OrderRow);

    internal MainWindow(Locations? paths = null)
    {
        Locations locations = paths ?? GetLocations();
        engine = new Engine(locations, Engine.StateFor(locations.Game));
        InitializeComponent();
        WindowFrame.Attach(this);
        UpdateLanguage();
        NavAll.Tag = "selected";
        Loaded += (_, _) => { LoadUpdates(); Refresh(); if (autoCheck) CheckUpdates(false); };
        Closed += (_, _) => { scan?.Cancel(); nexusRequest?.Cancel(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
            }
        };
    }

    private static Locations GetLocations()
    {
        try
        {
            if (File.Exists(Preferences) && JsonSerializer.Deserialize<Locations>(File.ReadAllText(Preferences)) is { } saved)
                return saved;
        }
        catch (IOException) { }
        catch (JsonException) { }
        return Locations.Detect();
    }

    private void Refresh(string? selection = null,bool skipHealth=false)
    {
        try
        {
            engine.Recover();
            (mods, order) = engine.Scan();
            GameLabel.Text = "Remastered · DX12";
            GameLabel.ToolTip = engine.Where.Game;
            LaunchButton.IsEnabled = true;
            Footer.Text = engine.Where.Redux.Length > 0 ? T("Redux-Bestand eingelesen") : T("Spielordner eingelesen");
        }
        catch (Exception ex)
        {
            mods = [];
            order = [];
            LaunchButton.IsEnabled = false;
            GameLabel.Text = T("Spielpfad prüfen");
            Footer.Text = ex.Message;
        }
        HuntLabel();
        ReadGameVersion();
        MarkUpdates();
        ApplyFilter(selection);
        if (IsLoaded && !skipHealth) CheckHealth();
    }

    internal void PreparePreview() => Refresh();

    private void UpdateLanguage()
    {
        var code = UiText.Current.Code;
        Language = XmlLanguage.GetLanguage(code);
        FontFamily = new FontFamily(code == "zh-CN" ? "Segoe UI, Microsoft YaHei UI" : "Segoe UI");
        GermanButton.IsChecked = code == "de";
        EnglishButton.IsChecked = code == "en";
        ChineseButton.IsChecked = code == "zh-CN";
        var version = App.DisplayVersion;
        VersionCredit.Text = $"v{version} · {T("von ODSystem")}";
        HuntLabel();
        HealthNav.Content = HealthTitle;
        ReadGameVersion();
        MarkUpdates();
        FilterActive.Content = T("Nur aktive") + (activeOnly ? " ✓" : "");
    }

    private void ReadGameVersion()
    {
        GameVersion.Text = "";
        GameVersion.ToolTip = null;
        var executable = engine.Where.Exe;
        if (!File.Exists(executable)) return;
        try
        {
            var raw = FileVersionInfo.GetVersionInfo(executable).ProductVersion;
            if (string.IsNullOrWhiteSpace(raw)) return;
            var build = raw.Split('(', 2)[0].Trim();
            if (!Version.TryParse(build, out _)) return;
            // REDengine's executable build number differs from CDPR's public patch label.
            var release = build == "5.0.0.1145604" ? "5.02" : build;
            GameVersion.Text = T("Spielversion {0}", release);
            GameVersion.ToolTip = T("EXE-Build {0}", build);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            // The library stays usable when Windows cannot read the executable's version resource.
        }
    }

    private void ChooseLanguage(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Primitives.ToggleButton { Tag: string code }) return;
        Run(() => SetLanguage(code, true));
        UpdateLanguage();
    }

    internal void SetLanguage(string code, bool persist)
    {
        var previous = UiText.Current.Code;
        UiText.Current.Select(code, persist);
        UpdateLanguage();
        if (previous != UiText.Current.Code) Refresh(Selection.Mod?.Name ?? Selection.Order?.Name);
    }

    private void ApplyFilter(string? preferred = null)
    {
        if (SearchBox is null || Library is null || CounterUnavailable()) return;
        var query = SearchBox.Text.Trim();
        bool Match(string? value) => (value ?? "").Contains(query, StringComparison.OrdinalIgnoreCase);
        var library = mods.Where(m => (!updatesOnly || page == 1 || m.UpdateMark == "⬆") && (page != 2 || m.Receipt is not null) && (!activeOnly || m.Enabled) &&
            (Match(m.Name) || Match(m.Author) || Match(m.Category) || Match(m.CategoryText) ||
             Match(m.Origin) || Match(m.OriginText) || m.Parts.Any(p => Match(p.Path)))).ToArray();
        var ordered = order.Where(r => Match(r.Name)).ToArray();
        var savedName = preferred ?? Selection.Mod?.Name ?? Selection.Order?.Name;
        Library.ItemsSource = library;
        Order.ItemsSource = ordered;
        Library.Visibility = page == 1 ? Visibility.Collapsed : Visibility.Visible;
        Order.Visibility = page == 1 ? Visibility.Visible : Visibility.Collapsed;
        UpdateFilter.Visibility = FilterActive.Visibility = page == 1 ? Visibility.Collapsed : Visibility.Visible;
        PageTitle.Text = T(page switch { 1 => "Ladereihenfolge", 2 => "Eigene Pakete", _ => "Mod-Bibliothek" });
        PageSubtitle.Text = page switch
        {
            1 => T("Aktive Mod-Ordner nach Priorität aufgelistet"),
            2 => T("Pakete, die mit dem ModManager installiert wurden"),
            _ => T("{0} Einträge  ·  {1} aktiv  ·  {2} aus Redux", mods.Length,
                mods.Count(m => m.Enabled), mods.Count(m => m.Origin == "Redux"))
        };
        var count = page == 1 ? ordered.Length : library.Length;
        EmptyMessage.Text = T(query.Length > 0 || updatesOnly && page != 1 ? "Keine passenden Einträge."
            : page == 2 ? "Ziehe ein ZIP, RAR oder 7z hierher oder wähle „Archiv hinzufügen“." : "Keine Einträge vorhanden.");
        EmptyMessage.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CountLabel.Text = T("{0} sichtbar", count);
        if (page == 1)
            Order.SelectedItem = ordered.FirstOrDefault(r => r.Name == savedName) ?? ordered.FirstOrDefault();
        else
            Library.SelectedItem = library.FirstOrDefault(m => m.Name == savedName)
                ?? library.FirstOrDefault();
        Detail();
    }

    private bool CounterUnavailable() => CountLabel is null || Footer is null;

    private void ChangePage(int value, Button nav)
    {
        page = value;
        foreach (var b in new[] { NavAll, NavOrder, NavLocal }) b.Tag = b == nav ? "selected" : "idle";
        ApplyFilter();
    }

    private void ShowAll(object sender, RoutedEventArgs e) => ChangePage(0, NavAll);
    private void ShowOrder(object sender, RoutedEventArgs e) => ChangePage(1, NavOrder);
    private void ShowLocal(object sender, RoutedEventArgs e) => ChangePage(2, NavLocal);
    private void SearchChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
    private void RefreshClicked(object sender, RoutedEventArgs e) => Refresh(Selection.Mod?.Name);
    private void SelectionChanged(object sender, SelectionChangedEventArgs e) => Detail();
    private void OrderSelected(object sender, SelectionChangedEventArgs e) => Detail();
    private void LibrarySizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (NameColumn is null || CategoryColumn is null) return;
        const double minName = 194;
        const double minCategory = 124;
        var fixedWidth = Library.Columns.Where(c => c != NameColumn && c != CategoryColumn).Sum(c => c.Width.Value);
        var extra = Math.Max(0, e.NewSize.Width - fixedWidth - minName - minCategory - 19);
        ResizeDefaultColumn(NameColumn, minName + extra * .65, ref autoNameWidth);
        ResizeDefaultColumn(CategoryColumn, minCategory + extra * .35, ref autoCategoryWidth);
    }

    private void OrderSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (OrderNameColumn is not null)
            ResizeDefaultColumn(OrderNameColumn, Math.Max(252, e.NewSize.Width - 244), ref autoOrderNameWidth);
    }

    private static void ResizeDefaultColumn(DataGridColumn column, double width, ref double? lastAutomaticWidth)
    {
        // A manually adjusted column keeps its width when the window is resized.
        if (lastAutomaticWidth is { } last && (!column.Width.IsAbsolute || Math.Abs(column.Width.Value - last) > .5)) return;
        column.Width = width;
        lastAutomaticWidth = width;
    }
    private void ToggleFilter(object sender, RoutedEventArgs e)
    {
        activeOnly = !activeOnly;
        FilterActive.Content = T("Nur aktive") + (activeOnly ? " ✓" : "");
        ApplyFilter();
    }

    private void Detail()
    {
        if (DetailName is null || Library is null || Order is null) return;
        var (item, position) = Selection;
        var mod = page == 1 ? null : item;
        var row = page == 1 ? position : null;
        var owned = mod?.Receipt is not null;
        DetailName.Text = mod?.DisplayName ?? row?.Name ?? T("Keine Auswahl");
        DetailMeta.Text = mod is not null
            ? string.Join("  ·  ", new[] { mod.OriginText, mod.Status, mod.Version, mod.Author }.Where(v => v.Length > 0))
            : row is not null ? $"{row.OriginText}  ·  {T("Aktiv")}" : "";
        DetailArchive.Text = mod?.ArchiveName is { Length: > 0 } archive ? T("Archiv: {0}", archive) : "";
        DetailArchive.Visibility = DetailArchive.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        DetailNote.Text = mod is null ? "" : mod.Removed ? T("Das Paket wurde aus dem Spiel entfernt und kann wiederhergestellt werden.")
            : !owned && !mod.CanToggle ? T("Bestand wird angezeigt. Dateiverwaltung bleibt bei der bisherigen Quelle.") : "";
        DetailNote.Visibility = DetailNote.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ToggleButton.Content = T(mod?.Removed == true ? "Wiederherstellen" : mod?.Enabled == true ? "Deaktivieren" : "Aktivieren");
        ToggleButton.Visibility = mod is { CanToggle: true } or { Removed: true } ? Visibility.Visible : Visibility.Collapsed;
        FolderButton.Visibility = mod is { Removed: false } && mod.Parts.Any(p => p.Kind != "Taste") || row?.Origin == "Spielordner"
            ? Visibility.Visible : Visibility.Collapsed;
        FilesButton.Visibility = NexusButton.Visibility = NexusAddress(mod) is not null ? Visibility.Visible : Visibility.Collapsed;
        UpdateNexusCard(mod);
        UpdateButton.Visibility = owned ? Visibility.Visible : Visibility.Collapsed;
        RemoveButton.Content = T(mod?.Removed == true ? "Endgültig entfernen" : "Deinstallieren");
        RemoveButton.Visibility = owned || mod?.CanRemove == true || mod is { Removed: true, ExistingKey: not null }
            ? Visibility.Visible : Visibility.Collapsed;
        PriorityBox.Text = (mod?.Priority ?? row?.Priority)?.ToString() ?? "";
        PriorityBox.IsEnabled = PriorityButton.IsEnabled = mod is { Removed: false } &&
            mod.Folders.Any(n => !n.StartsWith('~')) || row?.Origin == "Spielordner";
        var parts = mod?.Parts ?? (row?.Origin == "Spielordner" ? [new Component($"mods/{row.Name}", "data")] : []);
        PartsTitle.Text = T("Bestandteile") + (parts.Length == 0 ? "" : $" · {parts.Length}");
        PartsList.ItemsSource = parts.Take(30).Select(p => p with
        {
            Kind = T(p.Path.EndsWith("/input.settings.txt", StringComparison.OrdinalIgnoreCase) ? "Tastenbelegung · Vorlage" :
                p.Kind switch { "data" or "mods" => "Mod", "bin" => "Spiel-Datei", "menu" => "Mod-Menü", "ini" => "Einstellung", "dlc" => "DLC", _ => p.Kind })
        }).Concat(parts.Length > 30 ? [new Component(T("{0} weitere Dateien", parts.Length - 30), T("Umfang"))] : []);
    }

    private void OpenNexus(object sender, RoutedEventArgs e)
    {
        if (NexusAddress(Selection.Mod) is { } uri)
            Run(() => Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }));
    }

    private void OpenFolder(object sender, RoutedEventArgs e)
    {
        var (mod, row) = Selection;
        var relative = page == 1 ? $"mods/{row?.Name}" : mod?.Parts.FirstOrDefault(p => p.Kind != "Taste")?.Path;
        if (relative is null) return;
        Run(() =>
        {
            var root = Path.GetFullPath(engine.Where.Game);
            var path = Path.GetFullPath(Path.Combine(root, relative));
            if (!path.StartsWith(root.TrimEnd('\\') + '\\', StringComparison.OrdinalIgnoreCase))
                throw new IOException(T("Der Pfad liegt außerhalb des Spielordners."));
            path = Directory.Exists(path) ? path : Path.GetDirectoryName(path)!;
            if (!Directory.Exists(path)) throw new IOException(T("Der Dateiort ist derzeit nicht vorhanden."));
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        });
    }

    private void LaunchGame(object sender, RoutedEventArgs e) { if (engine.Hunting) OpenHunt(sender,e); else Run(() => Launch(engine.Where.Exe)); }
    private void OpenMerger(object sender, RoutedEventArgs e) { if (!HuntBlock()) Run(() => Launch(engine.Where.Merger,
        "Bitte Script Merger unter „Pfade und Import“ auswählen.")); }

    private static void Launch(string path, string error = "Die Spiel-EXE wurde nicht gefunden.")
    {
        if (!File.Exists(path)) throw new IOException(T(error));
        Process.Start(new ProcessStartInfo(path) { WorkingDirectory = Path.GetDirectoryName(path)!, UseShellExecute = true });
    }

    private void OpenArchive(object sender, RoutedEventArgs e) => PickArchive();
    private void UpdateMod(object sender, RoutedEventArgs e) => PickArchive(Selection.Mod?.Receipt);
    private void PickArchive(string? receipt = null)
    {
        var picker = new OpenFileDialog { Filter = T("Mod-Archiv (*.zip, *.rar, *.7z)") + "|*.zip;*.rar;*.7z", Title = T(receipt is null ? "Mod-Archiv auswählen" : "Archiv für das Update auswählen") };
        if (picker.ShowDialog(this) == true) ImportWithLinks(picker.FileName,receipt);
    }

    private void ImportWithLinks(string path,string? receipt=null)
    {
        var assigned=mods.Where(m=>m.Receipt!=null && m.NexusModId.HasValue)
            .ToDictionary(m=>m.Receipt!,m=>m.NexusModId!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _ = PlanAndApply(()=>engine.ImportArchive(path,receipt,assigned),archivePath:path);
    }

    private void LibraryDragOver(object sender, DragEventArgs e)
    {
        e.Effects = !busy && IsArchiveDrop(e) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private static bool IsArchiveDrop(DragEventArgs e) => e.Data.GetData(DataFormats.FileDrop) is string[] files &&
        files.Length == 1 && Engine.IsModArchive(files[0]);
    private void LibraryDrop(object sender, DragEventArgs e)
    {
        if (!busy && IsArchiveDrop(e) && e.Data.GetData(DataFormats.FileDrop) is string[] files)
            ImportWithLinks(files[0]);
        e.Handled = true;
    }

    private void ToggleMod(object sender, RoutedEventArgs e)
    {
        if (Selection.Mod is { } mod) ToggleMod(mod);
    }

    private void ToggleModFromCheckBox(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: ModRow mod } box) return;
        // The displayed state tracks the library until a confirmed change is applied.
        box.SetCurrentValue(CheckBox.IsCheckedProperty, (bool?)mod.Enabled);
        if (busy || !mod.CanToggle) return;
        Library.SelectedItem = mod;
        ToggleMod(mod);
    }

    private void ToggleMod(ModRow mod)
    {
        if (!mod.CanToggle && !mod.Removed) return;
        var action = mod.Removed ? ExistingAction.Restore : ExistingAction.Toggle;
        var question = mod.Removed ? null : mod.Enabled ? "Wirklich deaktivieren?" : "Wirklich aktivieren?";
        var button = mod.Enabled ? "Deaktivieren" : "Aktivieren";
        if (mod.Receipt is { } receipt)
            _ = PlanAndApply(() => engine.ChangePackage(receipt, false), question, button);
        else if (mod.ExistingKey is { } key)
            _ = PlanAndApply(() => engine.ChangeExisting(key, action), question, button);
    }

    private void RemoveMod(object sender, RoutedEventArgs e)
    {
        if (Selection.Mod is { Removed: true, ExistingKey: { } forgotten })
            _ = PlanAndApply(() => engine.ChangeExisting(forgotten, ExistingAction.Forget),
                "Eintrag endgültig entfernen? Die Wiederherstellung ist danach nicht mehr möglich.", "Endgültig entfernen");
        else if (Selection.Mod?.Receipt is { } id) _ = PlanAndApply(() => engine.ChangePackage(id, true));
        else if (Selection.Mod is { CanRemove: true, ExistingKey: { } key })
            _ = PlanAndApply(() => engine.ChangeExisting(key, ExistingAction.Remove));
    }

    private void SetPriority(object sender, RoutedEventArgs e)
    {
        var value = PriorityBox.Text.Trim();
        if (value.Length > 0 && (!int.TryParse(value, out var priority) || priority < 0))
        {
            Footer.Text = T("Bitte eine nichtnegative Ganzzahl eingeben oder das Feld für Auto leeren.");
            return;
        }
        var (mod, row) = Selection;
        var folders = page == 1 ? row?.Origin == "Spielordner" ? [row.Name] : Array.Empty<string>()
            : mod?.Folders.Where(n => !n.StartsWith('~')).ToArray() ?? [];
        _ = PlanAndApply(() => engine.ChangeSettings(folders, "Priority", value.Length == 0 ? null : value));
    }

    private async Task PlanAndApply(Func<Plan> prepare, string? question = null, string? action = null, string? archivePath = null)
    {
        if (busy || HuntBlock()) return;
        busy = true;
        IsEnabled = false;
        Footer.Text = T("Dateien werden geprüft …");
        var selection = Selection.Mod?.Name;
        try
        {
            var plan = await Task.Run(prepare);
            IsEnabled = true;
            if (plan.Changes.Length == 0)
            {
                if (plan.Skipped is not null) Confirm(plan);
                Footer.Text = T(plan.Skipped is null ? "Keine Änderung erforderlich." : plan.Title);
                return;
            }
            var confirmed = Confirm(plan, question, action, Selection.Mod?.DisplayName);
            if (confirmed is null) { Footer.Text = T("Vorschau geschlossen."); return; }
            IsEnabled = false;
            Footer.Text = T("Änderung wird angewendet …");
            await Task.Run(() => engine.Apply(confirmed));
            Refresh(selection);
            Footer.Text = confirmed.RepairItems!=null && engine.ReportWriteFailed
                ? L("Reparatur abgeschlossen · Bericht nicht gespeichert","Repair completed · Report not saved","修复完成 · 记录未保存")
                : T("{0} · abgeschlossen", T(plan.Title));
        }
        catch (Exception ex)
        {
            IsEnabled = true;
            Report(ex, archivePath);
        }
        finally
        {
            IsEnabled = true;
            busy = false;
        }
    }

    private Window Dialog(string title, double width, double height)
    {
        var window = new Window
        {
            Title = T(title), Owner = this, Width = width, Height = height, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)Resources["Panel"], Foreground = (Brush)Resources["Ink"], FontFamily = FontFamily, FontSize = FontSize
        };
        window.Resources.MergedDictionaries.Add(Resources);
        WindowFrame.Attach(window);
        return window;
    }

    internal string? RadarImportStatus(Plan plan)
    {
        if (!plan.RadarCheckAttempted || plan.RadarOverlaps is { Length: > 0 }) return null;
        return plan.RadarOverlaps is null
            ? L("Mod-Radar: Prüfung nicht abgeschlossen. Die Installation bleibt deine Entscheidung.",
                "Mod Radar: Check could not be completed. You decide whether to install.",
                "模组雷达：未能完成检查。是否安装由你决定。")
            : L("Mod-Radar: Keine bestätigten gemeinsamen Funktionen gefunden. Nicht alle Mods und Funktionen sind erfasst; mögliche Konflikte sind damit nicht ausgeschlossen.",
                "Mod Radar: No confirmed shared features found. Not all mods and features are covered; possible conflicts are not ruled out.",
                "模组雷达：未发现已确认的共同功能。并非所有模组和功能均已收录，仍可能存在冲突。");
    }

    internal string ConfirmActionLabel(Plan plan, string? question = null, string? action = null)
    {
        if (plan.RemoveShared is not null) return T("Gemeinsame Dateien behalten");
        if (question is not null) return T(action!);
        if (plan.Overwrite) return T("Überschreiben");
        if (plan.Title == "Paket installieren")
            return T(plan.RadarOverlaps is { Length: > 0 } ? "Trotzdem installieren" : "Installieren");
        return T("Anwenden");
    }

    private Plan? Confirm(Plan plan, string? question = null, string? action = null, string? selection = null, Window? owner = null)
    {
        var window = Dialog(question ?? plan.Title, plan.RemoveShared is null ? 770 : 820, 490);
        if(owner!=null) window.Owner=owner;
        var layout = new DockPanel { Margin = new Thickness(18), LastChildFill = true };
        var title = new TextBlock { Text = question is not null ? T(question) : plan.Changes.Length == 0 ? T(plan.Title) : T("{0} · {1} Dateiänderungen", T(plan.Title), plan.Changes.Length), TextWrapping = TextWrapping.Wrap, FontSize = 21, Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(title, Dock.Top);
        layout.Children.Add(title);
        if (plan.Update is { } update)
        {
            var version = new TextBlock
            {
                Text = T("Version {0} → {1}", DisplayVersion(update.FromVersion), DisplayVersion(update.ToVersion)),
                Foreground = (System.Windows.Media.Brush)Resources["Copper"],
                FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12)
            };
            DockPanel.SetDock(version, Dock.Top);
            layout.Children.Add(version);
        }
        if (question is not null && selection is not null)
        {
            var name = new TextBlock { Text = selection, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
            DockPanel.SetDock(name, Dock.Top);
            layout.Children.Add(name);
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        var close = new Button { Content = T(plan.Changes.Length == 0 ? "Schließen" : "Abbrechen"), IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
        buttons.Children.Add(close);
        var selectedPlan = plan;
        var commit = new Button
        {
            Content = ConfirmActionLabel(plan, question, action),
            Style = (Style)Resources["Primary"]
        };
        commit.Click += (_, _) => window.DialogResult = true;
        if (plan.Changes.Length > 0) buttons.Children.Add(commit);
        if (plan.RemoveShared is { } removeShared)
        {
            var removeAll = new Button { Content = T("Auch gemeinsame Dateien löschen"), Margin = new Thickness(8, 0, 0, 0) };
            removeAll.Click += (_, _) =>
            {
                selectedPlan = removeShared;
                window.DialogResult = true;
            };
            buttons.Children.Add(removeAll);
        }
        layout.Children.Add(buttons);
        var preview = new TextBox
        {
            IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalContentAlignment = VerticalAlignment.Top,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Text = plan.Update is null ? string.Join(Environment.NewLine, plan.Changes.Select(c =>
                $"{T(c.After is null ? "Entfernen" : c.Before is null ? "Anlegen" : "Ändern")}    {c.Path}"))
                : UpdateFileSummary(plan.Changes.Where(change => plan.UpdateBackupFolder is null ||
                    !change.Path.StartsWith(plan.UpdateBackupFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)).ToArray())
        };
        if (plan.Title == "Endgültig entfernen")
            preview.Text = T("Nur der Wiederherstellungseintrag wird entfernt. Dateien im Spielordner und gemeinsame Dateien bleiben unverändert.");
        if (plan.Protected is { Length: > 0 })
            preview.Text += Environment.NewLine + Environment.NewLine + T("Geschützte Bestandteile") + Environment.NewLine +
                string.Join(Environment.NewLine, plan.Protected);
        if (plan.InstalledPackage is { } installed)
        {
            var message = plan.Overwrite ? T("Diese Mod ist bereits installiert. Möchtest du sie mit dem ausgewählten Archiv überschreiben?") :
                "";
            if (plan.Title == "Dateien dieser Mod sind bereits vorhanden.")
                message = T("Diese Dateien werden außerhalb der Werkstatt verwaltet.");
            preview.Text = (message.Length == 0 ? "" : message + Environment.NewLine + Environment.NewLine) + installed +
                Environment.NewLine + Environment.NewLine + preview.Text;
        }
        if (plan.UpdateBackupFolder is { } backup)
            preview.Text = T("Lokal geänderte Dateien werden vor dem Update gesichert und danach ersetzt.") +
                Environment.NewLine + string.Join(Environment.NewLine, plan.SavedLocalFiles ?? []) +
                Environment.NewLine + T("Sicherungsordner: {0}", backup) + Environment.NewLine + Environment.NewLine + preview.Text;
        else if (plan.SavedLocalFiles is { Length: > 0 })
            preview.Text = T("Lokale Änderungen werden für die Reaktivierung gesichert ({0})", plan.SavedLocalFiles.Length) +
                Environment.NewLine + string.Join(Environment.NewLine, plan.SavedLocalFiles) +
                Environment.NewLine + Environment.NewLine + preview.Text;
        if (plan.Skipped is { Length: > 0 })
            preview.Text = T("Wird nicht installiert ({0})", plan.Skipped.Length) + Environment.NewLine +
                string.Join(Environment.NewLine, plan.Skipped) + Environment.NewLine + Environment.NewLine + preview.Text;
        if (plan.SharedFiles is { Length: > 0 } shared)
            preview.Text = T("Andere Mods nutzen diese Dateien. Sie könnten ohne diese Dateien nicht mehr richtig funktionieren.") +
                Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, shared) +
                Environment.NewLine + Environment.NewLine + preview.Text;
        if (plan.RadarOverlaps is { Length: > 0 } overlaps)
            layout.Children.Add(RadarPreview(RadarGroup.Group(overlaps),
                L("Die aufgeführten Funktionen sind bereits vorhanden – unabhängig von ihrer Aktivierung. Andere Funktionen können unterschiedlich sein. Die Installation bleibt deine Entscheidung.",
                    "The listed features are already available, regardless of activation. Other features may differ. You decide whether to install.",
                    "下列功能已经存在，无论是否启用。其他功能可能不同。是否安装由你决定。"),preview.Text));
        else
        {
            if (RadarImportStatus(plan) is { } status)
            {
                var radarStatus = new TextBlock
                {
                    Text = status, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12),
                    Foreground = plan.RadarOverlaps is null ? (Brush)Resources["Copper"] : (Brush)Resources["Ink"]
                };
                DockPanel.SetDock(radarStatus, Dock.Top);
                layout.Children.Add(radarStatus);
            }
            layout.Children.Add(preview);
        }
        window.Content = layout;
        return window.ShowDialog() == true ? selectedPlan : null;
    }

    private void OpenPaths(object sender, RoutedEventArgs e)
    {
        if (HuntBlock()) return;
        var window = Dialog("Pfade und Import", 740, 410);
        var values = new List<TextBox>();
        var form = new StackPanel { Margin = new Thickness(18) };
        void Field(string label, string value, bool file = false)
        {
            form.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 5) });
            var row = new DockPanel();
            var choose = new Button { Content = T("Auswählen"), Margin = new Thickness(7, 0, 0, 0) };
            DockPanel.SetDock(choose, Dock.Right);
            row.Children.Add(choose);
            var field = new TextBox { Text = value, MinHeight = 32 };
            row.Children.Add(field);
            values.Add(field);
            choose.Click += (_, _) =>
            {
                if (file)
                {
                    var dialog = new OpenFileDialog { Filter = T("Anwendung (*.exe)") + "|*.exe" };
                    if (dialog.ShowDialog(window) == true) field.Text = dialog.FileName;
                }
                else
                {
                    var dialog = new OpenFolderDialog { Title = label };
                    if (Directory.Exists(field.Text)) dialog.InitialDirectory = field.Text;
                    if (dialog.ShowDialog(window) == true) field.Text = dialog.FolderName;
                }
            };
            form.Children.Add(row);
        }
        Field(T("Spielordner"), engine.Where.Game);
        Field(T("Ordner mit mods.settings"), engine.Where.Settings);
        Field(T("Redux-Ordner mit installed.xml (optional)"), engine.Where.Redux);
        Field(T("Script Merger Remastered (optional)"), engine.Where.Merger, true);
        var save = new Button { Content = T("Speichern und einlesen"), Style = (Style)Resources["Primary"],
            HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        form.Children.Add(save);
        save.Click += (_, _) =>
        {
            try
            {
                string Value(int i) => values[i].Text.Trim().Trim('"');
                var paths = new Locations(Path.GetFullPath(Value(0)), Path.GetFullPath(Value(1)), Value(2), Value(3));
                if (!File.Exists(paths.Exe)) throw new IOException(T("Im Spielordner fehlt bin\\x64_dx12\\witcher3.exe."));
                if (!Directory.Exists(paths.Settings)) throw new IOException(T("Der gewählte Ordner für mods.settings ist nicht vorhanden."));
                if (paths.Redux.Length > 0 && !File.Exists(Path.Combine(paths.Redux, "installed.xml"))) throw new IOException(T("Im Redux-Ordner fehlt installed.xml."));
                if (paths.Merger.Length > 0 && !File.Exists(paths.Merger)) throw new IOException(T("Die gewählte Script-Merger-Datei fehlt."));
                Directory.CreateDirectory(Path.GetDirectoryName(Preferences)!);
                File.WriteAllText(Preferences, JsonSerializer.Serialize(paths));
                engine = new Engine(paths, Engine.StateFor(paths.Game));
                window.DialogResult = true;
                Refresh();
            }
            catch (Exception ex) { MessageBox.Show(window, ex.Message, T("Pfad prüfen"), MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        window.Content = form;
        window.ShowDialog();
    }

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception ex) { Report(ex); }
    }

    private static string DisplayVersion(string version) => string.IsNullOrWhiteSpace(version) ? "—" : version;

    private static string UpdateFileSummary(Change[] changes)
    {
        string[][] groups = [
            changes.Where(c => c.Before is null).Select(c => c.Path).ToArray(),
            changes.Where(c => c.Before is not null && c.After is not null).Select(c => c.Path).ToArray(),
            changes.Where(c => c.After is null).Select(c => c.Path).ToArray()
        ];
        string[] labels = ["Neue Dateien ({0})", "Ersetzte Dateien ({0})", "Entfernte Dateien ({0})"];
        return string.Join(Environment.NewLine + Environment.NewLine, groups.Select((paths, i) =>
            T(labels[i], paths.Length) + (paths.Length > 0 ? Environment.NewLine + string.Join(Environment.NewLine, paths) : "")));
    }

    private const string SupportEmail = "odsystemsupport@gmail.com";

    private static string SupportMailto(string? report = null)
    {
        var subject = Uri.EscapeDataString(T("ModManager² – Fehlermeldung"));
        var body = string.IsNullOrEmpty(report) ? "" : "&body=" + Uri.EscapeDataString(report);
        return $"mailto:{SupportEmail}?subject={subject}{body}";
    }

    private static void OpenSupportDraft(TextBlock status, string? report = null)
    {
        try
        {
            Process.Start(new ProcessStartInfo(SupportMailto(report)) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            status.Text = T("Der E-Mail-Entwurf konnte nicht geöffnet werden.");
        }
    }

    private void OpenSupport(object sender, RoutedEventArgs e)
    {
        var dialog = Dialog("Info & Support", 510, 325);
        var form = new StackPanel { Margin = new Thickness(18) };
        form.Children.Add(new TextBlock
        {
            Text = T("Support und Fehler melden"), FontWeight = FontWeights.SemiBold, FontSize = 21,
            Margin = new Thickness(0, 0, 0, 12)
        });
        form.Children.Add(new TextBox { Text = SupportEmail, IsReadOnly = true, Margin = new Thickness(0, 0, 0, 10) });
        form.Children.Add(new TextBlock
        {
            Text = T("Schick den Fehlerbericht und beschreibe kurz, wie sich der Fehler wiederholen lässt."),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10)
        });
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        form.Children.Add(status);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var email = new Button { Content = T("E-Mail-Entwurf öffnen"), Margin = new Thickness(0, 0, 8, 0) };
        email.Click += (_, _) => OpenSupportDraft(status);
        buttons.Children.Add(email);
        var close = new Button { Content = T("Schließen"), IsCancel = true, IsDefault = true, Style = (Style)Resources["Primary"] };
        close.Click += (_, _) => dialog.Close();
        buttons.Children.Add(close);
        form.Children.Add(buttons);
        dialog.Content = form;
        dialog.ShowDialog();
    }

    private void Report(Exception ex, string? archivePath = null)
    {
        Footer.Text = ex.Message;
        var dialog = Dialog("Fehler", 760, 450);
        var form = new DockPanel { Margin = new Thickness(18) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        form.Children.Add(buttons);
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(status, Dock.Bottom);
        form.Children.Add(status);
        var contact = new TextBox { Text = SupportEmail, IsReadOnly = true, Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(contact, Dock.Top);
        form.Children.Add(contact);
        var copy = new Button { Content = T("Fehlerbericht kopieren"), Margin = new Thickness(0, 0, 8, 0) };
        var close = new Button { Content = T("Schließen"), IsCancel = true, IsDefault = true, Style = (Style)Resources["Primary"] };
        buttons.Children.Add(copy);
        var email = new Button { Content = T("E-Mail-Entwurf öffnen"), Margin = new Thickness(0, 0, 8, 0) };
        buttons.Children.Add(email);
        buttons.Children.Add(close);
        close.Click += (_, _) => dialog.Close();

        var version = App.DisplayVersion;
        var lines = new List<string> { $"ModManager² {version}" };
        if (GameVersion.Text.Length > 0) lines.Add(GameVersion.Text);
        if (GameVersion.ToolTip is string build) lines.Add(build);
        if (!string.IsNullOrWhiteSpace(archivePath)) lines.Add(T("Archiv: {0}", Path.GetFileName(archivePath)));
        lines.Add("");
        lines.Add($"{ex.GetType().Name}: {ex.Message}");
        var report = string.Join(Environment.NewLine, lines);
        email.Click += (_, _) => OpenSupportDraft(status, report);
        copy.Click += (_, _) =>
        {
            try { Clipboard.SetText(report); status.Text = T("Kopiert."); }
            catch (System.Runtime.InteropServices.ExternalException) { status.Text = T("Zwischenablage ist belegt."); }
        };
        form.Children.Add(new TextBox
        {
            Text = report, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalContentAlignment = VerticalAlignment.Top,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        });
        dialog.Content = form;
        dialog.ShowDialog();
    }
}

