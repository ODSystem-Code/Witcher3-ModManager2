using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Markup;

namespace WitcherWerkstatt;

public sealed class UiText : INotifyPropertyChanged
{
    internal static UiText Current { get; } = new();
    private static readonly string Preferences = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WitcherWerkstatt", "language.txt");
    private static readonly Dictionary<string, (string English, string Chinese)> Dictionary = new(StringComparer.Ordinal)
    {
        ["Updates verfügbar"] = ("Updates available", "可用更新"),
        ["Mods von mod.io werden nicht über Nexus geprüft."] = ("Mods from mod.io cannot be checked via Nexus.", "无法通过 Nexus 检查 mod.io 的模组。"),
        ["Nexus-ID fehlt. Über „Nexus-ID ändern“ kannst du die Mod verknüpfen."] = ("Missing Nexus ID. Use “Edit Nexus ID” to link the mod.", "缺少 Nexus ID。通过“编辑 Nexus ID”关联模组。"),
        ["Die installierte Versionsnummer fehlt."] = ("The installed version number is missing.", "缺少已安装的版本号。"),
        ["Die installierte Version „{0}“ lässt sich nicht vergleichen."] = ("Cannot compare installed version “{0}”.", "无法比较已安装版本“{0}”。"),
        ["Nexus liefert keine Versionsnummer."] = ("Nexus returned no version number.", "Nexus 未提供版本号。"),
        ["Die Nexus-Version „{0}“ lässt sich nicht vergleichen."] = ("Cannot compare Nexus version “{0}”.", "无法比较 Nexus 版本“{0}”。"),
        ["? = nicht prüfbar"] = ("? = cannot check", "? = 无法检查"),
        ["{0} Mod-Updates"] = ("{0} mod updates", "{0} 个模组更新"),
        ["Prüfe Nexus {0}/{1}"] = ("Checking Nexus {0}/{1}", "正在检查 Nexus {0}/{1}"),
        ["Prüfung unvollständig · ältere Daten möglich"] = ("Incomplete check · data may be stale", "检查未完成，数据可能已过期"),
        ["Prüfergebnis konnte nicht gespeichert werden."] = ("Could not save results.", "无法保存结果。"),
        [" · {0} nicht erreichbar"] = (" · {0} unavailable", " · {0} 个不可用"),
        ["Beim Start nach Updates suchen"] = ("Check for updates at startup", "启动时检查更新"),
        ["Updateanzahl anzeigen"] = ("Show update count", "显示更新数量"),
        ["Bei jedem Start"] = ("Every launch", "每次启动"),
        ["Frühestens nach {0} Stunden"] = ("After at least {0} hours", "至少间隔 {0} 小时"),
        ["Jetzt prüfen"] = ("Check now", "立即检查"),
        ["API-Schlüssel ändern"] = ("Change API key", "更改 API 密钥"),
        ["API-Schlüssel löschen"] = ("Delete API key", "删除 API 密钥"),
        ["Schlüssel konnte nicht gespeichert oder gelöscht werden."] = ("Could not save or delete key.", "无法保存或删除密钥。"),
        ["Schlüssel nicht lesbar. Bitte Nexus erneut verbinden."] = ("Could not read key. Reconnect Nexus.", "无法读取密钥，请重新连接 Nexus。"),
        ["Einstellungen konnten nicht gespeichert werden."] = ("Could not save settings.", "无法保存设置。"),
        ["Noch nicht geprüft"] = ("Not checked yet", "尚未检查"),
        ["Mod-Seite öffnen"] = ("Open mod page", "打开模组页面"),
        ["Nexus verbinden"] = ("Connect Nexus", "连接 Nexus"),
        ["Nexus-ID ändern"] = ("Edit Nexus ID", "编辑 Nexus ID"),
        ["Nexus API-Zugang öffnen"] = ("Open Nexus API access", "打开 Nexus API 访问页面"),
        ["Installiert: {0}"] = ("Installed: {0}", "已安装：{0}"),
        ["Nexus-Version: {0}"] = ("Nexus version: {0}", "Nexus 版本：{0}"),
        ["Keine Nexus-ID hinterlegt."] = ("No Nexus ID linked.", "尚未关联 Nexus ID。"),
        ["Bitte eine gültige Witcher-3-Nexus-ID eingeben."] = ("Enter a valid Witcher 3 Nexus ID.", "请输入有效的《巫师 3》Nexus ID。"),
        ["Nexus-Daten werden geladen …"] = ("Loading Nexus details…", "正在加载 Nexus 数据…"),
        ["Nexus-Daten konnten nicht geladen werden."] = ("Could not load Nexus details.", "无法加载 Nexus 数据。"),
        ["Nexus-Zugriff abgelehnt. Prüfe deinen API-Schlüssel."] = ("Nexus access denied. Check your API key.", "Nexus 拒绝访问。请检查 API 密钥。"),
        ["Neuere Versionsnummer auf Nexus."] = ("Higher version number on Nexus.", "Nexus 上的版本号更高。"),
        ["Nexus-ID oder Witcher-3-Mod-Link eingeben. Ein leeres Feld entfernt die eigene Zuordnung."] = ("Enter a Nexus ID or a Witcher 3 mod link. Leave blank to clear your override.", "请输入 Nexus ID 或《巫师 3》模组链接。留空可清除自定义关联。"),
        ["Gib deinen persönlichen Nexus-API-Schlüssel ein. Windows speichert ihn verschlüsselt für dein Benutzerkonto."] = ("Enter your personal Nexus API key. Windows encrypts and saves it for your user account.", "请输入个人 Nexus API 密钥。Windows 会为你的用户帐户加密保存密钥。"),
        ["Spielversion {0}"] = ("Game version {0}", "游戏版本 {0}"),
        ["EXE-Build {0}"] = ("Executable build {0}", "可执行文件构建版本 {0}"),
        ["Archiv: {0}"] = ("Archive: {0}", "压缩包：{0}"),
        ["Version {0} → {1}"] = ("Version {0} → {1}", "版本 {0} → {1}"),
        ["Neue Dateien ({0})"] = ("New files ({0})", "新增文件（{0}）"),
        ["Ersetzte Dateien ({0})"] = ("Replaced files ({0})", "已替换文件（{0}）"),
        ["Entfernte Dateien ({0})"] = ("Removed files ({0})", "已移除文件（{0}）"),
        ["Fehler"] = ("Error", "错误"),
        ["Fehlerbericht kopieren"] = ("Copy error report", "复制错误报告"),
        ["Kopiert."] = ("Copied.", "已复制。"),
        ["Zwischenablage ist belegt."] = ("Clipboard is busy.", "剪贴板正忙。"),
        ["Lokal geänderte Dateien werden vor dem Update gesichert und danach ersetzt."] = ("Locally modified files will be backed up before the update replaces them.", "本地修改的文件会先备份，再由更新替换。"),
        ["Sicherungsordner: {0}"] = ("Backup folder: {0}", "备份文件夹：{0}"),
        ["Info & Support"] = ("Info & Support", "信息与支持"),
        ["Support und Fehler melden"] = ("Support and bug reports", "支持与错误报告"),
        ["ModManager² – Fehlermeldung"] = ("ModManager² – bug report", "ModManager² – 错误报告"),
        ["Schick den Fehlerbericht und beschreibe kurz, wie sich der Fehler wiederholen lässt."] = ("Send the error report and briefly describe how to reproduce the issue.", "请发送错误报告，并简要说明如何复现问题。"),
        ["E-Mail-Entwurf öffnen"] = ("Open email draft", "打开电子邮件草稿"),
        ["Der E-Mail-Entwurf konnte nicht geöffnet werden."] = ("Could not open the email draft.", "无法打开电子邮件草稿。"),
        ["Bibliothek"] = ("Library", "模组库"),
        ["Ladereihenfolge"] = ("Load order", "加载顺序"),
        ["Eigene Pakete"] = ("Managed packages", "托管包"),
        ["Pfade und Import"] = ("Paths and import", "路径与导入"),
        ["Spiel starten"] = ("Launch game", "启动游戏"),
        ["Spielpfad prüfen"] = ("Check game path", "检查游戏路径"),
        ["Redux-Bestand eingelesen"] = ("Redux library imported", "已读取 Redux 模组库"),
        ["Spielordner eingelesen"] = ("Game folder scanned", "已扫描游戏目录"),
        ["Mod-Bibliothek"] = ("Mod library", "模组库"),
        ["Aktive Mod-Ordner nach Priorität aufgelistet"] = ("Active mod folders ordered by priority", "按优先级列出已启用的模组目录"),
        ["Pakete, die mit dem ModManager installiert wurden"] = ("Packages installed with ModManager", "通过 ModManager 安装的包"),
        ["{0} Einträge  ·  {1} aktiv  ·  {2} aus Redux"] = ("{0} entries  ·  {1} active  ·  {2} from Redux", "{0} 个条目 · {1} 个已启用 · {2} 个来自 Redux"),
        ["Keine passenden Einträge."] = ("No matching entries.", "没有匹配的条目。"),
        ["Ziehe ein ZIP, RAR oder 7z hierher oder wähle „Archiv hinzufügen“."] = ("Drop a ZIP, RAR or 7z here or select “Add archive”.", "将 ZIP、RAR 或 7z 拖到这里，或选择“添加压缩包”。"),
        ["Keine Einträge vorhanden."] = ("No entries found.", "暂无条目。"),
        ["{0} sichtbar"] = ("{0} shown", "显示 {0} 条"),
        ["Nur aktive"] = ("Active only", "仅显示已启用"),
        ["Neu einlesen"] = ("Rescan", "重新扫描"),
        ["Suchen"] = ("Search", "搜索"),
        ["Mods suchen"] = ("Search mods", "搜索模组"),
        ["Name, Autor, Kategorie oder Dateipfad"] = ("Name, author, category or file path", "名称、作者、类别或文件路径"),
        ["+  Archiv hinzufügen"] = ("+  Add archive", "+ 添加压缩包"),
        ["Mod"] = ("Mod", "模组"),
        ["Status"] = ("Status", "状态"),
        ["Version"] = ("Version", "版本"),
        ["Quelle"] = ("Source", "来源"),
        ["Kategorie"] = ("Category", "类别"),
        ["Priorität"] = ("Priority", "优先级"),
        ["Mod-Ordner"] = ("Mod folder", "模组目录"),
        ["MOD-DETAILS"] = ("MOD DETAILS", "模组详情"),
        ["Keine Auswahl"] = ("No selection", "未选择条目"),
        ["Aktiv"] = ("Active", "已启用"),
        ["Inaktiv"] = ("Inactive", "已停用"),
        ["Bestand wird angezeigt. Dateiverwaltung bleibt bei der bisherigen Quelle."] = ("Files are managed by the original source.", "文件仍由原来源管理。"),
        ["Aktivieren"] = ("Enable", "启用"),
        ["Wirklich deaktivieren?"] = ("Disable this mod?", "确定停用此模组吗？"),
        ["Wirklich aktivieren?"] = ("Enable this mod?", "确定启用此模组吗？"),
        ["Deaktivieren"] = ("Disable", "停用"),
        ["Dateiort"] = ("Open location", "打开位置"),
        ["Entfernen"] = ("Remove", "移除"),
        ["Speichern"] = ("Save", "保存"),
        ["Kleinere Zahlen zuerst. Leeres Feld verwendet die automatische Reihenfolge."] = ("Lower numbers load first. Leave blank for automatic order.", "数值越小越早加载。留空则使用自动顺序。"),
        ["Mod-Priorität"] = ("Mod priority", "模组优先级"),
        ["Bestandteile"] = ("Components", "组成文件"),
        ["{0} weitere Dateien"] = ("{0} more files", "另有 {0} 个文件"),
        ["Tastenbelegung · Vorlage"] = ("Key bindings · template", "按键绑定模板"),
        ["Spiel-Datei"] = ("Game file", "游戏文件"),
        ["Mod-Menü"] = ("Mod menu", "模组菜单"),
        ["Einstellung"] = ("Setting", "设置"),
        ["Taste"] = ("Key binding", "按键绑定"),
        ["Umfang"] = ("Additional files", "其他文件"),
        ["Lokales Paket"] = ("Local package", "本地安装包"),
        ["Spielordner"] = ("Game folder", "游戏目录"),
        ["Werkstatt"] = ("Manager", "本管理器"),
        ["Auto"] = ("Auto", "自动"),
        ["Unbenannt"] = ("Untitled", "未命名"),
        ["Der Pfad liegt außerhalb des Spielordners."] = ("The path is outside the game folder.", "此路径位于游戏目录之外。"),
        ["Der Dateiort ist derzeit nicht vorhanden."] = ("The file location is unavailable.", "文件位置当前不可用。"),
        ["Die Spiel-EXE wurde nicht gefunden."] = ("The game executable could not be found.", "找不到游戏可执行文件。"),
        ["Bitte Script Merger unter „Pfade und Import“ auswählen."] = ("Select Script Merger under “Paths and import”.", "请在“路径与导入”中选择 Script Merger。"),
        ["Mod-Archiv (*.zip, *.rar, *.7z)"] = ("Mod archive (*.zip, *.rar, *.7z)", "模组压缩包 (*.zip, *.rar, *.7z)"),
        ["Archiv aktualisieren"] = ("Update archive", "更新压缩包"),
        ["Wähle ein ZIP-, RAR- oder 7z-Archiv."] = ("Select a ZIP, RAR or 7z archive.", "请选择 ZIP、RAR 或 7z 压缩包。"),
        ["Das Archiv ist passwortgeschützt."] = ("The archive is password-protected.", "压缩包受密码保护。"),
        ["Archiv enthält einen Eintrag ohne Namen."] = ("The archive contains an unnamed entry.", "压缩包包含未命名的条目。"),
        ["Mod-Archiv auswählen"] = ("Select a mod archive", "选择模组压缩包"),
        ["Archiv für das Update auswählen"] = ("Select the update archive", "选择更新用的压缩包"),
        ["Bitte eine nichtnegative Ganzzahl eingeben oder das Feld für Auto leeren."] = ("Enter a non-negative whole number or leave the field blank for automatic order.", "请输入非负整数，或留空以使用自动顺序。"),
        ["Dateien werden geprüft …"] = ("Checking files…", "正在检查文件…"),
        ["Keine Änderung erforderlich."] = ("No changes needed.", "无需更改。"),
        ["Vorschau geschlossen."] = ("Preview closed.", "已关闭预览。"),
        ["Änderung wird angewendet …"] = ("Applying changes…", "正在应用更改…"),
        ["{0} · abgeschlossen"] = ("{0} · complete", "{0} · 已完成"),
        ["{0} · {1} Dateiänderungen"] = ("{0} · {1} file changes", "{0} · {1} 项文件更改"),
        ["Abbrechen"] = ("Cancel", "取消"),
        ["Anwenden"] = ("Apply", "应用"),
        ["Anlegen"] = ("Create", "创建"),
        ["Ändern"] = ("Change", "修改"),
        ["Auswählen"] = ("Browse", "浏览"),
        ["Anwendung (*.exe)"] = ("Application (*.exe)", "应用程序 (*.exe)"),
        ["Ordner mit mods.settings"] = ("Folder containing mods.settings", "mods.settings 所在目录"),
        ["Redux-Ordner mit installed.xml (optional)"] = ("Redux folder containing installed.xml (optional)", "包含 installed.xml 的 Redux 目录（可选）"),
        ["Script Merger Remastered (optional)"] = ("Script Merger Remastered (optional)", "Script Merger Remastered（可选）"),
        ["Speichern und einlesen"] = ("Save and scan", "保存并扫描"),
        ["Im Spielordner fehlt bin\\x64_dx12\\witcher3.exe."] = ("The game folder does not contain bin\\x64_dx12\\witcher3.exe.", "游戏目录中缺少 bin\\x64_dx12\\witcher3.exe。"),
        ["Der gewählte Ordner für mods.settings ist nicht vorhanden."] = ("The selected folder for mods.settings does not exist.", "所选 mods.settings 目录不存在。"),
        ["Im Redux-Ordner fehlt installed.xml."] = ("installed.xml is missing from the Redux folder.", "Redux 目录中缺少 installed.xml。"),
        ["Die gewählte Script-Merger-Datei fehlt."] = ("The selected Script Merger file is missing.", "找不到所选的 Script Merger 文件。"),
        ["Pfad prüfen"] = ("Check path", "检查路径"),
        ["Sprache"] = ("Language", "语言"),
        ["von ODSystem"] = ("by ODSystem", "作者 ODSystem"),
        ["Ungültiger Archivpfad: {0}"] = ("Invalid archive path: {0}", "压缩包路径无效：{0}"),
        ["Verknüpfter Stammordner: {0}"] = ("The root folder is a filesystem link: {0}", "根目录是文件系统链接：{0}"),
        ["Verknüpfter Pfad: {0}"] = ("The path is a filesystem link: {0}", "路径是文件系统链接：{0}"),
        ["Bitte den Witcher-3-Spielordner in den Pfaden auswählen."] = ("Select the Witcher 3 game folder under Paths and import.", "请在“路径与导入”中选择《巫师 3》游戏目录。"),
        ["Der gewählte Ordner enthält keine DX12-Spielinstallation."] = ("The selected folder does not contain a DX12 installation.", "所选目录中没有 DX12 版游戏。"),
        ["Bitte Witcher 3 vor dieser Änderung schließen."] = ("Close Witcher 3 before applying this change.", "请先关闭《巫师 3》，再应用此更改。"),
        ["Ein Ordner blockiert die Datei: {0}"] = ("A folder is blocking the file: {0}", "同名目录阻止了文件写入：{0}"),
        ["Dieses bin-Ziel wird nicht automatisch installiert: {0}"] = ("This bin path cannot be installed automatically: {0}", "此 bin 路径无法自动安装：{0}"),
        ["Archivlayout nicht eindeutig unterstützt: {0}"] = ("This archive layout is unsupported: {0}", "不支持此压缩包结构：{0}"),
        ["Archiv enthält eine Verknüpfung: {0}"] = ("The archive contains a filesystem link: {0}", "压缩包包含文件系统链接：{0}"),
        ["Doppeltes Ziel im Archiv: {0}"] = ("Duplicate path in archive: {0}", "压缩包中有重复路径：{0}"),
        ["Im Archiv wurden keine installierbaren Dateien gefunden."] = ("The archive contains no installable files.", "压缩包中没有可安装的文件。"),
        ["Datei blockiert einen Ordner im Archiv: {0}"] = ("An archive file entry conflicts with a folder: {0}", "压缩包中的文件与目录冲突：{0}"),
        ["Dateikonflikt bei {0}. Die Datei ist bereits vorhanden."] = ("File conflict at {0}. The file already exists.", "文件冲突：{0} 已存在。"),
        ["Schließen"] = ("Close", "关闭"),
        ["Begleitdatei: {0}"] = ("Supporting file: {0}", "附带文件：{0}"),
        ["Wird nicht installiert ({0})"] = ("Skipped files ({0})", "跳过的文件（{0}）"),
        ["Update enthält nicht unterstützte Dateien"] = ("Update contains unsupported files", "更新包含不支持的文件"),
        ["Paket installieren"] = ("Install package", "安装包"),
        ["Diese Mod ist bereits installiert."] = ("This mod is already installed.", "此模组已安装。"),
        ["Diese Mod ist bereits installiert. Möchtest du sie mit dem ausgewählten Archiv überschreiben?"] = ("This mod is already installed. Overwrite it with the selected archive?", "此模组已安装。是否用选定的压缩包覆盖它？"),
        ["Überschreiben"] = ("Overwrite", "覆盖"),
        ["Dateien dieser Mod sind bereits vorhanden."] = ("Files for this mod already exist.", "此模组的文件已存在。"),
        ["Diese Dateien werden außerhalb der Werkstatt verwaltet."] = ("These files are managed outside Witcher Werkstatt.", "这些文件由 Witcher Werkstatt 之外的工具管理。"),
        ["Das Archiv passt nur zu einem Teil des installierten Pakets."] = ("The archive only matches part of the installed package.", "此压缩包仅匹配已安装包的一部分。"),
        ["Mehrere installierte Pakete passen zum Archiv."] = ("The archive matches multiple installed packages.", "此压缩包匹配多个已安装的包。"),
        ["Paket aktualisieren"] = ("Update package", "更新包"),
        ["Paket entfernen"] = ("Remove package", "移除包"),
        ["Lokale Änderungen werden für die Reaktivierung gesichert ({0})"] = ("Local edits saved for reactivation ({0})", "本地修改将保留以便重新启用（{0}）"),
        ["Paket deaktivieren"] = ("Disable package", "停用包"),
        ["Paket aktivieren"] = ("Enable package", "启用包"),
        ["Ordner bereits vorhanden oder reserviert: {0}"] = ("Folder already exists or is reserved: {0}", "目录已存在或已被占用：{0}"),
        ["Datei gehört zu einem anderen Werkstatt-Paket: {0}"] = ("The file belongs to another managed package: {0}", "文件属于另一个托管包：{0}"),
        ["Dateikonflikt bei {0}. Die Datei ist fremd oder wurde seit dem Import geändert."] = ("File conflict at {0}. The file is unmanaged or has changed since import.", "文件冲突：{0} 由其他来源管理，或导入后已被更改。"),
        ["Dieses Paket hat keine Mod-Ordner für mods.settings."] = ("This package has no mod folders to configure in mods.settings.", "此包中没有可通过 mods.settings 配置的模组目录。"),
        ["Ungültiger Mod-Ordner: {0}"] = ("Invalid mod folder: {0}", "模组目录无效：{0}"),
        ["Priorität ändern"] = ("Change priority", "更改优先级"),
        ["Mod-Status ändern"] = ("Change mod status", "更改模组状态"),
        ["Sicherung fehlt oder ist beschädigt: {0}"] = ("Backup is missing or damaged: {0}", "备份缺失或已损坏：{0}"),
        ["Ungültiges Änderungsziel: {0}"] = ("Invalid path for this change: {0}", "更改目标路径无效：{0}"),
        ["Wiederherstellung angehalten: {0} wurde extern geändert."] = ("Recovery paused: {0} was changed externally.", "恢复已暂停：{0} 已被外部更改。"),
        ["Eine frühere Änderung muss zuerst wiederhergestellt werden."] = ("Recover the previous operation before continuing.", "请先恢复上一次操作。"),
        ["Seit der Vorschau geändert: {0}"] = ("Changed since preview: {0}", "预览后已更改：{0}"),
        ["Alchemy and Crafting"] = ("Alchemy and Crafting", "炼金与制作"),
        ["Audio"] = ("Audio", "音频"),
        ["Bug Fixes"] = ("Bug Fixes", "错误修复"),
        ["Characters"] = ("Characters", "角色"),
        ["Cheats and God items"] = ("Cheats and God items", "作弊与强力物品"),
        ["Combat"] = ("Combat", "战斗"),
        ["Debug Console"] = ("Debug Console", "调试控制台"),
        ["Gameplay Changes"] = ("Gameplay Changes", "玩法调整"),
        ["Gwent"] = ("Gwent", "昆特牌"),
        ["Immersion"] = ("Immersion", "沉浸体验"),
        ["Items"] = ("Items", "物品"),
        ["Modders Resources and Tutorials"] = ("Modders Resources and Tutorials", "模组制作资源与教程"),
        ["Models and Textures"] = ("Models and Textures", "模型与纹理"),
        ["Overhaul"] = ("Overhaul", "全面改造"),
        ["Performance"] = ("Performance", "性能"),
        ["Save Games"] = ("Save Games", "游戏存档"),
        ["User Interface"] = ("User Interface", "用户界面"),
        ["Utilities"] = ("Utilities", "实用工具"),
        ["Visuals and Graphics"] = ("Visuals and Graphics", "视觉与画面"),
        ["Deinstallieren"] = ("Uninstall", "卸载"),
        ["Deinstalliert"] = ("Uninstalled", "已卸载"),
        ["Endgültig entfernen"] = ("Remove permanently", "永久移除"),
        ["Eintrag endgültig entfernen? Die Wiederherstellung ist danach nicht mehr möglich."] = ("Remove this entry permanently? It can no longer be restored.", "永久移除此条目？之后将无法恢复。"),
        ["Nur der Wiederherstellungseintrag wird entfernt. Dateien im Spielordner und gemeinsame Dateien bleiben unverändert."] = ("Only the restore entry is removed. Game folder files and shared files remain unchanged.", "仅移除恢复条目。游戏文件夹中的文件和共享文件保持不变。"),
        ["Wiederherstellen"] = ("Restore", "恢复"),
        ["Das Paket wurde aus dem Spiel entfernt und kann wiederhergestellt werden."] = ("The package was removed from the game and can be restored.", "此包已从游戏中移除，可以恢复。"),
        ["Gemeinsame Dateien behalten"] = ("Keep shared files", "保留共享文件"),
        ["Auch gemeinsame Dateien löschen"] = ("Delete shared files too", "同时删除共享文件"),
        ["Andere Mods nutzen diese Dateien. Sie könnten ohne diese Dateien nicht mehr richtig funktionieren."] = ("Other mods use these files and may stop working if you delete them.", "其他模组使用这些文件。删除后，它们可能无法正常运行。"),
        ["Geschützte Bestandteile"] = ("Protected components", "受保护的组件"),
        ["Der Eintrag ist inzwischen nicht mehr vorhanden."] = ("This entry is no longer available.", "此条目已不存在。"),
        ["Für diesen Eintrag ist die gewählte Aktion nicht verfügbar."] = ("This action is unavailable for the selected entry.", "所选条目不支持此操作。"),
        ["Mod deinstallieren"] = ("Uninstall mod", "卸载模组"),
        ["Mod wiederherstellen"] = ("Restore mod", "恢复模组"),
        ["Mod aktivieren"] = ("Enable mod", "启用模组"),
        ["Mod deaktivieren"] = ("Disable mod", "停用模组"),
        ["Von Redux übernehmen"] = ("Take over from Redux", "从 Redux 接管"),
        ["Redux-Mod übernehmen?"] = ("Take over Redux mod?", "接管 Redux 模组？"),
        ["Übernehmen"] = ("Take over", "接管"),
        ["Bitte Redux vollständig schließen. Für diese Mod wird der Redux-Eintrag nach der Sicherung entfernt. Spiel-Dateien bleiben unverändert. Fortfahren?"] = ("Close Redux completely. The Redux entry for this mod will be removed after backup. Game files stay unchanged. Continue?", "请完全关闭 Redux。备份后将移除该模组的 Redux 条目，游戏文件保持不变。继续？"),
        ["Die Mod-Dateien und die Ladereihenfolge bleiben beim Übernehmen unverändert. Redux gibt nur diesen Eintrag ab. Die Sicherung enthält die Originaldateien und die bisherige Redux-Verwaltung."] = ("Mod files and load order stay unchanged during takeover. Only this entry is removed from Redux. The backup includes the original files and previous Redux records.", "接管期间模组文件和加载顺序保持不变。仅从 Redux 移除此条目。备份包含原始文件和原 Redux 记录。"),
        ["Zu übernehmende Dateien: {0}"] = ("Files to take over: {0}", "待接管文件：{0}"),
        ["Bei einer Redux-Mod wähle den vorhandenen Eintrag in der Bibliothek und „Von Redux übernehmen“. Öffne danach das Update-Archiv erneut."] = ("For a Redux mod, select the existing library entry and choose “Take over from Redux”. Then reopen the update archive.", "对于 Redux 模组，在库中选择现有条目并点击“从 Redux 接管”，然后重新打开更新压缩包。"),
        ["Redux-Übernahme abgelehnt: {0}"] = ("Redux takeover blocked: {0}", "Redux 接管已阻止：{0}"),
        ["Redux-Ordner nicht gefunden."] = ("Redux folder not found.", "未找到 Redux 文件夹。"),
        ["Bitte Redux und seine Hilfsprogramme vollständig schließen."] = ("Close Redux and its helper programs completely.", "请完全关闭 Redux 及其辅助程序。"),
        ["Redux-Verwaltung nicht eindeutig lesbar."] = ("Redux records could not be read unambiguously.", "无法明确读取 Redux 记录。"),
        ["Redux-Eintrag fehlt oder ist nicht eindeutig."] = ("Redux entry is missing or ambiguous.", "Redux 条目缺失或不明确。"),
        ["Bitte zuerst den bisherigen Mod-Zustand vollständig wiederherstellen."] = ("Restore the previous mod state completely first.", "请先完全恢复原有模组状态。"),
        ["Bitte die Mod vor der Übernahme in Redux vollständig aktivieren."] = ("Fully enable the mod in Redux before takeover.", "接管前请在 Redux 中完全启用模组。"),
        ["Geschützter oder unbekannter Bestandteil: {0}"] = ("Protected or unknown component: {0}", "受保护或未知的组件：{0}"),
        ["Redux-Eintrag enthält überlappende Bestandteile: {0}"] = ("Redux entry contains overlapping components: {0}", "Redux 条目包含重叠组件：{0}"),
        ["Keine eindeutig zugeordneten Mod-Dateien gefunden."] = ("No unambiguously assigned mod files found.", "未找到明确归属的模组文件。"),
        ["Gemeinsam genutzter oder bereits verwalteter Bestandteil: {0}"] = ("Shared or already managed component: {0}", "共享或已托管组件：{0}"),
        ["Datei oder Ordner fehlt: {0}"] = ("File or folder missing: {0}", "文件或文件夹缺失：{0}"),
        ["Die Mod überschneidet sich mit einem bereits verwalteten Paket."] = ("The mod overlaps with an already managed package.", "该模组与已托管包重叠。"),
        ["Seit der Vorschau hat sich die Mod-Dateiliste geändert."] = ("The mod file list changed after preview.", "预览后模组文件列表已更改。"),
    };

    internal string Code { get; private set; } = "de";
    public event PropertyChangedEventHandler? PropertyChanged;
    public string this[string key] => Dictionary.TryGetValue(key, out var translation)
        ? Code switch { "en" => translation.English, "zh-CN" => translation.Chinese, _ => key }
        : key;

    internal static void Load()
    {
        try
        {
            if (File.Exists(Preferences)) Current.Select(File.ReadAllText(Preferences).Trim(), false);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal void Select(string code, bool persist)
    {
        if (code is not ("de" or "en" or "zh-CN") || code == Code) return;
        if (persist)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Preferences)!);
            var temporary = Preferences + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, code);
                File.Move(temporary, Preferences, true);
            }
            finally { File.Delete(temporary); }
        }
        Code = code;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }

    internal static string T(string key, params object[] arguments) => arguments.Length == 0
        ? Current[key]
        : string.Format(CultureInfo.GetCultureInfo(Current.Code), Current[key], arguments);
}

[MarkupExtensionReturnType(typeof(object))]
public sealed class LocExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{key}]") { Source = UiText.Current, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}

