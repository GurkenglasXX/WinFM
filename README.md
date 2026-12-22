# WinFM

Fensterübersicht für Windows, angelehnt an KDE Plasma. Hotkey drücken, lostippen, Enter, fertig.

## Was es kann

- Alle offenen Fenster als Vorschau auf einen Blick
- Fenster per Tippen finden, auch mit Tippfehlern (`nootion` findet Notion)
- Kein passendes Fenster offen? Dann startet WinFM die App
- Virtuelle Desktops wechseln, anlegen, umbenennen, entfernen
- Fenster per Maus auf einen anderen Desktop ziehen

## Installation

Voraussetzung: Windows 11 und das .NET SDK (8 oder neuer) mit .NET 8 Desktop Runtime.

```powershell
dotnet build src\WinFM.App -c Release
.\src\WinFM.App\bin\Release\net8.0-windows\WinFM.App.exe
```

WinFM läuft danach im System-Tray.

## Bedienung

| Taste / Maus | Aktion |
|---|---|
| `Strg+Alt+Leertaste` | Übersicht öffnen / schließen |
| Tippen | Fenster suchen, auf allen Desktops |
| Pfeiltasten | Auswählen |
| `Enter` oder Klick | Zum Fenster wechseln / App starten |
| `↓` in der untersten Reihe | Apps statt Fenster anzeigen, `↑` zurück |
| `Esc` | Suche leeren / schließen |
| Kreuz auf der Kachel | Fenster schließen |
| Kachel auf Desktop ziehen | Fenster verschieben |
| Klick auf Desktop | Desktop wechseln |
| Klick auf Desktop-Namen | Umbenennen |
| `+` / Kreuz in der Leiste | Desktop anlegen / entfernen |

## Einstellungen

Rechtsklick auf das Tray-Icon → **Einstellungen …**

- **Hotkey:** ins Feld klicken und Kombination drücken. Win-Kombinationen und die Copilot-Taste gehen auch.
- **Taste für den App-Modus:** `↓`, `→` oder `Tab`
- **Einzigen Treffer ohne Enter öffnen:** spart das Enter, sobald nur noch ein Treffer übrig ist
- **Mit Windows starten**
- **Virtuelle Desktops in der Übersicht**

## Gut zu wissen

- Fenster, die als Administrator laufen, zeigen nur ihr Icon und lassen sich nur eingeschränkt steuern.
- Virtuelle Desktops sind auf Windows 11 24H2 getestet. Passt die Windows-Version nicht, blendet WinFM die Leiste aus, der Rest läuft normal.
- Etwas klemmt? Das Log liegt unter `%LocalAppData%\WinFM\log.txt`.

Technische Details stehen in [NOTES.md](NOTES.md).
