# Mod-Radar · Prüfkriterien

Eine Regel wird erst veröffentlicht, wenn beide konkreten Mod-Versionen anhand ihrer Originaldateien und der nachweisbar implementierten gemeinsamen Funktion geprüft wurden. Abweichende Schutzprüfungen bleiben sichtbar; eine Spiel-Kompatibilitätsprüfung wird nicht behauptet. Ein übereinstimmender Begriff in der Beschreibung, ein identischer Dateiname oder dieselbe Nexus-Kategorie genügen nicht.

Für eine verifizierte Regel sind erforderlich:
- Beide Nexus-IDs und exakte Referenzversionswerte. Widersprechende Metadaten schließen den Hinweis aus; bei manueller Installation ohne Metadaten kann die gesamte geprüfte Funktionsdateisignatur die Zuordnung belegen. Die Referenzversion wird dann ausdrücklich als Dateisignatur angegeben, nicht als installierte Gesamtversion.
- SHA-256 der relevanten Funktionsdateien und ihre eindeutige Zuordnung zum vorhandenen Mod-Ordner. Menüdateien werden zusätzlich über den exakten Zielpfad und Hash geprüft.
- Die Funktion muss durch vorhandene und verifizierte Dateien belegt sein, nicht eingeschaltet. Fehlende, veränderte oder deinstallierte Dateien sowie mehrdeutige Zuordnungen erzeugen keinen Hinweis.
- Dokumentierte tatsächlich übereinstimmende Funktion und Spiel-/Mod-Version; sämtliche optionalen Varianten sind separat zu prüfen.

Auch im Archiv wird der Funktionsumfang anhand verifizierter Originaldateien geprüft, unabhängig davon, ob die Funktion nach der Installation automatisch eingeschaltet ist. Mod-Radar liest oder verändert dafür keine Benutzerkonfiguration. Hinweise beschränken sich auf einzelne gemeinsame Funktionen, nicht auf eine behauptete vollständige Austauschbarkeit.

## Erster geprüfter Kandidat: Almighty Geralt

