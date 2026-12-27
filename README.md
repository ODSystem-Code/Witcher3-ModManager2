# The Witcher 3 ModManager²

**Testversion 0.4.7.1 · Carbon Forge mit Redux-Übernahme** – bestehende Mods einzeln und mit Sicherung übernehmen.

**[Windows-Testversion 0.4.7.1 herunterladen](https://github.com/ODSystem-Code/Witcher3-ModManager2/releases/download/v0.4.7.1/Witcher3-ModManager2-v0.4.7.1-Windows.zip)** · [Änderungen](CHANGELOG.md) · [Support](README.txt)

Verwalte Mods für The Witcher 3 auf Windows. Prüfe Archive vor der Installation, ändere die Ladereihenfolge und finde heraus, welche Mod einen Fehler auslöst.

## Erste Schritte

1. Lade das Windows-ZIP herunter und entpacke es vollständig in einen eigenen Ordner.
2. Starte **The Witcher3 ModManager².exe**. Lass die DLL- und JSON-Dateien daneben liegen. Du brauchst die .NET 10 Desktop Runtime für Windows x64.
3. Überprüfe den Spielpfad und führe die Systemprüfung aus. Sie zeigt dir zuerst die Befunde. Du entscheidest, welche Reparaturen du ausführst.

Für die Nexus-Abfrage kannst du optional einen API-Schlüssel hinterlegen. Ein gelbes **?** bedeutet, dass der Manager den Update-Status nicht sicher bestimmen konnte. Bewege die Maus darüber, um den Grund zu sehen. Ein grüner **↑** zeigt ein verfügbares Update.

## Von Redux übernehmen

1. Prüfe unter **Pfade und Import**, dass der Redux-Ordner mit `installed.xml` ausgewählt ist. Schließe Redux und das Spiel. Die betreffende Mod muss vollständig aktiviert sein.
2. Wähle die vorhandene Mod in der Bibliothek und klicke **Von Redux übernehmen**.
3. Prüfe die Vorschau und den angegebenen Sicherungsordner; bestätige erst dann. Mod-Dateien und `mods.settings` bleiben unverändert. Nur der ausgewählte Eintrag wird aus Redux entfernt und in ModManager² registriert.
4. Öffne anschließend das passende Update-Archiv über **Archiv aktualisieren**.

Die Sicherung enthält die Originaldateien der Mod sowie Kopien des Redux-Index, der vorhandenen Metadaten und der vorhandenen Einstellungsdatei. Bewahre sie auf. Kopiere nicht den gesamten alten Redux-Index über einen neueren Stand zurück, da dies spätere Übernahmen überschreiben würde.

Geteilte, geschützte oder unbekannte Bestandteile, fehlende Dateien und inaktive Mods werden in dieser Version bewusst nicht übernommen. Die bisherige Schutzfunktion bleibt aktiv. Verwalte eine übernommene Mod nicht erneut mit Redux. Teste zunächst eine einzelne, einfache Mod.

## Fehler eingrenzen

Die Screenshots zeigen die bisherige Farbgestaltung; die Funktionen sind in 0.4.7c unverändert.

| Hexersinne | Systemprüfung |
| --- | --- |
| [![Geführter Mod-Test](docs/hexersinne.png)](docs/hexersinne.png) | [![Prüfung der Installation](docs/systempruefung.png)](docs/systempruefung.png) |
| Teste Gruppen von Mods und melde nach jedem Spielstart, ob der Fehler auftritt. | Prüfe fehlende Dateien, doppelte Einträge und Hinweise zu zusammengeführten Skripten. |

**Wichtig für Testläufe** – Pausiere den Test in Hexersinne, um den vorherigen Zustand wiederherzustellen. Beim bloßen Schließen bleibt die Testauswahl aktiv.

## English

**Test release: 0.4.7.1 · Carbon Forge with Redux takeover.** Close Redux and the game, select an enabled Redux mod in the library, then choose “Take over from Redux”. Review and confirm the backup and file list. Shared, protected, missing and unknown components are blocked. The game files and load order remain unchanged during takeover. Do not manage the transferred mod with Redux again.

[Download for Windows](https://github.com/ODSystem-Code/Witcher3-ModManager2/releases/download/v0.4.7.1/Witcher3-ModManager2-v0.4.7.1-Windows.zip) and extract the entire ZIP. Install the .NET 10 Desktop Runtime for Windows x64 and run **The Witcher3 ModManager².exe**. Check your game path before managing mods. The archive includes German, English and Simplified Chinese guides.

## Aus dem Quellcode bauen

Mit dem .NET 10 SDK unter Windows im Projektordner ausführen. Der Ordner `patched-packages` enthält die benötigte SharpCompress-Version. Siehe [Lizenz](SharpCompress-LICENSE.txt).

```powershell
dotnet publish WitcherWerkstatt.csproj --configfile NuGet.Config -c Release -o .\publish
```

Der lokale Build startet über `publish\WitcherWerkstatt.exe` und zeigt die Produktversion **0.4.7.1** an.

SHA-256 des Windows-ZIP: siehe [Testrelease v0.4.7.1](https://github.com/ODSystem-Code/Witcher3-ModManager2/releases/tag/v0.4.7.1).
