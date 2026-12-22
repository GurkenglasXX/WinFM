# WinFM – Stand

## Stufe 1: Fenster-Overview (abgenommen 21.12.2026)

Getestet auf Windows 11 Pro 24H2, Build 26100.1742, .NET-Desktop-Runtime 8.0.27.

### Funktioniert
- Tray-App mit Single-Instance; `Strg+Alt+Leertaste` öffnet und schließt die Übersicht.
- Übersicht im Vollbild auf dem Monitor unter dem Mauszeiger, Raster mit Fenster-Vorschauen.
  Die Vorschauen laden asynchron nach. Ist eine Aufnahme schwarz, nimmt WinFM das letzte gute Bild aus dem Cache,
  für minimierte Fenster ohne Cache das Fenster-Icon.
- Tippfilter über Titel und Prozessname, mehrere Suchwörter müssen alle passen.
  Er ist fehlertolerant: ab 4 Zeichen 1 Tippfehler, ab 8 Zeichen 2 (Damerau-Levenshtein, Vertauscher zählen einfach).
  Beispiel: `nootion` findet „Notion“. Exakte Treffer stehen vor fehlertoleranten.
- Bedienung: Pfeiltasten wählen, Enter oder Klick wechselt, Esc leert den Filter oder schließt.
  Ein Klick neben die Kacheln schließt ebenfalls, und das Overlay schließt sich, sobald es den Fokus verliert.
- Aktivierung mit Fallback-Kette: Minimierte Fenster werden zuerst wiederhergestellt.
  Danach versucht WinFM `SetForegroundWindow`, dann `AttachThreadInput`, zuletzt eine leere synthetische Mauseingabe.
  Die Stufe, die gegriffen hat, steht im Log.
- Log: `%LocalAppData%\WinFM\log.txt`.

### Einschränkungen / bekannt
- Die Copilot-Taste lässt sich per `RegisterHotKey` nicht belegen, weil die Shell die Kombination hält. Gelöst in Stufe 2 mit dem eigenen Tastatur-Hook.
- Die UWP-Kachel „Einstellungen“ zeigt weder Vorschau noch Icon (App vermutlich angehalten; kein Paket-Logo-Fallback).
- Fenster mit erhöhten Rechten (als Administrator gestartet, z. B. Task-Manager, LocalSend) blockiert Windows für WinFM ohne Admin-Rechte (UIPI).
  Bei der Abnahme bestätigt, Entscheidung: vorerst so lassen.
  - Ein minimiertes Admin-Fenster bleibt minimiert. `SetForegroundWindow` geht zwar durch, das Wiederherstellen aber nicht.
    Das Log meldet trotzdem „Aktiviert (Direct)“, weil die Prüfung nur auf das Vordergrundfenster schaut.
  - Die Vorschau zeigt nur das Icon, weil `PrintWindow` blockiert wird.
  - Mögliche Lösungen: UIAccess (Stufe 2, siehe PLAN), WinFM als Admin starten, oder Fehlschlag erkennen und eine Bildschirmkopie als Vorschau nehmen.
- Virtuelle Desktops: Fenster anderer Desktops werden ausgeblendet. Den Wechsel dorthin bringt erst Stufe 3.
- Einmal ging in einem frühen Sandbox-Lauf das Overlay vor dem Tippen zu, und die Tasten landeten im Explorer.
  Die Ursache ist ungeklärt; in über 15 Folgeläufen trat es nicht mehr auf.

### Automatisch getestet
- 78 Unit-Tests (`dotnet test`): Fensterfilter, Capture-Kette, Cache, Raster, Navigation, Aktivierungskette, fehlertoleranter Filter.
- Ende-zu-Ende in der Windows Sandbox, siehe unten. Szenarien:
  - `smoke`: Overlay, Filter, Aktivierung.
  - `activation`: minimierte Fenster, Aktivierung aus dem Hintergrund.
  - `fuzzy`: Ranking und Tippfehler.

### Bitte manuell testen
1. `dotnet build`, dann `src\WinFM.App\bin\Debug\net8.0-windows\WinFM.App.exe` starten und das Tray-Icon prüfen.
2. `Strg+Alt+Leertaste` auf jedem der drei Monitore: Die Übersicht erscheint auf dem Monitor mit dem Mauszeiger, und die Vorschauen sind scharf (gemischte DPI).
3. Mit Edge/Chrome (GPU), Rechner (UWP), VS und einem minimierten Fenster: Haben alle eine Vorschau oder ein Icon?
4. Tippfehler wie `nootion` oder `visul stduio`, dann Enter: Kommt das richtige Fenster nach vorne?
5. Ein als Administrator gestartetes Fenster auswählen: Wird es aktiviert oder nicht (Log prüfen)?
6. Esc und ein Klick daneben schließen die Übersicht. Ein zweiter Druck auf den Hotkey schließt sie auch.