- [Almighty Geralt (Nexus 15778)](https://www.nexusmods.com/witcher3/mods/15778): Autor nennt Schnellreise, automatische Beuteaufnahme und optionale weitere Funktionen. Laut Beschreibung sind die Optionen standardmäßig ausgeschaltet.
- [Fast Travel From Anywhere (Nexus 7157)](https://www.nexusmods.com/witcher3/mods/7157): separat angebotene Schnellreisefunktion, Version 2.2 laut Modseite. Unterschiedliche Varianten für verschiedene Spielversionen. Noch nicht freigegeben.
- Dieser Kandidat bleibt ungeprüft; das ausgewertete Vergleichsarchiv ist stattdessen Fast Travel Anywhere NG (14369).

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

Die integrierte Hilfe von Almighty Geralt 2.0 nennt für DX12 ausdrücklich den Dokumentenordner und die Datei `dx12user.settings`. Der Schalterzustand ist für die Funktionsumfangs-Prüfung bewusst irrelevant. Die Regel meldet nur eine bestätigte gemeinsame Kernfunktion, nicht vollständige Gleichwertigkeit.

### Fast Travel Anywhere NG (Nexus 14369, Version 1.0.2) – bestätigte gemeinsame Kernfunktion

Originalarchiv vom 2026-11-04.

| Originalpfad | SHA-256 |
| --- | --- |
| `mods/modFastTravelAnywhereNG/content/scripts/local/fast_travel_anywhere/fta_main.ws` | `3f5c79035b4dc641602e130af939873778ff444558161f7a14d556473c7bf07d` |
| `mods/modFastTravelAnywhereNG/content/info.json` | `ebd347a624cc98894defb2aa5c87ad6553a767bd9b896bcd44464801880e24e0` |

Die Version 1.0.2 bietet die gemeinsame Kernfunktion der Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser stehen zu müssen. Sie verändert jedoch den Ablauf beim Benutzen von Kartenmarkern und prüft zusätzlich Kampf, Schwimmen/Tauchen, Aufenthalt in der Luft, Dialoge, Zwischensequenzen, Bildüberblendungen, nahe deaktivierte Wegweiser und Innenräume mit aktiven Questzielen. Diese zusätzlichen Prüfungen sind im Schnellreise-Wrapper von Almighty Geralt 2.0 nicht vorhanden. Die Spiel-eigenen Einschränkungen wirken weiterhin; daraus folgt nicht, dass die beiden Mods sich in jeder Spielsituation gleich verhalten. Das README von Fast Travel Anywhere NG nennt 5.01 als getestete Spielversion. Eine Gleichwertigkeit auf 5.02 ist nicht durch einen Spieltest belegt.

**Entscheidung:** Eine Regel für die eindeutig belegte gemeinsame Schnellreise-Kernfunktion ist freigegeben. Sie erfordert die passenden Referenzversionen und Dateiprüfsummen sowie einen tatsächlich vorhandenen Mod-Ordner. Der Schnellreise-Schalter in `dx12user.settings` ist bewusst nicht Teil des Vergleichs. Die Hinweismeldung benennt ausdrücklich die zusätzlichen Schutzprüfungen und behauptet weder vollständige Austauschbarkeit noch geprüfte Laufzeitkompatibilität. Auch bei ausgeschalteter oder unbekannter Einstellung erscheint der Hinweis, sofern die Funktion durch die Dateien eindeutig belegt ist.

### All Quest Markers on Map Remaster (Nexus 13087, Version 1.12.0)

Originalarchiv vom 2026-12-02. Nach der Entscheidung, einzelne bestätigte Teilfunktionen unabhängig von anderen Mod-Funktionen zu melden, sind vier weitere Paarregeln freigegeben:

| Mod-Paar | Gemeinsame Kernfunktion | Unterschiede |
| --- | --- | --- |
| Almighty Geralt / AQM | Schnellreise zu entdeckten Wegweisern von der Karte aus | AQM hat separate Reiseoptionen, u. a. für Kampf und unentdeckte Wegweiser; unterschiedliche Sperren |
| Fast Travel Anywhere NG / AQM | Dieselbe Schnellreise-Kernfunktion | Unterschiedliche Schutzprüfungen und zusätzliche Kartenfunktionen |
| Almighty Geralt / AQM | Tatsächliche Symbole für noch nicht besuchte Orte | AG ändert den Entdeckungsstatus; AQM kann die Darstellung ändern, ohne Orte zwingend als entdeckt zu markieren |
| Almighty Geralt / AQM | Teleport zu eigenen Kartenmarkierungen | AG verwendet erste/letzte Markierung und Aktion; AQM Auswahl über die Karte |

Die optionalen AQM-Schlüssel für Reisen, Marker und POI-Darstellung sowie die entsprechenden AG-Skriptfunktionen belegen die jeweiligen gemeinsamen Teilfunktionen. Keine Aussage zu vollständiger Gleichwertigkeit, tatsächlicher Aktivierung oder Laufzeitkompatibilität.

Zusätzliche Prüfsignaturen (bereits oben aufgeführte AG-Dateien bleiben verpflichtend):

| Originalpfad | SHA-256 |
| --- | --- |
| `Mods/modAllQuestMarkersOnMapRemaster/content/scripts/local/AllQuestMarkersOnMapRemaster.ws` | `58165e8b9f1af315db56fd75d3358a49b0ea32b143fbc15d7cc226843f6d730b` |
| `bin/config/r4game/user_config_matrix/pc/AllQuestMarkersOnMapRemaster.xml` | `9ecc522436921bb3860e5a47990cbe1985f720cc7d7d924f2efeefb5b1deee28` |
| `mods/modAlmightyGeralt/content/scripts/local/qol/revealMapIcons.ws` | `8972cc97861cb940cbd528d2cadcdb89a5e60b38c9e965eaf9396aa51e91938e` |
| `mods/modAlmightyGeralt/content/scripts/local/ag_progress.ws` | `acda9b2361771f8549bc48f61539497d25db83fae525bec5df52984b0141b61e` |

## Funktionsinventar und nächste Vergleiche

Die fünf bereitgestellten Textdateien entsprechen den Dateien im AG-2.0-Originalarchiv. Das Menü enthält 562 Einträge, davon 42 Alias-Einträge: 520 eindeutige Kombinationen aus Gruppe und Schlüssel in 58 Gruppen. Darunter sind 225 Schalter, 117 Ganzzahlparameter, 86 Aktionen, 50 Auswahllisten und 42 Gleitkommaparameter. Das sind keine 520 eigenständigen Spielfunktionen: Parameter und Aktionen können zu derselben Funktion gehören. Die Gegenstands- und Begleiterkataloge zählen nicht als eigenständige Funktionen; Hook-Liste und Änderungsverlauf helfen bei der Zuordnung zur Implementierung.

Als Nächstes sollen Originalarchive eigenständiger Mods für folgende im AG-Menü vorhandene Fähigkeiten verglichen werden:
- Kein Fallschaden
- Unbegrenzte Ausdauer
- Automatische Beuteaufnahme
- Automatisches Nachfüllen bzw. Anwendung von Ölen
- Unbegrenzte Ausdauer von Plötze
- Erhaltung von Effekten nach Meditation
- Nachfüllen von Tränken und Bomben ohne Alkohol
- Freischalten von Schnellreise-Wegweisern

Diese Liste ist ausschließlich eine Recherchepriorität, keine veröffentlichte Erkennungsregel. Ein Eintrag wird erst in das Radar aufgenommen, wenn die gemeinsame Funktion auch in der anderen konkreten Mod-Version anhand ihrer Dateien belegt ist.

## Test 4 – Leben, Ausdauer und Fallschaden

Die folgenden konkreten Originalarchive wurden ausgewertet: PERFECT No Fall Damage (8621, 2.1.1), Geralt Cheats (13153, 1.1), Infinite Horse Stamina (13303, 1.1.0), Custom Health Regenaration (15637, 1) und God Mode – Play How You Want To (7249, V54). Es werden nur die belegten Teilfunktionen gemeldet; der Umfang aller anderen Module bleibt ungeprüft.

| Teilfunktion | Verglichene Implementierungen | Regeln |
| --- | --- | --- |
| Normaler Fallschaden | AG, PERFECT No Fall Damage, God Mode | 3 |
| Normale Ausdaueraktionen | AG, Geralt Cheats, God Mode | 3 |
| Pferdeausdauer beim normalen Galopp | AG, Geralt Cheats, Infinite Horse Stamina | 3 |
| Einstellbare Lebensregeneration auch im Kampf | AG, Custom Health Regenaration | 1 |
| Schutz vor gewöhnlichem Kampfschaden | AG, Geralt Cheats, God Mode | 3 |
| Tränke und Absude ohne zusätzliche Toxizität | AG, Geralt Cheats, God Mode (0 % einstellbar) | 3 |
| Kein Luftverbrauch beim gewöhnlichen Tauchen | AG, God Mode | 1 |

AG = Almighty Geralt 2.0. Insgesamt 17 neue Paarregeln, 22 mit den bisherigen Karten- und Reiseregeln. Die folgenden Grenzen sind bewusst berücksichtigt:
- Das modulare Geralt-Cheats-Archiv enthält unabhängige Skripte. Fehlende oder geänderte Einzeldateien schließen nur die zugehörigen Regeln aus. Ausdauer von Pferd und Geralt im selben Skript wird getrennt gemeldet.
- Custom Health Regenaration verändert feste Regenerationsattribute; AG berechnet die Heilung als Anteil der maximalen Vitalität. Kein Anspruch auf identische Regenerationsraten.
- God Mode verwendet zur Pferdeausdauer einen HUD-Pfad; die Unabhängigkeit von der Anzeige ist nicht belegt. Daher noch keine Regel dafür. Die deklarierte Regenerationsvariable allein belegt keine implementierte automatische Lebensregeneration. Geralt Cheats besitzt eine Luftabzug-Funktion, deren Abdeckung beim Tauchen noch nicht hinreichend belegt ist. Deshalb keine Luftregel dafür.
- Die weiteren Funktionen von God Mode sowie die Gegenstandsoptionen von Geralt Cheats bleiben bis zum gezielten Skriptvergleich offen.
- Exakte Signaturen stehen in `ModRadar.cs`; DNA der Originaldateien wird nur als SHA-256 und Pfad veröffentlicht, keine fremden Originalskripte. Die Prüfung belegt Funktionalität im Skript, keinen Spieltest.


## Test 6 – Beute, Traggewicht und Inventar

Originalarchive: Seamless AutoLoot Remastered (13081, 1.1.1), Auto Loot Herbs Remastered (13228, 1.4.0), No Inventory Weight Limit (14287, 1), Quick Access Stash (14825, 1) und Witcher's Quality of Life (13987, 1). Zusätzlich wurden die bereits vorliegenden AG-2.0- und God-Mode-V54-Dateien für die betroffenen Teilfunktionen geprüft.

| Teilfunktion | Verglichene Implementierungen | Neue Paarregeln |
| --- | --- | --- |
| Automatisches Plündern gewöhnlicher Leichen | AG, Seamless | 1 |
| Automatische Beuteaufnahme aus gewöhnlichen Behältern | AG, Seamless | 1 |
| Automatische Kräuteraufnahme | AG, Seamless, Auto Loot Herbs | 3 |
| Beute bei manueller Öffnung ohne Beutefenster übernehmen | AG, Seamless (bei geleertem Behälter) | 1 |
| Nahe Beute per Aktion einsammeln | AG, Seamless | 1 |
| Lagertruhe von unterwegs öffnen | AG, Quick Access Stash | 1 |
| Laufen/Sprinten bei übernormaler Last | AG, No Inventory Weight Limit, Witcher's QoL | 3 |
| Stufenanforderung beim Anlegen von Ausrüstung umgehen | AG, God Mode, Witcher's QoL | 3 |
| Gewöhnlichen Fallschaden unterbinden | Witcher's QoL gegenüber AG, PERFECT No Fall Damage und God Mode | 3 |
| Schnellreise-Kernfunktion | Witcher's QoL gegenüber AG/FTA/AQM, God Mode gegenüber AG/FTA/AQM/QoL | 7 |
| Schaden hoher Toxizität unterbinden | AG, Witcher's QoL | 1 |

25 neue Paarregeln, nun 47 insgesamt für 19 gemeinsame Teilfunktionen und 13 geprüfte Mod-Versionen. Die Schutz-, Filter-, Reichweiten- und Bedienungsunterschiede bleiben pro Regel sichtbar. Witcher's QoL hat bei Traggewicht eine feste Grenze von 99.999 und darf nicht als unbegrenzt bezeichnet werden; nur das Laufen bei Lasten unter dieser erhöhten Grenze ist als gemeinsame Funktion belegt. Der Schaden durch hohe Toxizität ist von der Toxizitätszunahme zu unterscheiden.

Auto Take All – Remastered (8921, 5.0.2) wurde in Test 6 untersucht, aber noch nicht freigegeben (siehe Test 7): Das bereitgestellte Archiv enthält vorkompilierte Skripte und ein Menü, keine überprüfbaren Skriptquellen. Die Menüoptionen allein genügen nicht. Vollständige Gleichwertigkeit, garantierte Questsicherheit und Laufzeitkompatibilität werden nicht behauptet. Die Fingerabdrücke stehen in `ModRadar.cs`; Originaldateien werden nicht veröffentlicht.


## Test 7 – Auto Take All: verifizierter Bytecode

Auto Take All – Remastered (Nexus 8921, 5.0.2) wird nun anhand der originalen vorkompilierten Datei, Metadaten und Menüdatei erkannt. Die Analyse erfolgte lokal und ausschließlich lesend mit einem eigenen Parser nach der MIT-lizenzierten Parser-Logik von [W3ModWorkbench](https://github.com/Faen668/W3ModWorkbench/tree/252c60dc7d6e557681b31e44eaeedf530955927bb) (PackedInt, ScriptBlob, Bytecode). Alle 95 Funktionskörper wurden dekodiert; Endpositionen und berechnete Instruktionsgrößen stimmen mit den gespeicherten Werten überein, ohne unbekannte Opcodes.

Die Aufrufketten belegen die Initialisierung des automatischen Sammlers, die Auswahl gewöhnlicher Behälter, Leichen und Kräuter, die Bereichssuche mit Modus- und Schutzprüfungen, die Direktaufnahme bei Interaktion sowie die manuelle Sammelaktion per Hotkey. Der Beutepfad überträgt Gegenstände tatsächlich ins Inventar; die Prüfung beruht daher nicht nur auf Menüoptionen oder Namen.

| Gemeinsame Teilfunktion | Vergleich mit | Neue Paarregeln |
| --- | --- | --- |
| Automatische Leichenbeute | AG, Seamless | 2 |
| Automatische Behälterbeute | AG, Seamless | 2 |
| Automatisches Kräutersammeln | AG, Seamless, Auto Loot Herbs | 3 |
| Direktaufnahme bei manueller Öffnung | AG, Seamless | 2 |
| Nahe Beute per Aktion | AG, Seamless | 2 |

Insgesamt 58 Regeln, 19 gemeinsame Teilfunktionen, 14 geprüfte Mod-Versionen. Unterschiede in Filtern, Reichweite, Bedienung und Schutzregeln bleiben bestehen; Nester und Pferdelager sind nicht als gemeinsame Funktion freigegeben. Auto Take All benötigt laut Installationsanleitung Shared Utils (Nexus 12997); dessen Installation wird vom Radar nicht geprüft und der Hinweis nennt diese Voraussetzung. Kein Spiel- oder Kompatibilitätstest. Geänderte oder fehlende Prüfdateien erzeugen keinen Hinweis. Es werden nur eigene Belegzusammenfassungen und SHA-256-Fingerabdrücke veröffentlicht, keine fremden Originaldateien oder dekodierten Skripte.


## Test 8 – Verbrauch und Handwerk

Die bereits vorliegenden Originalarchive von Almighty Geralt 2.0, Geralt Cheats 1.1 und God Mode V54 wurden für weitere Funktionen verglichen. AG-Skripte sind UTF-16LE-kodiert; Hashes beziehen sich auf die unveränderten Archivbytes. Die Regeln sind nach Teilfunktionen getrennt, insbesondere Tränke, Absude und Bomben, und prüfen die jeweils relevanten Funktionsdateien samt Konfigurationsdateien (Geralt Cheats: unabhängiges cheatItems-Skript).

| Gemeinsame Teilfunktion | Verglichene Implementierungen | Neue Paarregeln |
| --- | --- | --- |
| Trankladungen bei Benutzung nicht abziehen | AG, Geralt Cheats, God Mode | 3 |
| Absudladungen bei Benutzung nicht abziehen | AG, Geralt Cheats, God Mode | 3 |
| Bombenladungen beim normalen Wurf nicht abziehen | AG, Geralt Cheats, God Mode | 3 |
| Schwertölladungen bei normalen Treffern nicht abziehen | AG, God Mode | 1 |
| Normale Armbrustbolzen beim Schuss nicht verbrauchen | Geralt Cheats, God Mode | 1 |
| Nachladeanimation überspringen | AG, God Mode | 1 |
| Rezeptmengen von Schmiede-Bauplänen nullsetzen | AG, God Mode | 1 |
| Zutatenmengen gewöhnlicher Alchemierezepte nullsetzen | AG, God Mode | 1 |
| Gebühren für Sammelreparatur beim Schmied nullsetzen | AG, God Mode | 1 |

15 neue Regeln, insgesamt 73 Regeln, 28 gemeinsame Teilfunktionen, unverändert 14 konkrete Mod-Versionen. Die Nachweise: AG ag_items.ws blockiert Ladungsabzug für die jeweiligen Kategorien und füllt Ladungen bei Abfrage nach; God Mode playerWitcher.ws (einschließlich Mutagenpfad) und petard.ws überspringen Ladungsabzug im jeweiligen Verbrauchspfad. Geralt Cheats cheatItems.ws blockiert den allgemeinen Singleton-Abzug; der Bolzenpfad setzt den Debug-Fakt, dessen Prüfung in God Mode playerBoltProjectile.ws nachgewiesen ist. AG füllt Bolzen periodisch auf und wird bewusst nicht bei der Regel für verhinderten Verbrauch aufgeführt. AG ag_items.ws und God Mode r4Player.ws verhindern Ölladungsabnahme; ag_combat.ws und rangedWeapon.ws unterdrücken dieselbe Reload-Animation. Die Rezeptmengen werden in ag_crafttrade.ws und den jeweiligen craftingManager/alchemyManager-Skripten auf null geändert. Die Sammelreparaturgebühr wird in AG über GetTotalRepairCost und in God Mode über OnRepairAllItems auf null gesetzt. Keine Aussage über alle Spezialrezepte, andere Gebühren, einzelne Reparaturen, Nester, Haltbarkeit, Verbrauch von Nahrung oder vollständige Austauschbarkeit. AGs gebündelte Schalter und God Modes Einzelschalter ändern nicht den vorhandenen Funktionsumfang. Keine Spielprüfung; nur bestätigter gemeinsamer Skriptpfad. Originalskripte werden nicht veröffentlicht.

## Test 9 – Darstellung

Die Ausgabe gruppiert Ergebnisse nach Mod-Paar einschließlich Versionsbezeichnung und Quellen; die Reihenfolge der beiden Quellen ist für die Gruppierung unerheblich. Bei der Installationsvorschau bleibt auch der bereits vorhandene Anbieter eindeutig. Jede Funktion mit ihrem eigenen Hinweis bleibt sichtbar. Quellen erscheinen einmal je Paar als anklickbare Nexus-Links; der Textbericht enthält die vollständigen URLs. Die Systemprüfung zeigt die Anzahl gemeinsamer Funktionen. Die Erkennung, Fingerabdrücke und alle 73 Regeln aus Test 8 bleiben unverändert. Die Installationsvorschau bleibt schreibgeschützt und die Installation freiwillig.

## Test 10 – Händler und Schmiededienste

Almighty Geralt 2.0 und God Mode V54: sechs neue Regeln, eine zurückgezogen (78 Paarregeln, 33 Teilfunktionen, 14 Mod-Versionen). Originaldateien und Konfigurationen werden per SHA-256 geprüft.

- Händlergeld: beide erhöhen den Geldbestand beim Gespräch auf einen konfigurierbaren Mindestbetrag, mit unterschiedlichen Ausschlüssen. God Mode schließt Inventare mit Alchemisten-Tag aus, AG prüft endliche Kassen. Keine Gleichsetzung der Sortimentsfunktionen.
- Preise: AG multipliziert GetMerchantPriceModifier; God Mode skaliert die tatsächlichen GiveItem-/ReceiveItem-Preise und hat separate Faktoren und Basispreisoption. Gemeinsame prozentuale Preisänderung, keine identische Preisformel.
- Rückgabe von Verbesserungen: AG speichert vor der Aktion die Verbesserungsnamen und fügt sie danach hinzu. God Mode fügt im Entfernungspfad die ausgelesenen Verbesserungen hinzu. Gebühren sind separat.
- Zerlegen, Sockel hinzufügen, Verbesserungen entfernen: beide setzen das jeweilige actionPrice-Feld (beim Zerlegen auch Stapelpreis) auf null. AG setzt zusätzlich den Aktionsparameter auf null. God Modes üblicher Bestätigungs-/Abrechnungspfad übernimmt den übergebenen Preis ohne Neuberechnung; der Hinweis ist auf diese Preisfunktion im normalen Schmiedemenü begrenzt, kein Spieltest aller Sondermenüs.

Korrektur: Sammelreparatur aus Test 8 ist nicht mehr aktiv. God Mode setzt zwar den Preis der Bestätigung auf null, berechnet in RepairAll aber den Gesamtpreis erneut über die unveränderte GetTotalRepairCost-Funktion und zieht ihn ab. Darum keine bestätigte kostenlose Sammelreparatur; Einzelreparatur bleibt ebenfalls offen. Automatischer Schrottverkauf und Sortimentsauffüllung werden erst nach Vergleich weiterer Originalarchive freigegeben. Keine fremden Originalskripte veröffentlicht.

## Test 11 – vier Händler-Mods

Originalarchive: Customizable Merchant Prices (15188, 1.3), Moderately Rich Merchants (8212, 1.52), Totally Free Merchant Services (15763, 1.0), Auto Sell Junk – Remastered (10940, 2.0.1). 13 neue Paarregeln, nun 91 für 38 Teilfunktionen und 18 Mod-Versionen.

- Customizable Merchant Prices: MP_Price und GiveItem/ReceiveItem belegen Faktoren für tatsächliche Kauf- und Verkaufspreise. AG und God Mode sind Vergleichspartner (2 Regeln). Der Bereich 10–190 % und die Mindestgebühr von 1 bei positiven Preisen schließen Nullpreis-Dienste aus.
- Moderately Rich Merchants: SetupFunds, IncreaseFunds, GetFundsMax und GetDaysToIncreaseFunds belegen erhöhte Grundbeträge und Ein-Tages-Intervall. God Mode implementiert skalierbare Beträge und ein Tagesintervall als Option (2 Regeln). Nicht mit AGs Auffüllen auf einen Mindestbetrag beim Gespräch gleichgesetzt.
- Totally Free Merchant Services: getrennte Funktionsdateien für Zerlegen, Sockel und Verbesserungsentfernung setzen den Menüpreis auf null; bei Entfernung zusätzlich den Aktionsparameter. Gegen AG und God Mode je drei Regeln (6). Sammelreparatur: nur AG und Free Merchant Services für die Nullsetzung der Gesamtgebühr bei ausgerüsteten reparierbaren Gegenständen; Free Merchant Services ersetzt auch RepairAll und übergibt den Faktor null (1 Regel). Die God-Mode-Sammelreparatur bleibt ausdrücklich ausgeschlossen. Einzelreparatur, Herstellung und Reforging bleiben offen.
- Auto Sell Junk: lokaler Read-only-Parser auf Basis der MIT-lizenzierten W3ModWorkbench-Parserlogik (siehe Test 7). 134 Namen, 23 Funktionskörper bis Tabellenende vollständig dekodiert; alle berechneten Instruktionsgrößen stimmen. Initialisierung, Inventarlistener, Filter, Moduswahl und SellItem (RemoveItem/AddMoney) bzw. RecycleItem (AddAnItem/RemoveItem) nachgewiesen. Vergleich mit AGs automatischer Warteschlangen-/Inventarscan-Verarbeitung (2 Regeln). AG zerlegt kostenlos, ASJ prüft Kosten und Reserve; Unterschiede in Filter und Preisbasis bleiben sichtbar. Kein Questerfolg oder Spielkompatibilität behauptet.

Die Archivpfade und SHA-256-Werte werden exakt geprüft; Moderately Rich Merchants beginnt im Mod-Ordner ohne mods-Präfix und wird wie normale Mod-Archive zugeordnet. 7z-Inhalt lokal gelesen. Keine fremden Dateien veröffentlicht. Keine Spieltests.

## Test 12 – Status bei der Installationsvorschau

Auch eine abgeschlossene Prüfung ohne bestätigte gemeinsame Funktionen wird angezeigt. Die Meldung weist auf die begrenzte Abdeckung hin; sie ist keine Aussage über Konfliktfreiheit. Eine nicht abgeschlossene Prüfung erscheint als eigener Status. Bestehende positive Hinweise bleiben unverändert; die 91 Regeln und die Dateiprüfungen ändern sich nicht. Bei Aktionen ohne Radar-Vergleich (z. B. Deinstallation oder Update) wird kein solcher Status angezeigt.

## Test 13 – Ausrüstung und Haltbarkeit

Vier Originalarchive, neun zusätzliche Paarregeln, insgesamt 100 für 42 Teilfunktionen und 22 Mod-Versionen. Alle neuen Fingerabdrücke wurden aus den bereitgestellten Originalarchiven berechnet.

- Leveling Gear (13046, 1.0.29) und AG: drei Regeln für Aufwertung niedrigstufiger Schwerter und Rüstung bei Stufenaufstieg (AG GainLevel, MLG OnLevelGained), Anlegen (AG EquipItemInGivenSlot, MLG EquipItem) und normaler Beute (AG OnInteractionActivated, MLG ShowLoot/ProcessLoot). Beide fügen die jeweiligen autogen_fixed-Fähigkeiten hinzu; MLG speichert zusätzlich die skalierte Stufe, hat Kosten, Filter und optional Abwertung. AG hat einen Level-Abstand und wertet nicht ab. Keine Gleichsetzung der Lager-, Schmiede- oder Abwertungsfunktionen.
- No Level Requirements (13138, 1.0.1): HasRequiredLevelToEquipItem liefert true; die drei bestehenden Vergleichspartner AG, God Mode und Witcher's Quality of Life (drei Regeln). UI- und Sonderprüfungen können abweichen.
- Durability Control (13824, 5.1), Unbreakable Weapons and Armor (13200, 1.3) und Witcher's Quality of Life: drei Paarregeln für verhinderten normalen Verschleiß beim Kampf. DCTRL setzt bei 0 % Verlust den übergebenen Wert auf maximale Haltbarkeit; periodische Reparatur, Anlegen und Aufnahme sind zusätzliche Mechanismen. QoL interceptiert die Verringerung und setzt direkt den Maximalwert. Unbreakable entfernt den eigentlichen ReduceItemDurability-Pfad, stellt aber vorhandene Schäden nicht dadurch auf Maximalwert. Der RAR-Inhalt wurde lokal per libarchive gelesen. Beide Skriptdateien des RAR werden exakt geprüft.
- God Mode setzt in SetItemDurabilityScript zunächst den Maximalwert, danach kann der ursprüngliche geringere Wert wieder geschrieben werden; GetItemDurabilityRatio repariert bei seiner Abfrage. Kein bestätigter Schutz vor Verschleiß in diesem Pfad. AGs AG_RepairAll ist eine manuelle Reparaturaktion, kein Schutz vor Verschleiß. Keine Gleichsetzung mit den drei Verschleiß-Mods. Kein Spieltest, keine Originalskripte veröffentlicht.

## Test 14 – eindeutige Installationsschaltflächen

Bei bestätigten gemeinsamen Funktionen heißt die Schaltfläche „Trotzdem installieren“, sonst „Installieren“. Das Radar bleibt ein freiwilliger Hinweis. Updates, Reparaturen, Deinstallationen und andere Aktionen behalten ihre bisherigen Beschriftungen. 100 Vergleichsregeln bleiben unverändert. Deutsch, Englisch und vereinfachtes Chinesisch.


## Test 15 – Kampf, Hexerzeichen und Meditation

26 zusätzliche Paarregeln; insgesamt 126 Regeln, 64 gemeinsame Teilfunktionen und 26 konkrete Mod-Versionen. Grundlage sind die exakten SHA-256-Fingerabdrücke der geprüften Originaldateien und deren Funktionspfade. Keine Spieltests, keine Aussage über vollständige Austauschbarkeit oder Konfliktfreiheit.

- **Meditation:** Keep Buffs Through Meditation Remastered 3.2 (8811) und Keep Buffs Through Meditation V2.0 All-In-One 2.0 (13010) bewahren wie Almighty Geralt 2.0 zeitbegrenzte positive Effekte während der Meditation (drei Paarregeln). Die V2.0-Variante benötigt den entsprechenden Modus. Negative Effekte und Sonderfälle werden unterschiedlich behandelt; Almighty Geralt entfernt negative Effekte weiterhin.
- **Hexerzeichen:** Signs Tweaks Remaster 1.10.0 (13638) und Almighty Geralt: Zeichenintensität, Axii-Dialoge ohne erlernte Täuschung, verringerte Wirkungsresistenz bei wiederholtem Aard und Igni, normaler Yrden-Radius und -Dauer, alternative Yrden-Ladungen, Quen-Dauer, direkte Aard- und Igni-Schäden, Schaden der alternativen Yrden-Falle und automatische Quen-Erneuerung im Kampf (11 Regeln; Aard/Igni-Resistenz ist eine gemeinsame Regel). Zwei zusätzliche Regeln vergleichen die Quen-Dauer mit God Mode. Schilddauer bedeutet nicht Unzerbrechlichkeit.
- **Kampf:** Combat Tweaks Remaster 1.7.0 (13527) und Almighty Geralt: Schaden durch gewöhnliche Schwerthiebe, Faustschläge, Bolzen, direkte Bombentreffer, ausgewählte zeitbasierte Schadensarten, kritische Treffer, eingehender Schaden durch Menschen und Monster, Finisher- und Zerteilungswahrscheinlichkeit (10 Regeln). Die jeweiligen Filter, Rechenwege und Grenzfälle bleiben unterschiedlich.

Nicht als gleich eingestuft: Meditation an beliebigen Orten, unzerbrechliches Quen, unendliches Adrenalin gegenüber sofortigem Adrenalingewinn, garantierte Effekte gegenüber veränderten Wahrscheinlichkeiten. Jede Regel bleibt auf die tatsächlich nachgewiesene Teilfunktion begrenzt. Die Installation bleibt eine freie Entscheidung; die Warnungen setzen keinen aktivierten Ingame-Schalter voraus.


## Test 16 – Erfahrung und Fähigkeiten

14 neue Paarregeln, insgesamt 140 Regeln für 70 gemeinsame Teilfunktionen in 30 konkreten Mod-Versionen. Alle vier zusätzlichen Originalarchive wurden anhand ihrer ausführbaren Skripte und erforderlichen Einstellungsdateien geprüft. Das zweite Set Skill Points Per Level-Archiv war byteidentisch und wird nicht separat gezählt.

- **Always Full Exp (Remastered) 5.02 (820):** Stufenabzug bei gewöhnlichen Quests vor Spielende entfernen, auch in Almighty Geralt und God Mode vorhanden (drei Paarregeln). Die Mod setzt den XP-Faktor pauschal auf 1.0; AG setzt die Belohnungsstufe auf 0, God Mode hat separate Modi und DLC-Faktoren. Kein Gleichsetzen aller Schwierigkeits- oder Endspielregeln.
- **Set XP Multiplier 3.0 (967):** multipliziert gewährte XP in W3LevelManager.AddPoints. Quest- und Gegner-XP-Multiplikatoren sind jeweils auch in Almighty Geralt und God Mode vorhanden (sechs Paarregeln). Die Eingriffspunkte, Rundungen, Sonderfälle und einstellbaren Bereiche unterscheiden sich; kein allgemeiner Stopp sämtlicher XP bei AG unterstellt.
- **Set Skill Points Per Level 3.0 (981):** ersetzt in W3LevelManager.GainLevel die reguläre Belohnung. AGs OnLevelGained ergänzt Punkte, God Mode kann ergänzen oder einen festen Gesamtwert setzen. Gemeinsame Teilfunktion: Anzahl der Fähigkeitspunkte bei regulärem Stufenaufstieg erhöhen (drei Paarregeln).
- **Perks Always Active (General skills) 5.02 (13026):** festgelegte Gruppe gelernter, nicht gesperrter allgemeiner Fähigkeiten kann ohne belegten Fertigkeitsplatz wirken. AG synchronisiert virtuelle Fähigkeiten für mehrere Kategorien mit optionalem Limit. Unterschiede in der Speicherstand- und Effektverwaltung bleiben bestehen (eine Paarregel). Nur diese Archivvariante mit exakten Skriptfingerabdrücken; All skills nicht geprüft.
- **AG / God Mode:** beim gewöhnlichen Lernen und Aufwerten keine Fähigkeitspunkte verbrauchen (eine Paarregel). AG verhindert deren Ausgabe im Levelmanager, God Mode überspringt den Abzug im Lernpfad. Keine Gleichsetzung von Mutationskosten oder sonstigen Voraussetzungen.

Skill Point Progression und die All-skills-Variante von Perks Always Active lagen nicht vor und sind nicht aufgenommen. Keine Aussage über Spielkompatibilität, sichere Deinstallation oder vollständige Austauschbarkeit. Keine Originalskripte werden verteilt.
