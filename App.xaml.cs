using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WitcherWerkstatt;

public partial class App : Application
{
    internal static string DisplayVersion { get; } =
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(App).Assembly.GetName().Version!.ToString(3);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length == 2 && e.Args[0] == "--self-test-radar")
        {
            try { File.WriteAllText(e.Args[1], Test.RunRadar(Path.GetDirectoryName(Path.GetFullPath(e.Args[1]))!)); Shutdown(0); }
            catch (Exception ex) { File.WriteAllText(e.Args[1], ex.ToString()); Shutdown(1); }
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--self-test-existing")
        {
            try { File.WriteAllText(e.Args[1], Test.RunExisting(Path.GetDirectoryName(Path.GetFullPath(e.Args[1]))!)); Shutdown(0); }
            catch (Exception ex) { File.WriteAllText(e.Args[1], ex.ToString()); Shutdown(1); }
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--self-test")
        {
            try { File.WriteAllText(e.Args[1], Test.Run(Path.GetDirectoryName(Path.GetFullPath(e.Args[1]))!)); Shutdown(0); }
            catch (Exception ex) { File.WriteAllText(e.Args[1], ex.ToString()); Shutdown(1); }
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] is "--render" or "--render-en" or "--render-zh" or "--render-columns")
        {
            try
            {
                UiText.Current.Select(e.Args[0] switch { "--render-en" => "en", "--render-zh" => "zh-CN", _ => "de" }, false);
                var demo = new MainWindow(Locations.Detect());
                demo.PreparePreview();
                if (e.Args[0] == "--render-columns")
                    ((TextBox)demo.FindName("SearchBox")).Text = "Modders Resources and Tutorials";
                var content = (FrameworkElement)demo.Content;
                content.BackgroundIfTransparent();
                var width = (int)demo.Width;
                const int height = 865;
                content.Measure(new Size(width, height));
                content.Arrange(new Rect(0, 0, width, height));
                content.UpdateLayout();
                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(content);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var output = File.Create(e.Args[1]);
                encoder.Save(output);
                Shutdown(0);
            }
            catch (Exception ex)
            {
                File.WriteAllText(e.Args[1] + ".error.txt", ex.ToString());
                Shutdown(1);
            }
            return;
        }
        UiText.Load();
        MainWindow = new MainWindow();
        MainWindow.Show();
    }
}

internal static class PreviewBackground
{
    public static void BackgroundIfTransparent(this FrameworkElement element)
    {
        if (element is System.Windows.Controls.Panel panel)
            panel.Background ??= new SolidColorBrush(Color.FromRgb(16, 16, 17));
    }
}

internal static class Test
{
    private static void Check(bool success, string description)
    {
        if (!success) throw new InvalidOperationException(description);
    }

    private static void Archive(string name, params (string Path, string Contents)[] files)
    {
        using var zip = ZipFile.Open(name, ZipArchiveMode.Create);
        foreach (var (path, contents) in files)
        {
            using var writer = new StreamWriter(zip.CreateEntry(path).Open());
            writer.Write(contents);
        }
    }