## Stufe 2: Launcher, Einstellungen, eigener Hotkey (zur Abnahme, 21.12.2026)

### Funktioniert
- **App starten:** Passt kein offenes Fenster, zeigt die Übersicht App-Kacheln mit Icon („Keine passenden Fenster – App starten:“).
  Enter oder Klick startet die App über `explorer shell:AppsFolder\<ID>`.
  - Grundlage ist dieselbe Liste wie „Alle Apps“ im Startmenü: Win32-Programme, Store-Apps und Browser-Web-Apps (z. B. Notion als Brave-App).
  - Der Start läuft ohne Admin-Rechte.
  - Die Liste lädt beim Start und bei jedem Öffnen der Übersicht im Hintergrund neu (bei dir 252 Apps, 300–500 ms).
- **Gleiche Fehlertoleranz** für Fenster und Apps (`FuzzyMatcher`).
  Apps werden gerankt nach Fehlerzahl, dann Treffer am Wortanfang vor Treffer mitten im Wort, dann kürzerer Name.
- **App-Modus per Taste:** Passen Fenster, die man nicht meint (z. B. ein Terminal mit „notion“ im Titel), wechselt die Umschalttaste zu den App-Treffern für denselben Suchbegriff.
  - Standard ist ↓, und eine Pfeiltaste wechselt nur am Rand des Rasters. Tab wechselt sofort.
  - ↑ aus der obersten Reihe führt zurück.
- **Einzigen Treffer ohne Enter öffnen** (Einstellung, standardmäßig aus; Nachtrag 22.12.2026): Bleibt beim Tippen genau ein Treffer übrig,
  wechselt WinFM sofort zu dem Fenster oder startet die App. Das gilt auch, wenn nach dem Wechsel in den App-Modus nur eine App übrig ist.
  - Beim Löschen von Zeichen und bei leerem Suchfeld öffnet sich nichts.
  - Es gibt bewusst keine Tipp-Pause: Wer weitertippt, tippt in das geöffnete Fenster.
  - Offene Fenster haben Vorrang vor Apps, auch wenn der Suchbegriff nur zufällig im Titel steht.
- **Schließen-Kreuz** auf der ausgewählten Fensterkachel (rot beim Darüberfahren). Es schickt `WM_CLOSE` wie das Kreuz in der Titelleiste.
  Fragt die App vorher nach, erscheint ihr Dialog wie gewohnt. Die Kachel verschwindet, sobald das Fenster weg ist.
- **Hotkey frei wählbar:**
  - Ohne Win-Taste nutzt WinFM `RegisterHotKey`.
    Ist die Kombination belegt, versucht WinFM es alle 5 s erneut, mit Tray-Hinweis. Das Anmelden löst dabei nichts aus.
  - Mit Win-Taste, auch für die Copilot-Taste (= Win+Umschalt+F23), nutzt WinFM einen eigenen Tastatur-Hook (`WH_KEYBOARD_LL`).
    Er schluckt die Kombination, eine Dummy-Taste verhindert das Startmenü.
    Da der Hook kein Vordergrundrecht bekommt, holt sich die Übersicht über die Aktivierungskette nach vorne.
- **Einstellungen** (Tray → „Einstellungen …“ oder Start mit `--settings`):
  - Hotkey per Tastendruck aufnehmen, auch Win-Kombinationen und die Copilot-Taste. Solange das Feld den Fokus hat, läuft dafür der Tastatur-Hook.
  - Umschalttaste für den App-Modus.
  - „Einzigen Treffer ohne Enter öffnen“.
  - „Mit Windows starten“ (`HKCU\…\Run`).
  - Platzhalter „Virtuelle Desktops“.
  Gespeichert wird in `%AppData%\WinFM\settings.json`, alles gilt sofort, ohne Neustart.
  Solange das Fenster offen ist, ist der Hotkey ausgesetzt.

### Einschränkungen / bekannt
- Admin-Fenster (UIPI): Der Tastatur-Hook sieht keine Tasten, solange ein Admin-Fenster im Vordergrund ist. Mit `RegisterHotKey` funktioniert der Hotkey dort weiterhin.
  Schließen per Kreuz, Aktivieren und Vorschau von Admin-Fenstern bleiben blockiert, wie in Stufe 1. Lösung: UIAccess, siehe unten.
