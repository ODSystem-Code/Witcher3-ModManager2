# The Witcher 3 ModManager²

**Quellcode: 0.4.8 Test 14 · Carbon Forge und Mod-Radar** – Testzweig, stabile Veröffentlichung siehe unten.

**[Windows-Version 0.4.7 herunterladen](https://github.com/ODSystem-Code/Witcher3-ModManager2/releases/download/v0.4.7/Witcher3-ModManager2-v0.4.7-Windows.zip)** · [Änderungen](CHANGELOG.md) · [Support](README.txt)

Verwalte Mods für The Witcher 3 auf Windows. Prüfe Archive vor der Installation, ändere die Ladereihenfolge und finde heraus, welche Mod einen Fehler auslöst.

## Erste Schritte

1. Lade das Windows-ZIP herunter und entpacke es vollständig in einen eigenen Ordner.
2. Starte **The Witcher3 ModManager².exe**. Lass die DLL- und JSON-Dateien daneben liegen. Du brauchst die .NET 10 Desktop Runtime für Windows x64.
3. Überprüfe den Spielpfad und führe die Systemprüfung aus. Sie zeigt dir zuerst die Befunde. Du entscheidest, welche Reparaturen du ausführst.

Für die Nexus-Abfrage kannst du optional einen API-Schlüssel hinterlegen. Ein gelbes **?** bedeutet, dass der Manager den Update-Status nicht sicher bestimmen konnte. Bewege die Maus darüber, um den Grund zu sehen. Ein grüner **↑** zeigt ein verfügbares Update.

## Fehler eingrenzen

Die Screenshots zeigen die bisherige Farbgestaltung. Die Testversion vereint Carbon Forge mit Mod-Radar.

| Hexersinne | Systemprüfung |
| --- | --- |
| [![Geführter Mod-Test](docs/hexersinne.png)](docs/hexersinne.png) | [![Prüfung der Installation](docs/systempruefung.png)](docs/systempruefung.png) |
| Teste Gruppen von Mods und melde nach jedem Spielstart, ob der Fehler auftritt. | Prüfe fehlende Dateien, doppelte Einträge und Hinweise zu zusammengeführten Skripten. |

**Wichtig für Testläufe** – Pausiere den Test in Hexersinne, um den vorherigen Zustand wiederherzustellen. Beim bloßen Schließen bleibt die Testauswahl aktiv.

## English

**Source: 0.4.8 Test 14 · Carbon Forge and Mod Radar** – test branch; existing stable Windows download below.

[Download for Windows](https://github.com/ODSystem-Code/Witcher3-ModManager2/releases/download/v0.4.7/Witcher3-ModManager2-v0.4.7-Windows.zip) and extract the entire ZIP. Install the .NET 10 Desktop Runtime for Windows x64 and run **The Witcher3 ModManager².exe**. Check your game path before managing mods. The archive includes German, English and Simplified Chinese guides.

## Aus dem Quellcode bauen

Mit dem .NET 10 SDK unter Windows im Projektordner ausführen. Der Ordner `patched-packages` enthält die benötigte SharpCompress-Version. Siehe [Lizenz](SharpCompress-LICENSE.txt).

```powershell
dotnet publish WitcherWerkstatt.csproj --configfile NuGet.Config -c Release -o .\publish
```

Der lokale Build startet über `publish\WitcherWerkstatt.exe` und zeigt die Produktversion **0.4.8-test.14** an. Die technische Assembly-Version ist 0.4.8.

SHA-256 des Windows-ZIP: siehe [Release v0.4.7](https://github.com/ODSystem-Code/Witcher3-ModManager2/releases/tag/v0.4.7).