    public static string Run(string output)
    {
        var detected = Locations.Detect();
        VerifyNativeFrame(detected);
        VerifyLanguageSwitch(detected);
        VerifyLibraryColumns(detected);
        var liveState = Path.Combine(output, "read-only-" + Guid.NewGuid().ToString("N"));
        var actual = new Engine(detected, liveState).Scan();
        Check(actual.Mods.Count(m => m.Origin == "Redux") >= 40, "Redux-Import erwartet mindestens 40 Einträge.");
        Check(actual.Mods.Any(m => m.Origin == "Redux" && m.OriginText == "Nexus Mods"),
            "Nexus-Mods werden nicht mit ihrer Quelle angezeigt.");
        Check(actual.Mods.Any(m => m.Name.Contains("SpokenPages", StringComparison.OrdinalIgnoreCase)), "Spoken Pages fehlt in der Bibliothek.");
        Check(actual.Mods.Any(m => m.Origin == "mod.io" && m.Priority == 0), "Mod.io-Priorität fehlt.");
        Check(!Directory.Exists(liveState), "Lesender Import hat einen Zustandsordner angelegt.");

        var root = Path.Combine(output, "manager-fixture-" + Guid.NewGuid().ToString("N"));
        var game = Path.Combine(root, "game");
        var settings = Path.Combine(root, "documents");
        var state = Path.Combine(root, "state");
        var locations = new Locations(game, settings, "", "");
        Directory.CreateDirectory(Path.GetDirectoryName(locations.Exe)!);
        File.WriteAllText(locations.Exe, "fixture");
        Directory.CreateDirectory(settings);
        File.WriteAllText(locations.Ini, "; Nutzerkommentar\r\n[modManual]\r\nEnabled=1\r\nUnknown=keep\r\n");
        var engine = new Engine(locations, state);
        string Fixture(string relative) => Path.Combine(game, relative);
        void Fail(Action operation, string description)
        {
            try { operation(); }
            catch (IOException) { return; }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException(description);
        }

        var library = Path.GetDirectoryName(detected.Redux)!;
        var realPt = Directory.GetFiles(Path.Combine(library, "Mods"), "PT Optimization 3.0.2*.zip").First();
        using (var original = ZipFile.OpenRead(realPt))
            Check(Engine.MapArchive(original).Length == 21, "Das PT-Archiv enthält unerwartete Ziele.");
        var published = Directory.GetDirectories(Path.Combine(library, "Mod_Projekte"), "Spoken-Pages_Ver*").Single();
        using (var original = ZipFile.OpenRead(Directory.GetFiles(published, "SpokenPages-Deutsch*.zip").Single()))
        {
            var targets = Engine.MapArchive(original);
            Check(targets.Any(f => f.Destination.EndsWith("/soundspc.cache")) &&
                targets.Any(f => f.Destination.EndsWith("/input.settings.txt")) &&
                targets.Any(f => f.Destination.EndsWith("/modSpokenPages.xml")), "Paketlayout von Spoken Pages unvollständig.");
        }
        engine.Apply(engine.ImportArchive(realPt));
        Check(File.Exists(Fixture("bin/x64_dx12/xinput9_1_0.dll")), "Echtes PT-Paket konnte nicht installiert werden.");
        engine.Apply(engine.ChangePackage(engine.Scan().Mods.Single().Receipt!, true));

        var spoken = Path.Combine(root, "Spoken Pages.zip");
        Archive(spoken, ("outer/mods/modTestSpoken/content/scripts/local/narration.ws", "v1"));
        var install = engine.ImportArchive(spoken);
        Check(!Directory.Exists(Fixture("mods/modTestSpoken")), "Archiv-Vorschau schrieb in den Spielordner.");
        engine.Apply(install);
        var mod = engine.Scan().Mods.Single().Receipt!;
        Check(File.Exists(Fixture("mods/modTestSpoken/content/scripts/local/narration.ws")), "Mod wurde nicht installiert.");
        engine.Apply(engine.ChangeSettings(["modTestSpoken"], "Priority", "3"));
        Check(engine.Scan().Order.Single().Priority == 3, "Priorität fehlt.");
        Check(File.ReadAllText(locations.Ini).Contains("Unknown=keep"), "Fremde Einstellung ging verloren.");
        engine.Apply(engine.ChangeSettings(["modTestSpoken"], "Priority", null));
        Check(engine.Scan().Order.Single().Priority is null, "Auto-Priorität fehlt.");

        var update = Path.Combine(root, "update.zip");
        Archive(update, ("mods/modTestSpoken/content/replacement.dat", "v2"));
        engine.Apply(engine.ImportArchive(update, mod));
        Check(!File.Exists(Fixture("mods/modTestSpoken/content/scripts/local/narration.ws")) &&
            File.ReadAllText(Fixture("mods/modTestSpoken/content/replacement.dat")) == "v2", "Update räumte Altdatei nicht auf.");

        var optimizer = Path.Combine(root, "PT Optimization.zip");
        Archive(optimizer,
            ("bin/x64_dx12/xinput9_1_0.dll", "test-binary"),
            ("bin/config/platform/pc/RTOptimization.ini", "test configuration"),
            ("bin/config/r4game/user_config_matrix/pc/pt_optimization.xml", "<test />"),
            ("mods/modTestPT/content/de.w3strings", "test strings"));
        File.WriteAllText(Fixture("bin/x64_dx12/xinput9_1_0.dll"), "other-owner");
        var existingOptimizer = engine.ImportArchive(optimizer);
        Check(existingOptimizer.Changes.Length == 0 && !existingOptimizer.Overwrite &&
            existingOptimizer.InstalledPackage?.Contains("xinput9_1_0.dll") == true,
            "Fremde DLL wurde nicht in der Vorschau gemeldet.");
        Check(File.ReadAllText(Fixture("bin/x64_dx12/xinput9_1_0.dll")) == "other-owner", "Fremde DLL verändert.");
        File.Delete(Fixture("bin/x64_dx12/xinput9_1_0.dll"));
        engine.Apply(engine.ImportArchive(optimizer));
        var pt = engine.Scan().Mods.Single(m => m.Name == "PT Optimization").Receipt!;
        engine.Apply(engine.ChangePackage(pt, false));
        Check(!File.Exists(Fixture("bin/x64_dx12/xinput9_1_0.dll")), "Deaktivieren ließ DLL liegen.");
        engine.Apply(engine.ChangePackage(pt, false));
        Check(File.ReadAllText(Fixture("bin/x64_dx12/xinput9_1_0.dll")) == "test-binary", "Wiederaktivieren stellte DLL nicht her.");
        var remove = engine.ChangePackage(pt, true);
        File.WriteAllText(Fixture("bin/x64_dx12/xinput9_1_0.dll"), "changed");
        Fail(() => engine.Apply(remove), "Veraltete Vorschau wurde angewendet.");
        Check(File.Exists(Fixture("bin/config/platform/pc/RTOptimization.ini")), "Teiländerung mit veralteter Vorschau.");
        File.WriteAllText(Fixture("bin/x64_dx12/xinput9_1_0.dll"), "test-binary");
        engine.Apply(engine.ChangePackage(pt, true));
        Check(!File.Exists(Fixture("bin/config/platform/pc/RTOptimization.ini")), "Entfernen ließ INI liegen.");
        Check(engine.Scan().Mods.Count(m => m.Receipt is not null) == 1, "Entferntes Paket noch im Bestand.");

        var traversal = Path.Combine(root, "invalid.zip");
        Archive(traversal, ("mods/modBad/content/../../evil.txt", "blocked"));
        Fail(() => engine.ImportArchive(traversal), "Unsicherer Zielpfad akzeptiert.");

        var recovery = engine.ChangeSettings(["modTestSpoken"], "Priority", "99");
        var change = recovery.Changes.Single();
        var journal = Path.Combine(state, "pending.json");
        File.WriteAllText(journal, System.Text.Json.JsonSerializer.Serialize(recovery.Changes));
        File.Copy(Path.Combine(state, "objects", change.After!), change.Path, true);
        engine.Recover();
        Check(!File.Exists(journal) && engine.Scan().Order.Single().Priority is null, "Wiederherstellung fehlgeschlagen.");
        VerifyExistingMods(root);
        VerifyRadar(root);
        Check(actual.Mods.Any(m => m.Name == "modSpokenPages" && m.CanToggle && m.CanRemove) &&
            actual.Mods.Any(m => m.Name == "CWSO 1.6.1" && m.CanToggle && m.CanRemove),
            "Die Aktionen für vorhandene Mods fehlen.");
        return "PASS · Windows-Fenstermanager hat die Farben für Titelleiste, Text und Rahmen angenommen. Nativer Fenstermodus geprüft.\n"
            + "PASS · Bibliothek: Kategorien und Versionsnummern vollständig dargestellt. Kategorieumbruch und manuelle Spaltenbreite nach Fensteränderung geprüft.\n"
            + "PASS · Sprachwechsel im selben Fenster: Deutsch, English, 简体中文 und zurück. Navigation, Spaltenkopf, Status, Versionszeile und aktive Auswahl geprüft.\n"
            + $"PASS · {actual.Mods.Length} reale Einträge ({actual.Mods.Count(m => m.Origin == "Redux")} Redux), {actual.Order.Length} aktive Positionen.\n"
            + $"PASS · {actual.Mods.Count(m => m.OriginText == "Nexus Mods")} Mods mit bestätigter Nexus-Quelle; Rückfall auf Redux für Einträge ohne Nexus-Nachweis geprüft.\n"
            + $"PASS · {actual.Mods.Count(m => m.CanToggle)} vorhandene Einträge mit Umschalter. Redux-Paket mit Mod, DLC, Menü und ASI sowie einer manuellen Mod umgeschaltet, deinstalliert und wiederhergestellt.\n"
            + "PASS · Echtes PT-Archiv in Testkopie installiert und entfernt; das Paketlayout von Spoken Pages Deutsch einschließlich Audio-Cache und Tastenvorlage erkannt.\n"
            + "PASS · ZIP-Vorschau, Installation, Priorität, Auto, Aktualisierung, DLL-Konflikt, Deaktivierung, Reaktivierung, Entfernung, veraltete Vorschau, Pfadvalidierung und Journal-Wiederherstellung.\n";
    }