- Nutzt du die Copilot-Taste als Hotkey, muss eine Zuordnung von F23 in PowerToys Keyboard Manager entfernt werden (derzeit F23 → Play/Pause).
- Die Startmenü-Liste enthält auch Weblinks und Deinstallationsprogramme. Sie werden nicht ausgefiltert.

### UIAccess (nicht umgesetzt, zur Entscheidung)
Mit `uiAccess="true"` im Manifest darf eine Anwendung ohne Admin-Rechte die UIPI-Sperre umgehen.
Bildschirmlupe und Sprachausgabe nutzen das. Für WinFM hieße das:
- Admin-Fenster ließen sich aktivieren, wiederherstellen und schließen, und die Vorschau per `PrintWindow` ginge auch dort.
- Der Hook sähe Tasten auch über Admin-Fenstern.

Voraussetzungen (Windows erzwingt sie, sonst startet die EXE nicht):
1. Die EXE ist mit einem Code-Signing-Zertifikat signiert, dem der Rechner vertraut.
   Intern genügt ein selbst erstelltes Zertifikat in `LocalMachine\Root` und `LocalMachine\TrustedPublisher`.
2. Die EXE liegt an einem geschützten Ort, z. B. `C:\Program Files\WinFM\`.
3. Daraus folgt: Für jeden Build sind signieren und installieren nötig, beides mit Admin-Rechten.
   Das Entwickeln läuft weiter ohne UIAccess. Eine Release-Variante mit Manifest-Schalter und Installationsskript wäre der Weg.

### Automatisch getestet
- 141 Unit-Tests (`dotnet test`), neu dazu: FuzzyMatcher/AppIndex, Hotkey-Parser und -Matcher, Einstellungen, Autostart, Startoptionen.
- Sandbox-Szenarien, neu dazu:
  - `launcher`: Tippfehler → App startet.
  - `modes`: ↓/↑ App-Modus, Start, Schließen-Kreuz.
  - `single-hit`: einziger Treffer öffnet Fenster bzw. App ohne Enter, mehrere Treffer nicht, App-Modus.
  - `hotkey-retry`: belegter Hotkey, danach übernommen.
  - `hotkey-hook`: Win+Umschalt+F23, kein Startmenü.
  - `settings`: Abbrechen/Esc, Hotkey aufnehmen (auch Copilot-Kombination), Umschalttaste, Autostart, sofort wirksam.

### Bitte manuell testen
1. WinFM beenden, `dotnet build`, neu starten.
2. Tray → „Einstellungen …“: Strg+Alt+Leertaste neu aufnehmen, speichern, Hotkey prüfen.
3. In PowerToys die F23-Zuordnung entfernen, in den Einstellungen ins Hotkey-Feld klicken, die Copilot-Taste drücken, speichern. Copilot-Taste erneut drücken: Die Übersicht kommt, Copilot und Startmenü nicht.
4. Mit dem Copilot-Hotkey und einem Admin-Fenster im Vordergrund (Task-Manager): Erwartet ist, dass nichts passiert (UIPI).
5. Eine geschlossene App mit Tippfehler suchen (z. B. `nootion`), Enter: Sie startet.
6. Mit einem Fenster, das zum Suchbegriff passt: ↓ in der untersten Reihe führt zu den Apps, ↑ zurück.
7. Ein Fenster per Kreuz schließen, auch eines mit ungespeicherten Änderungen: Der Speichern-Dialog der App muss erscheinen.
8. „Mit Windows starten“ setzen, abmelden und anmelden.

## Selbsttests in der Windows Sandbox
```powershell
.\tools\sandbox\Invoke-SandboxTest.ps1 -Scenario .\tools\sandbox\scenarios\smoke.ps1 [-SkipPublish] [-Monitor '\\.\DISPLAY3']
```
- Das Skript publiziert App und Probe self-contained nach `artifacts\sandbox\bin`, startet die Sandbox und schiebt ihr Fenster ohne Aktivierung auf `-Monitor`.
  Holt sich die Sandbox den Fokus, gibt das Skript ihn zurück.
- Die Ergebnisse liegen unter `artifacts\sandbox\runs\<Zeit>-<Szenario>\`: Screenshots, `steps.txt`, `winfm-log.txt`, `host.txt`, bei Fehlern `error.txt`.
- Es darf nur eine Sandbox gleichzeitig laufen. Das Skript wartet vorher darauf und schließt danach den Client, der nach dem Shutdown oft offen bleibt.
- Im Gast gibt es keine Store-Apps (auch kein Notepad). Die Szenarien nutzen deshalb `cmd` mit eigenem Titel.
  Diese Titel dürfen keine Teilstrings von „Administrator“ sein.
- Fährt die Maus während eines Laufs über das Sandbox-Fenster, bewegt sie auch den Mauszeiger im Gast.
