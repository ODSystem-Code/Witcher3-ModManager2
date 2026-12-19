# Mod-Radar · Prüfkriterien

Eine Regel wird erst veröffentlicht, wenn beide konkreten Mod-Versionen anhand ihrer Originaldateien und des tatsächlichen Funktionsverhaltens geprüft wurden. Ein übereinstimmender Begriff in der Beschreibung, ein identischer Dateiname oder dieselbe Nexus-Kategorie genügen nicht.

Für eine verifizierte Regel sind erforderlich:
- Beide Nexus-IDs und exakte Versionswerte.
- SHA-256 der relevanten Funktionsdateien und ihre Zuordnung zu den aktiven Mod-Ordnern.
- Nachweis der Aktivierung (entweder nachweisbar immer aktiv oder bekannte Konfiguration mit exaktem Fingerabdruck). Fehlen Dateien, stimmen Hashes nicht, ist die Konfiguration unbekannt oder ist ein Mod nicht aktiv, gibt es keinen Hinweis.
- Dokumentierte tatsächlich übereinstimmende Funktion und Spiel-/Mod-Version; sämtliche optionalen Varianten sind separat zu prüfen.

Für Archive gilt zusätzlich: Ohne nachweislich automatisch aktivierte Funktion darf kein Hinweis auf eine Überschneidung ausgegeben werden. Hinweise beschränken sich auf einzelne gemeinsame Funktionen, nicht auf eine behauptete vollständige Austauschbarkeit.

## Erster Recherchekandidat: Almighty Geralt (noch nicht freigegeben)

- [Almighty Geralt (Nexus 15778)](https://www.nexusmods.com/witcher3/mods/15778): Autor nennt Schnellreise, automatische Beuteaufnahme und optionale weitere Funktionen. Laut Beschreibung sind die Optionen standardmäßig ausgeschaltet.
- [Fast Travel From Anywhere (Nexus 7157)](https://www.nexusmods.com/witcher3/mods/7157): separat angebotene Schnellreisefunktion, Version 2.2 laut Modseite. Unterschiedliche Varianten für verschiedene Spielversionen.
- Prüfung offen: exakte Archive und Varianten, identischer Funktionsumfang einschließlich Einschränkungen, effektive Einstellung von Almighty Geralt und Spieltest. Bis dahin KEINE Regel und KEIN Hinweis.

Recherche dient allein zur Vorauswahl. Es werden keine Mod-Dateien von Dritten mitgeliefert.

### Prüfung des Originalarchivs Almighty Geralt 2.0

Original: Nexus 15778, Version 2.0, Archivdatum 2026-12-19.

Die Menüdefinition und die Originalskripte bestätigen die optionale Schnellreisefunktion: Reisen von der Karte zu einem entdeckten Wegweiser ohne am Wegweiser stehen zu müssen. Die Implementierung lässt die Quest-Sperren bestehen. Standardwert ist aus. Der Schalter wird über die Spielkonfiguration in Gruppe `AG_Freedom`, Schlüssel `fastTravelAnywhere` gelesen; im Skript sind exakt `true` und `1` die aktiven Werte.

SHA-256 der für diese Funktion untersuchten Originaldateien (keine Mod-Dateien werden weitergegeben):

| Originalpfad | SHA-256 |
| --- | --- |
| `mods/modAlmightyGeralt/content/scripts/local/ag_config.ws` | `a6207aeb647fbcb9dca4c08d9f433a81fa97ea9ba32def1ab6294d00207b2e53` |
| `mods/modAlmightyGeralt/content/scripts/local/ag_core.ws` | `17c0982558b0a65cbc8de87fc7e1cd885621e48af8451bc830ef893570c916af` |
| `mods/modAlmightyGeralt/content/scripts/local/ag_world.ws` | `8caeea78125c86969cc330cdeeb4c8ff22043954281fa8abeef5bba3e98d6d37` |
| `bin/config/r4game/user_config_matrix/pc/AlmightyGeralt.xml` | `9cc808f77abd171963265d977494346ed06cb27b1ed42c2fff23c666f3947b46` |

Offen bleiben der tatsächlich verwendete Konfigurationsdateiname und das genaue Vergleichsarchiv einer einzelnen Schnellreise-Mod einschließlich seiner Einschränkungen. Deshalb wird noch keine produktive Paarregel erzeugt. Insbesondere sind Mods, die Quest-Sperren umgehen, nicht automatisch gleichwertig.