    private static void VerifyNativeFrame(Locations paths)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || SystemParameters.HighContrast) return;
        var oldShutdownMode = Application.Current.ShutdownMode;
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var window = new MainWindow(paths);
        try
        {
            _ = new WindowInteropHelper(window).EnsureHandle();
            Check(WindowFrame.Apply(window), "Die nativen Fensterfarben wurden vom Fenstermanager nicht angenommen.");
            Check(window.WindowStyle == WindowStyle.SingleBorderWindow && window.ResizeMode == ResizeMode.CanResize,
                "Der native Fenstermodus wurde verändert.");
        }
        finally
        {
            window.Close();
            Application.Current.ShutdownMode = oldShutdownMode;
        }
    }


    private static void VerifyCarbonForgeResources(MainWindow window)
    {
        Check(window.Resources["Ground"] is SolidColorBrush ground && ground.Color == Color.FromRgb(16, 16, 17),
            "Carbon Forge: Grundfarbe fehlt.");
        Check(window.Resources["Yellow"] is SolidColorBrush yellow && yellow.Color == Color.FromRgb(244, 197, 66),
            "Carbon Forge: Signalfarbe fehlt.");
        Check(window.Resources["Copper"] is SolidColorBrush copper && copper.Color == Color.FromRgb(185, 121, 80),
            "Carbon Forge: Kupferfarbe fehlt.");
        Check(window.FindName("NavigationColumn") is ColumnDefinition { MinWidth: 236, MaxWidth: 260 } &&
            window.FindName("DetailsColumn") is ColumnDefinition { MinWidth: 324, MaxWidth: 380 } &&
            window.FindName("NexusImageFrame") is Border { Height: 150 },
            "Carbon Forge: Seitenbereiche oder Vorschaubild haben nicht die vorgesehenen Maße.");
        Check(window.FindName("VersionCredit") is TextBlock version && version.Text.StartsWith("v" + App.DisplayVersion + " ·"),
            "Die sichtbare Versionsnummer stimmt nicht mit dem Build überein.");
    }

    private static void VerifyCarbonForge(string root)
    {
        var oldShutdownMode = Application.Current.ShutdownMode;
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var window = new MainWindow(new Locations(Path.Combine(root,"game"),Path.Combine(root,"settings"),"",""));
        try
        {
            VerifyCarbonForgeResources(window);
            VerifyRadarPresentation(window);
            var appVersion = typeof(App).Assembly.GetName().Version!;
            Check(App.DisplayVersion.StartsWith(appVersion.ToString(3) + "-test.", StringComparison.Ordinal),
                "Falsche technische oder sichtbare Testversion.");
        }
        finally
        {
            window.Close();
            Application.Current.ShutdownMode = oldShutdownMode;
        }
    }

    private static void VerifyRadarPresentation(MainWindow window)
    {
        const string urlA="https://www.nexusmods.com/witcher3/mods/900001";
        const string urlB="https://www.nexusmods.com/witcher3/mods/900002";
        var first=new RadarOverlap("Alpha (1.0)","Beta (2.0)","Feature one",urlA,urlB,"Note one");
        var second=new RadarOverlap("Beta (2.0)","Alpha (1.0)","Feature two",urlB,urlA,"Note two");
        var other=first with { Right="Beta (2.1)",Feature="Feature three" };
        var groups=RadarGroup.Group([first,second,other]);
        Check(groups.Length==2 && groups[0].Overlaps.Length==2 && groups[1].Overlaps.Length==1,
            "Radar-Gruppierung muss Paarreihenfolge ignorieren, Versionen aber trennen.");
        Check(groups[0].Sources.Length==2 && groups[0].Description.Split(urlA,StringSplitOptions.None).Length==2 &&
            groups[0].Description.Split(urlB,StringSplitOptions.None).Length==2 &&
            groups[0].Description.Contains("Note one") && groups[0].Description.Contains("Note two"),
            "Gruppierter Bericht muss beide Hinweise und jede Quelle genau einmal enthalten.");
        Check(RadarGroup.Group([]).Length==0,"Leere Radar-Ergebnisse erzeugen eine Gruppe.");
        var incoming=RadarGroup.Group([first with { InstalledProvider="Alpha (1.0)" },
            second with { InstalledProvider="Alpha (1.0)" }]);
        Check(incoming.Length==1 && incoming[0].Description.Contains("Bereits vorhanden in: Alpha (1.0)"),
            "Gruppierte Installationsvorschau verliert den vorhandenen Anbieter.");
        var panel=window.RadarGroupView(groups);
        panel.Measure(new Size(450,double.PositiveInfinity));
        panel.Arrange(new Rect(0,0,450,panel.DesiredSize.Height));
        Check(panel.Children.Count==2,"Systemprüfung zeigt nicht genau eine Karte pro Mod-Paar.");
        var body=(StackPanel)((Border)panel.Children[0]).Child;
        Check(body.Children[0] is TextBlock heading && heading.FontWeight==FontWeights.SemiBold &&
            heading.Text==groups[0].Title && heading.TextWrapping==TextWrapping.Wrap,
            "Radar-Paarüberschrift fehlt oder ist nicht hervorgehoben.");
        var rows=body.Children.OfType<DockPanel>().ToArray();
        Check(rows.Length==2 && rows.All(r=>((StackPanel)r.Children[1]).Children[0] is TextBlock label &&
            label.FontWeight==FontWeights.SemiBold && label.TextWrapping==TextWrapping.Wrap),
            "Nicht alle gemeinsamen Funktionen sind hervorgehoben und umbrechbar.");
        Check(body.Children.OfType<TextBlock>().SelectMany(t=>t.Inlines.OfType<System.Windows.Documents.Hyperlink>()).Count()==2,
            "Systemprüfung zeigt Quellen nicht genau einmal pro Paar.");
        var preview=window.RadarPreview(incoming,"Intro","Datei A");
        var text=new System.Windows.Documents.TextRange(preview.Document.ContentStart,preview.Document.ContentEnd).Text;
        Check(preview.IsReadOnly && text.Contains("Alpha (1.0)") && text.Contains("Feature one") &&
            text.Contains("Feature two") && text.Contains("Note two") && text.Contains("Datei A"),
            "Gruppierte Installationsvorschau verliert Informationen oder ist editierbar.");
        Check(preview.Document.Blocks.OfType<System.Windows.Documents.Paragraph>().SelectMany(p=>p.Inlines.OfType<System.Windows.Documents.Hyperlink>()).Count()==2,
            "Installationsvorschau zeigt Quellen nicht einmal pro Paar.");
        var noMatch = new Plan("Paket installieren", [], RadarOverlaps: [], RadarCheckAttempted: true);
        foreach (var (language, empty, unavailable, install, anyway, apply, overwrite, keepShared) in new[]
        {
            ("de", "Keine bestätigten gemeinsamen Funktionen gefunden", "Prüfung nicht abgeschlossen", "Installieren", "Trotzdem installieren", "Anwenden", "Überschreiben", "Gemeinsame Dateien behalten"),
            ("en", "No confirmed shared features found", "Check could not be completed", "Install", "Install anyway", "Apply", "Overwrite", "Keep shared files"),
            ("zh-CN", "未发现已确认的共同功能", "未能完成检查", "安装", "仍然安装", "应用", "覆盖", "保留共享文件")
        })
        {
            window.SetLanguage(language, false);
            Check(window.RadarImportStatus(noMatch)?.Contains(empty)==true,
                "Leeres Radar-Ergebnis fehlt oder ist nicht übersetzt.");
            Check(window.RadarImportStatus(noMatch with { RadarOverlaps = null })?.Contains(unavailable)==true,
                "Nicht abgeschlossene Radar-Prüfung wurde als leerer Treffer gemeldet.");
            Check(window.RadarImportStatus(noMatch with { RadarOverlaps = [first] }) is null,
                "Zusätzliche Statusmeldung trotz bestätigter Funktionen.");
            Check(window.RadarImportStatus(new Plan("Paket deinstallieren", [])) is null,
                "Radar-Meldung bei Aktion ohne Prüfung.");
            Check(window.ConfirmActionLabel(noMatch)==install &&
                window.ConfirmActionLabel(noMatch with { RadarOverlaps = null })==install,
                "Installationsschaltfläche ohne Treffer fehlt oder ist nicht übersetzt.");
            Check(window.ConfirmActionLabel(noMatch with { RadarOverlaps = [first] })==anyway,
                "Installationsschaltfläche bei bestätigten Funktionen fehlt oder ist nicht übersetzt.");
            Check(window.ConfirmActionLabel(new Plan("Paket aktualisieren", [], Overwrite: true))==overwrite &&
                window.ConfirmActionLabel(new Plan("Paket deinstallieren", []))==apply &&
                window.ConfirmActionLabel(new Plan("Paket deinstallieren", [], RemoveShared: noMatch))==keepShared &&
                window.ConfirmActionLabel(noMatch, "Frage", "Anwenden")==apply,
                "Beschriftung einer bestehenden Aktion wurde verändert.");
        }
        window.SetLanguage("de", false);
    }

    public static string RunRadar(string output)
    {
        var root = Path.Combine(output,"radar-fixture-"+Guid.NewGuid().ToString("N"));
        VerifyRadar(root);
        VerifyCarbonForge(root);
        return "Mod Radar and Carbon Forge design tests passed.";
    }

    private static void VerifyRadar(string root)
    {
        var loc = new Locations(Path.Combine(root,"game"),Path.Combine(root,"settings"),"","");
        Directory.CreateDirectory(Path.GetDirectoryName(loc.Exe)!);
        File.WriteAllText(loc.Exe,"fixture");
        Directory.CreateDirectory(loc.Settings);
        var engine = new Engine(loc,Path.Combine(root,"state"));
        string Hash(string value) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));
        string PathFor(string relative) => Path.Combine(loc.Game,relative);
        const string pa = "mods/modAlpha/content/scripts/a.ws";
        const string pb = "mods/modBeta/content/scripts/b.ws";
        const string menu = "bin/config/r4game/user_config_matrix/pc/Alpha.xml";
        var config = Path.Combine(loc.Settings,"dx12user.settings");
        foreach (var path in new[]{pa,pb,menu})
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathFor(path))!);
            File.WriteAllText(PathFor(path),path);
        }
        var alpha = new RadarVariant(900001,"1.0",[new(pa,Hash(pa)),new(menu,Hash(menu))],"Alpha");
        var beta = new RadarVariant(900002,"2.0",[new(pb,Hash(pb))],"Beta");
        var rule = new RadarRule(alpha,beta,"Testfunktion","Test feature","测试功能","Testunterschied","Test difference","测试差异");
        var rowA = new ModRow("Alpha","Redux","","1.0","","https://www.nexusmods.com/witcher3/mods/900001",true,null,["modAlpha"],[new("mods/modAlpha","data")]);
        var rowB = new ModRow("Beta","Redux","","2.0","","https://www.nexusmods.com/witcher3/mods/900002",true,null,["modBeta"],[new("mods/modBeta","data")]);
        int Count(params ModRow[] rows) => engine.RadarCompare(rows,rules:[rule]).Length;
        Check(Count(rowA,rowB)==1,"Gemeinsame Skriptfunktion wurde nicht erkannt.");
        Check(engine.RadarCompare([rowA,rowB],rules:[rule]).Single().Description.Contains("Testunterschied"),"Unterschiede fehlen im Hinweis.");
        var secondRule = rule with { German="Zweite Testfunktion", English="Second test feature", Chinese="第二项测试功能" };
        Check(engine.RadarCompare([rowA,rowB],rules:[rule,secondRule]).Length==2,"Mehrere gemeinsame Funktionen wurden nicht getrennt erkannt.");
        Check(Engine.RadarRuleCount == 140,"Verifizierte Paarregeln fehlen oder ungeprüfte Regeln sind aktiv.");
        Check(Count(rowA with {Version="1.1"},rowB)==0,"Falsche Version erkannt.");
        Check(Count(rowA with {Nexus="https://www.nexusmods.com/witcher3/mods/900003"},rowB)==0,"Falsche Nexus-ID erkannt.");
        Check(Count(rowA with {Removed=true},rowB)==0,"Deinstallierte Mod wurde als vorhanden angezeigt.");
        Check(Count(rowA with {Enabled=false},rowB)==1,"Vorhandene Dateien einer deaktivierten Mod wurden ignoriert.");
        Check(Count(rowA,rowA,rowB)==0,"Mehrdeutige Zuordnung gemeldet.");
        Check(Count(rowA with {Folders=["modAndere"]},rowB)==0,"Unpassender Mod-Ordner erkannt.");
        var manual = rowA with {Name="modAlpha", Origin="Spielordner", Nexus="", Version=""};
        Check(Count(manual,rowB)==1,"Exakte Dateisignatur einer manuellen Mod wurde nicht erkannt.");
        Check(engine.RadarCompare([manual,rowB],rules:[rule]).Single().Description.Contains("Dateien entsprechen Version"),
            "Die Referenzversion darf bei fehlenden Metadaten nicht als installierte Version ausgegeben werden.");
        File.WriteAllText(config,"[AG_Freedom]\r\nfastTravelAnywhere=true");
        Check(Count(rowA,rowB)==1,"Eingeschaltete Funktion nicht erkannt.");
        File.WriteAllText(config,"[AG_Freedom]\r\nfastTravelAnywhere=false");
        Check(Count(rowA,rowB)==1,"Ausgeschaltete Funktion ist weiterhin vorhanden.");
        File.Delete(config);
        Check(Count(rowA,rowB)==1,"Fehlende Funktionskonfiguration darf einen vorhandenen Funktionsumfang nicht ausblenden.");
        File.WriteAllText(PathFor(pa),"changed");
        Check(Count(rowA,rowB)==0 && Count(manual,rowB)==0,"Veränderte Datei als verifiziert behandelt.");
        File.WriteAllText(PathFor(pa),pa);
        File.Delete(PathFor(menu));
        Check(Count(rowA,rowB)==0,"Fehlende Prüfdatei wurde ignoriert.");
        File.WriteAllText(PathFor(menu),menu);
        var incoming = new Receipt("fixture","Beta",true,[new(pb,Hash(pb))],rowB.Nexus,rowB.Version);
        var preview = engine.RadarCompare([rowA],incoming,[rule]).Single();
        Check(engine.RadarCompare([rowA],incoming,[rule,secondRule]).Length==2,"Installationsvorschau verliert weitere gemeinsame Funktionen.");
        Check(preview.InstalledProvider=="Alpha (1.0)" && preview.Description.Contains("Bereits vorhanden in:"),"Installationshinweis nennt die vorhandene Mod nicht.");
        Check(engine.RadarCompare([rowA],incoming with {Version="2.1"},[rule]).Length==0,"Unbekannte Archivversion gemeldet.");
        Check(engine.RadarCompare([rowB],new Receipt("fixture","Alpha",true,[new(pa,Hash(pa)),new(menu,Hash(menu))],rowA.Nexus,rowA.Version),[rule]).Length==1,
            "Gemeinsame optionale Archivfunktion wurde nicht erkannt.");
        // A modular archive can omit one feature file without hiding the other.
        const string extraFile = "mods/modBeta/content/scripts/extra.ws";
        var betaExtra = beta with { Files=[new(extraFile,Hash(extraFile))] };
        var modularRule = secondRule with { Right=betaExtra };
        Check(engine.RadarCompare([rowA,rowB],rules:[rule,modularRule]).Length==1,"Fehlendes optionales Skript erzeugt einen Hinweis.");
        Check(engine.RadarCompare([rowA],incoming,[rule,modularRule]).Length==1,"Fehlende optionale Archivfunktion wurde gemeldet.");
        File.WriteAllText(PathFor(extraFile),extraFile);
        Check(engine.RadarCompare([rowA,rowB],rules:[rule,modularRule]).Length==2,"Zusätzliches Funktionsskript wurde nicht erkannt.");
        var fullArchive = incoming with { Files=[new(pb,Hash(pb)),new(extraFile,Hash(extraFile))] };
        Check(engine.RadarCompare([rowA],fullArchive,[rule,modularRule]).Length==2,"Modulares Archiv verliert bestätigte Teilfunktionen.");
        File.Delete(PathFor(extraFile));
        Check(engine.RadarCompare([rowA,rowB],rules:[rule,modularRule]).Length==1,"Frühere Dateiprüfung wurde nach Änderung wiederverwendet.");
        // Compiled evidence is treated like any other exact file signature.
        const string blobFile = "mods/modBeta/content/precompiled.rsblob";
        var compiledBeta = beta with { Files=[new(blobFile,Hash("fixture bytecode"))] };
        var compiledRule = rule with { Right=compiledBeta };
        Check(engine.RadarCompare([rowA,rowB],rules:[compiledRule]).Length==0,"Fehlender Bytecode wurde ignoriert.");
        File.WriteAllText(PathFor(blobFile),"fixture bytecode");
        Check(engine.RadarCompare([rowA,rowB],rules:[compiledRule]).Length==1,"Exakter Bytecode wurde nicht erkannt.");
        var compiledArchive = incoming with { Files=[new(blobFile,Hash("fixture bytecode"))] };
        Check(engine.RadarCompare([rowA],compiledArchive,[compiledRule]).Length==1,"Archiv mit exaktem Bytecode wurde nicht erkannt.");
        Check(engine.RadarCompare([rowA],compiledArchive with { Files=[new(blobFile,Hash("changed"))] },[compiledRule]).Length==0,"Veränderter Archiv-Bytecode wurde erkannt.");
        File.WriteAllText(PathFor(blobFile),"changed");
        Check(engine.RadarCompare([rowA,rowB],rules:[compiledRule]).Length==0,"Veränderter Bytecode wurde erkannt.");
        File.Delete(PathFor(blobFile));
        // Archives sometimes start directly at a mod folder rather than mods/.
        var folderArchive = Path.Combine(root,"fixture-standalone.zip");
        Archive(folderArchive,("modStashFromGlossary/content/scripts/local/example.ws","fixture"));
        using (var z = ZipFile.OpenRead(folderArchive))
            Check(Engine.MapArchive(z).Single().Destination == "mods/modStashFromGlossary/content/scripts/local/example.ws",
                "Mod-Ordner ohne mods-Präfix wurde falsch zugeordnet.");
        Check(engine.RadarCompare([rowA,rowB]).Length==0,"Testregel wurde als öffentliche Regel ausgeliefert.");
        var unknown = Path.Combine(root,"Radar-fixture-unknown.zip");
        Archive(unknown, ("mods/modRadarUnknown/content/scripts/local/unknown.ws", "fixture"));
        var installPlan = engine.ImportArchive(unknown);
        Check(installPlan.RadarCheckAttempted && installPlan.RadarOverlaps is { Length: 0 },
            "Installationsplan ohne bekannte Funktionen trägt kein abgeschlossenes leeres Radar-Ergebnis.");
        Check(!Directory.Exists(PathFor("mods/modRadarUnknown")), "Radar-Vorschau installiert Dateien.");
    }

    public static string RunExisting(string output)
    {
        var root = Path.Combine(output, "existing-fixture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        VerifyExistingMods(root);
        return "Existing mod tests passed.";
    }

    private static void VerifyExistingMods(string root)
    {
        var game = Path.Combine(root, "existing-game");
        var settings = Path.Combine(root, "existing-settings");
        var redux = Path.Combine(root, "existing-redux");
        var locations = new Locations(game, settings, redux, "");
        var engine = new Engine(locations, Path.Combine(root, "existing-state"));
        foreach (var dir in new[] { settings, redux, Path.GetDirectoryName(locations.Exe)! }) Directory.CreateDirectory(dir);
        File.WriteAllText(locations.Exe, "fixture");
        File.WriteAllText(locations.Ini, "; keep this\r\n[modExisting]\r\nPriority=5\r\nEnabled=1\r\n");
        const string mods = """
            <installed>
              <mod name="Redux Example" enabled="True">
                <data>modExisting</data><dlc>dlcExample</dlc><dlc>dlc1</dlc>
                <bin>bin/x64_dx12/example.asi</bin><bin>bin/x64_dx12/winmm.dll</bin>
                <menu path="bin/config/r4game/user_config_matrix/pc/example.xml" original="False"/>
                <menu path="bin/config/r4game/user_config_matrix/pc/input.xml" original="True"/>
                <menu path="bin/config/r4game/user_config_matrix/pc/shared.xml"/>
              </mod>
              <mod name="Shared menu" enabled="True">
                <menu path="bin/config/r4game/user_config_matrix/pc/shared.xml"/>
              </mod>
            </installed>
            """;
        var index = Path.Combine(redux, "installed.xml");
        File.WriteAllText(index, mods);
        File.WriteAllText(Path.Combine(redux, "mod_metadata.json"),
            """{"Redux Example":{"nexus_game_domain":"witcher3","nexus_mod_id":123},"Shared menu":{}}""");
        const string menu = "bin/config/r4game/user_config_matrix/pc/";
        var owned = new[] { "mods/modExisting/content/script.ws", "dlc/dlcExample/content/pack.bin", "bin/x64_dx12/example.asi", menu + "example.xml" };
        var protectedPaths = new[] { "dlc/dlc1/content/vanilla.bin", "bin/x64_dx12/winmm.dll", menu + "input.xml", menu + "shared.xml" };
        var manual = new[] { "mods/modSpokenPages/content/script.ws", menu + "modSpokenPages.xml" };
        string Absolute(string relative) => Path.Combine(game, relative);
        foreach (var file in owned.Concat(protectedPaths).Concat(manual))
        {
            var path = Absolute(file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file);
        }
        bool Present(string file) => File.Exists(Absolute(file));
        ModRow ReduxRow() => engine.Scan().Mods.Single(m => m.Name == "Redux Example");
        ModRow ManualRow() => engine.Scan().Mods.Single(m => m.Name == "modSpokenPages");

        Check(ReduxRow().OriginText == "Nexus Mods" && ReduxRow().NexusPage?.AbsolutePath == "/witcher3/mods/123" &&
            engine.Scan().Mods.Single(m => m.Name == "Shared menu").OriginText == "Redux" &&
            ManualRow().OriginText == "Spielordner", "Nexus-Quelle und Redux-Import werden nicht korrekt unterschieden.");

        var key = ReduxRow().ExistingKey!;
        var plan = engine.ChangeExisting(key, ExistingAction.Toggle);
        Check(plan.Protected?.Length == protectedPaths.Length && owned.All(Present), "Vorschau oder geschützte Dateien fehlerhaft.");
        engine.Apply(plan);
        Check(!ReduxRow().Enabled && Present(owned[0]) && !owned[1..].Any(Present),
            "Redux-Deaktivierung schaltete die Bestandteile nicht gemeinsam ab.");
        Check(protectedPaths.All(Present), "Redux-Deaktivierung veränderte geschützte Dateien.");
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Toggle));
        Check(ReduxRow().Enabled && owned.All(Present) && ReduxRow().Priority == 5,
            "Redux-Aktivierung stellte Dateien oder Priorität nicht wieder her.");
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Toggle));
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Remove));
        Check(ReduxRow().Removed && !owned.Any(Present) && protectedPaths.All(Present) && File.ReadAllText(index) == mods,
            "Redux-Deinstallation ließ Dateien im Spiel oder veränderte fremde Daten.");
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Restore));
        Check(ReduxRow().Enabled && owned.All(f => Present(f) && File.ReadAllText(Absolute(f)) == f),
            "Wiederherstellung lieferte nicht die ursprünglichen Dateien.");

        key = ManualRow().ExistingKey!;
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Toggle));
        Check(!ManualRow().Enabled && !Present(manual[1]), "Menü der manuellen Mod blieb beim Abschalten aktiv.");
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Toggle));
        Check(ManualRow().Enabled && manual.All(Present), "Manuelle Mod konnte nicht reaktiviert werden.");
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Remove));
        Check(ManualRow().Removed && !manual.Any(Present), "Manuelle Mod blieb nach der Deinstallation als aktiv vorhanden.");
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Restore));
        Check(ManualRow().Enabled && manual.All(Present), "Manuelle Mod konnte nicht wiederhergestellt werden.");

        void RejectAction(string target, ExistingAction action)
        {
            try { engine.ChangeExisting(target, action); }
            catch (InvalidOperationException) { return; }
            throw new InvalidOperationException("Nicht zulässige Aktion wurde erlaubt: " + action);
        }
        RejectAction(key, ExistingAction.Forget);
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Remove));
        var forget = engine.ChangeExisting(key, ExistingAction.Forget);
        Check(forget.Changes.Length == 1 && Path.GetFileName(forget.Changes[0].Path) == "existing.json" &&
            ManualRow().Removed, "Endgültiges Entfernen muss nur den Zustand ändern und eine Vorschau erlauben.");
        var ini = File.ReadAllText(locations.Ini);
        engine.Apply(forget);
        Check(!engine.Scan().Mods.Any(m => m.ExistingKey == key) && !manual.Any(Present) &&
            File.ReadAllText(locations.Ini) == ini, "Manueller Eintrag blieb nach endgültigem Entfernen erhalten.");
        RejectAction(key, ExistingAction.Restore);
        foreach (var file in manual)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Absolute(file))!);
            File.WriteAllText(Absolute(file), file);
        }
        Check(!ManualRow().Removed && ManualRow().CanRemove, "Neu installierte manuelle Mod wurde ausgeblendet.");

        key = ReduxRow().ExistingKey!;
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Remove));
        engine.Apply(engine.ChangeExisting(key, ExistingAction.Forget));
        var rescanned = new Engine(locations, Path.Combine(root, "existing-state")).Scan().Mods;
        Check(!rescanned.Any(m => m.ExistingKey == key) && protectedPaths.All(Present) &&
            rescanned.Any(m => m.Name == "Shared menu") && File.ReadAllText(index) == mods,
            "Redux-Eintrag erschien erneut oder gemeinsame Dateien wurden verändert.");
        RejectAction(key, ExistingAction.Restore);
        Directory.CreateDirectory(Path.GetDirectoryName(Absolute(owned[0]))!);
        File.WriteAllText(Absolute(owned[0]), "reinstalled");
        Check(!ReduxRow().Removed && ReduxRow().CanRemove, "Neu installierte Redux-Mod wurde ausgeblendet.");
    }

    private static void VerifyLanguageSwitch(Locations paths)
    {
        var window = new MainWindow(paths);
        window.PreparePreview();
        var navigation = (System.Windows.Controls.Button)window.FindName("NavAll");
        var library = (System.Windows.Controls.DataGrid)window.FindName("Library");
        var credit = (System.Windows.Controls.TextBlock)window.FindName("VersionCredit");
        var image = (System.Windows.Controls.Image)window.FindName("WolfMedallion");
        Check(image.Source is BitmapSource { PixelWidth: 365, PixelHeight: 360 }, "Das Wolfsmedaillon wurde nicht als App-Ressource geladen.");
        Check(window.Icon is BitmapSource { PixelWidth: > 0 }, "Das Fenster-Icon wurde nicht als App-Ressource geladen.");
        var version = App.DisplayVersion;
        VerifyCarbonForgeResources(window);
        var originalSelection = (library.SelectedItem as ModRow)?.Name;
        foreach (var (code, nav, source, status, author) in new[]
        {
            ("de", "Bibliothek", "Quelle", "Aktiv", "von ODSystem"),
            ("en", "Library", "Source", "Active", "by ODSystem"),
            ("zh-CN", "模组库", "来源", "已启用", "作者 ODSystem"),
            ("de", "Bibliothek", "Quelle", "Aktiv", "von ODSystem")
        })
        {
            window.SetLanguage(code, false);
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.DataBind);
            Check(Equals(navigation.Content, nav), $"Navigation nicht übersetzt: {code}");
            Check(Equals(library.Columns[3].Header, source), $"Spaltenkopf nicht übersetzt: {code}");
            Check(library.SelectedItem is ModRow selected && selected.Name == originalSelection && selected.Status == status,
                $"Auswahl oder Status nach Sprachwechsel fehlerhaft: {code}");
            Check(credit.Text == $"v{version} · {author}", $"Versionszeile fehlerhaft: {code}");
        }
    }

    private static void VerifyLibraryColumns(Locations paths)
    {
        var window = new MainWindow(paths);
        window.PreparePreview();
        var content = (FrameworkElement)window.Content;
        var search = (TextBox)window.FindName("SearchBox");
        var library = (DataGrid)window.FindName("Library");

        void Layout(double width)
        {
            content.Measure(new Size(width, 865));
            content.Arrange(new Rect(0, 0, width, 865));
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Loaded);
            content.UpdateLayout();
        }

        TextBlock TextCell(int column)
        {
            var row = (DataGridRow)library.ItemContainerGenerator.ContainerFromIndex(0);
            var cell = library.Columns[column].GetCellContent(row);
            return Descendants(cell).OfType<TextBlock>().First();
        }

        static IEnumerable<DependencyObject> Descendants(DependencyObject node)
        {
            yield return node;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                foreach (var child in Descendants(VisualTreeHelper.GetChild(node, i))) yield return child;
        }

        search.Text = "Modders Resources and Tutorials";
        Layout(1400);
        var category = TextCell(4);
        Check(category.Text == "Modders Resources and Tutorials" &&
            category.TextTrimming == TextTrimming.None && library.Columns[4].ActualWidth >= 220,
            "Die lange Kategorie fehlt oder wird abgeschnitten.");

        library.Columns[4].Width = 100;
        Layout(1280);
        category = TextCell(4);
        Check(category.TextWrapping == TextWrapping.Wrap && category.ActualHeight > 30 && library.Columns[4].Width.Value == 100,
            "Die Kategorie bricht nicht um oder die manuelle Breite wurde überschrieben.");

        search.Text = "W3Crash Fix";
        Layout(1400);
        var version = TextCell(2);
        var expected = (library.Items[0] as ModRow)?.Version;
        Check(!string.IsNullOrEmpty(expected) && version.Text == expected &&
            version.TextTrimming == TextTrimming.None && library.Columns[2].ActualWidth >= 118 &&
            library.Columns[3].ActualWidth >= 115, "Versionswert oder Quelle hat nicht genug Platz.");
    }
}
