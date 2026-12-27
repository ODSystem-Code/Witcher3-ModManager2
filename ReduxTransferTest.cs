using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;

namespace WitcherWerkstatt;

internal static partial class Test
{
    public static string RunRedux(string output)
    {
        var root = Path.Combine(output, "redux-transfer-fixture-" + Guid.NewGuid().ToString("N"));
        var game = Path.Combine(root, "game");
        var settings = Path.Combine(root, "settings");
        var redux = Path.Combine(root, "redux");
        var state = Path.Combine(root, "state");
        var locations = new Locations(game, settings, redux, "");
        foreach (var dir in new[] { settings, redux, Path.GetDirectoryName(locations.Exe)! }) Directory.CreateDirectory(dir);
        File.WriteAllText(locations.Exe, "fixture");
        var ini = "; keep this\r\n[modTransfer]\r\nPriority=5\r\nEnabled=1\r\n[modDisabled]\r\nEnabled=0\r\n";
        File.WriteAllText(locations.Ini, ini);
        var index = Path.Combine(redux, "installed.xml");
        var meta = Path.Combine(redux, "mod_metadata.json");
        const string xml = """
            <installed>
              <mod name="Transfer Example" enabled="True">
                <data>modTransfer</data><dlc>dlcTransfer</dlc>
                <bin>bin/x64_dx12/transfer.asi</bin>
                <menu path="bin/config/r4game/user_config_matrix/pc/transfer.xml" original="False"/>
              </mod>
              <mod name="Shared" enabled="True">
                <data>modShared</data><menu path="bin/config/r4game/user_config_matrix/pc/shared.xml" original="False"/>
              </mod>
              <mod name="Other" enabled="True">
                <data>modOther</data><menu path="bin/config/r4game/user_config_matrix/pc/shared.xml" original="False"/>
              </mod>
              <mod name="Protected" enabled="True">
                <data>modProtected</data><menu path="bin/config/r4game/user_config_matrix/pc/input.xml" original="True"/>
              </mod>
              <mod name="Disabled" enabled="False"><data>modDisabled</data></mod>
              <mod name="Missing" enabled="True"><data>modMissing</data><bin>bin/x64_dx12/missing.asi</bin></mod>
            </installed>
            """;
        const string metadata = """{"Transfer Example":{"nexus_game_domain":"witcher3","nexus_mod_id":423,"installed_version":"1.0","author":"Fixture","category":"Gameplay Changes"},"Other":{"nexus_mod_id":99},"arbitrary":{"keep":true}}""";
        File.WriteAllText(index, xml);
        File.WriteAllText(meta, metadata);

        const string menu = "bin/config/r4game/user_config_matrix/pc/";
        var transferFiles = new[] { "mods/modTransfer/content/one.ws", "dlc/dlcTransfer/content/one.bin", "bin/x64_dx12/transfer.asi", menu + "transfer.xml" };
        var otherFiles = new[] { "mods/modShared/content/one.ws", "mods/modOther/content/one.ws",
            "mods/modProtected/content/one.ws", "mods/modDisabled/content/one.ws", "mods/modMissing/content/one.ws", menu + "shared.xml", menu + "input.xml" };
        string FileAt(string relative) => Path.Combine(game, relative);
        void WriteFixture(string relative, string data)
        {
            var path = FileAt(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, data);
        }
        foreach (var relative in transferFiles.Concat(otherFiles)) WriteFixture(relative, relative);
        var engine = new Engine(locations, state);
        ModRow Row(string name) => engine.Scan().Mods.Single(r => r.Name == name);
        var initial = Row("Transfer Example");
        var key = initial.ExistingKey!;
        Check(initial.Origin == "Redux" && initial.Priority == 5 && initial.Version == "1.0", "Initial Redux scan incorrect.");

        // Actual dialog entry is available on imported Redux rows, not first-party packages.
        var oldShutdownMode = Application.Current.ShutdownMode;
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var window = new MainWindow(locations);
        try
        {
            window.PreparePreview();
            var library = (DataGrid)window.FindName("Library");
            library.SelectedItem = library.Items.Cast<ModRow>().Single(r => r.Name == "Transfer Example");
            Check(((Button)window.FindName("ReduxTransferButton")).Visibility == Visibility.Visible,
                "Redux transfer action is missing from the selected entry.");
        }
        finally { window.Close(); Application.Current.ShutdownMode = oldShutdownMode; }

        void Block(Action action, string scenario)
        {
            try { action(); }
            catch (IOException) { return; }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Unsafe Redux takeover was allowed: " + scenario);
        }
        foreach (var name in new[] { "Shared", "Protected", "Disabled", "Missing" })
            Block(() => engine.TakeOverRedux(Row(name).ExistingKey!), name);
        Check(File.ReadAllText(index) == xml && File.ReadAllText(meta) == metadata, "Blocked transfer changed Redux data.");

        var updateZip = Path.Combine(root, "Transfer Example 423 2.0 2026-12-27T12-00-00Z ABC.zip");
        Archive(updateZip, transferFiles.Select(relative => (relative, "updated " + relative)).ToArray());
        var blockedImport = engine.ImportArchive(updateZip);
        Check(blockedImport.Changes.Length == 0 && blockedImport.InstalledPackage != null, "Foreign files were overwritten before takeover.");

        var plan = engine.TakeOverRedux(key);
        Check(plan.Transfer?.Files.Length == transferFiles.Length && !Directory.Exists(plan.Transfer.BackupFolder) &&
            File.ReadAllText(index) == xml && File.ReadAllText(meta) == metadata &&
            File.ReadAllText(locations.Ini) == ini && transferFiles.All(relative => File.ReadAllText(FileAt(relative)) == relative),
            "Preview modified game files, metadata or load order.");
        var backup = plan.Transfer!.BackupFolder;
        var first = transferFiles[0];
        WriteFixture(first, "changed");
        Block(() => engine.Apply(plan), "modified file after preview");
        WriteFixture(first, first);
        var extra = "mods/modTransfer/content/new.ws";
        WriteFixture(extra, "new");
        Block(() => engine.Apply(plan), "new file after preview");
        File.Delete(FileAt(extra));
        File.AppendAllText(index, "\n");
        Block(() => engine.Apply(plan), "Redux index changed after preview");
        File.WriteAllText(index, xml);
        Check(!Directory.Exists(backup) && File.ReadAllText(meta) == metadata, "Rejected preview created a backup or changed metadata.");

        plan = engine.TakeOverRedux(key);
        backup = plan.Transfer!.BackupFolder;
        engine.Apply(plan);
        var migrated = Row("Transfer Example");
        Check(migrated.Receipt != null && migrated.Origin == "Werkstatt" && migrated.Enabled &&
            migrated.Version == "1.0" && migrated.NexusPage?.AbsolutePath == "/witcher3/mods/423" &&
            migrated.Priority == 5 && migrated.Author == "Fixture" && migrated.Category == "Gameplay Changes",
            "Ownership or metadata was not transferred.");
        Check(!XDocument.Load(index).Root!.Elements("mod").Any(e => (string?)e.Attribute("name") == "Transfer Example") &&
            XDocument.Load(index).Root!.Elements("mod").Count() == 5, "Redux ownership index was not migrated exactly once.");
        using (var doc = JsonDocument.Parse(File.ReadAllText(meta)))
            Check(!doc.RootElement.TryGetProperty("Transfer Example", out _) &&
                doc.RootElement.GetProperty("Other").GetProperty("nexus_mod_id").GetInt32() == 99 &&
                doc.RootElement.GetProperty("arbitrary").GetProperty("keep").GetBoolean(), "Unrelated Redux metadata changed.");
        Check(File.ReadAllText(Path.Combine(backup, "redux", "installed.xml")) == xml &&
            File.ReadAllText(Path.Combine(backup, "redux", "mod_metadata.json")) == metadata &&
            File.ReadAllText(Path.Combine(backup, "settings", "mods.settings")) == ini &&
            transferFiles.All(relative => File.ReadAllText(Path.Combine(backup, "game", relative)) == relative),
            "Original backup is incomplete.");
        Check(transferFiles.Concat(otherFiles).All(relative => File.ReadAllText(FileAt(relative)) == relative) &&
            File.ReadAllText(locations.Ini) == ini, "Takeover changed game files or load order.");
        Block(() => engine.TakeOverRedux(key), "duplicate transfer");

        var update = engine.ImportArchive(updateZip, migrated.Receipt);
        Check(update.Overwrite && update.Update?.ToVersion == "2.0", "The transferred mod could not be updated.");
        engine.Apply(update);
        var updated = Row("Transfer Example");
        Check(updated.Version == "2.0" && updated.Priority == 5 && updated.Category == "Gameplay Changes" &&
            transferFiles.All(relative => File.ReadAllText(FileAt(relative)) == "updated " + relative) &&
            otherFiles.All(relative => File.ReadAllText(FileAt(relative)) == relative),
            "Update did not preserve priority or affected unrelated mods.");
        var restarted = new Engine(locations, state);
        Check(restarted.Scan().Mods.Single(r => r.Name == "Transfer Example").Receipt == migrated.Receipt,
            "Transferred ownership did not persist.");
        return "PASS: Redux button, exclusive ownership, shared/protected/disabled/missing rejection, read-only preview, stale preview rejection, backup, metadata and priority preservation, one-way transfer, update and restart.";
    }
}
