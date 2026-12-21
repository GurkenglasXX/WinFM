# WinFM – Stand

## Stufe 1: Fenster-Overview (zur Abnahme, 21.12.2026)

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
- Die Copilot-Taste lässt sich nicht direkt belegen, weil die Shell die Kombination hält.
  Workaround: Die Taste in PowerToys Keyboard Manager auf `Strg+Alt+Leertaste` umlegen.
  Ein eigener Low-Level-Hook ist für Stufe 2 vorgesehen, aber nur auf Wunsch.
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
