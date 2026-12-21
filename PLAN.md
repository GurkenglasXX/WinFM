# WinFM – Umsetzungsplan (Entwicklung auf dieser Maschine)

## Umgebung (geprüft 2026-12-18)
- Windows 11 Pro 24H2, Build 26100.1742
- .NET SDK 9.0.314 (baut `net8.0-windows`), WindowsDesktop-Runtime 8.0.27 vorhanden → kein Install nötig
- git 2.51, Visual Studio 2022 vorhanden (optional zum Debuggen; Build läuft per `dotnet` CLI)
- Verzeichnis leer, noch kein Git-Repo

## Projektlayout
```
WinFM.sln
src/
  WinFM.Core/          net8.0-windows   Interfaces, Modelle, P/Invoke (NativeMethods), Module ohne UI
    Windows/           WindowEnumeration, WindowActivation, WindowInfo
    Capture/           WindowCapture, CaptureCache (WinEventHook)
    Launcher/          AppIndex (shell:AppsFolder), FuzzyMatcher
    Hotkeys/           IHotkeyService, RegisterHotkeyService, LowLevelHookHotkeyService
    Desktops/          IVirtualDesktopService, NullVirtualDesktopService, <Wrapper>  (Stufe 3)
    Settings/          AppSettings, SettingsStore (JSON in %AppData%\WinFM)
  WinFM.App/           net8.0-windows   WPF (+ UseWindowsForms nur für NotifyIcon)
    Overlay/           OverlayWindow.xaml, OverlayViewModel, Tile
    Tray/              TrayIcon
    SettingsUi/        SettingsWindow.xaml (Stufe 2)
tools/
  WinFM.Probe/         Konsolen-Diagnosetool für meine Selbsttests (siehe unten)
tests/
  WinFM.Tests/         xUnit: reine Logik (Filterregeln, Fuzzy-Ranking, Settings-Roundtrip, Build→Support-Mapping)
NOTES.md               Stand je Stufe: funktioniert / Einschränkungen / Testschritte
```
Entscheidungen:
- P/Invoke handgeschrieben mit `LibraryImport` (source-generated, keine zusätzliche Abhängigkeit).
- Kein MVVM-Framework; ein schlankes ViewModel mit `INotifyPropertyChanged` reicht.
- Logging: einfacher File-Logger nach `%LocalAppData%\WinFM\log.txt` (kein Serilog o. ä.).
- Zielframework bleibt `net8.0-windows`, obwohl .NET 8 seit Nov. 2026 aus dem Support ist. Upgrade nur bei konkreten Problemen, dann direkt auf `net10.0-windows` (LTS), kein Zwischenschritt über .NET 9.
- Nur WPF für die Vorschauen (Bitmaps in `Image`), keine WinForms-Hosts – siehe Machbarkeitsanalyse.

## Wie ich selbst teste (ohne physische Tastatur/Maus)
`WinFM.Probe` mit Unterbefehlen, deren Ergebnisse ich direkt auswerten kann:
- `probe windows` → Tabelle aller Top-Level-Fenster inkl. Filterentscheid und Grund (cloaked, toolwindow, desktop-id …)
- `probe capture <outdir>` → PNG je Fenster + welche Capture-Stufe gegriffen hat; die PNGs sehe ich mir an (Bild-Lesen)
- `probe activate <hwnd|titel>` → Aktivierung testen, danach `GetForegroundWindow` vergleichen
- `probe sendkeys <combo>` → simuliert Hotkeys per `SendInput` (prüft RegisterHotKey- und LL-Hook-Pfad)
- `probe screenshot <file>` → Screenshot des Bildschirms, um das Overlay visuell zu prüfen
- `probe apps <query>` (Stufe 2), `probe desktops` (Stufe 3: Build, Liste, aktueller Desktop, Selbsttest)

Test-Fenster für Stufe 1: Explorer, Notepad, Edge/Chrome (GPU), Rechner (UWP), VS, ein minimiertes Fenster, ein Fenster auf einem zweiten virtuellen Desktop.
Grenzen meiner Selbsttests: echtes Startmenü-Verhalten bei physischer Win-Taste, Multi-Monitor/DPI-Mix und elevated Fenster kann ich nur eingeschränkt prüfen → explizit in NOTES.md als „bitte manuell testen".

## Ablauf Stufe 1 (je Schritt ein Commit, Build + Probe-Test vor Commit)
1. `git init`, `.gitignore` (VisualStudio-Template), Solution + Projekte, leere Interfaces → `dotnet build`
2. NativeMethods + WindowEnumeration inkl. Cloak/Desktop-Unterscheidung → `probe windows`, Unit-Tests der Filterlogik
3. WindowCapture (PrintWindow → Schwarz-Erkennung → Cache → Icon-Kachel) + CaptureCache per Foreground-WinEventHook → `probe capture`
4. Tray-Grundgerüst + Hotkey `Ctrl+Alt+Space` (RegisterHotKey) → `probe sendkeys`
5. OverlayWindow: Vollbild auf Monitor mit Maus, Grid, Suchfeld, Live-Filter, Tastatur/Maus-Navigation, asynchrones Nachladen der Bilder → `probe screenshot`
6. WindowActivation mit Fallback-Kette → `probe activate` + Ende-zu-Ende über Overlay
7. NOTES.md (funktioniert / Einschränkungen / getestet auf 26100.1742 / Testschritte) → **Stopp, Abnahme**

## Ablauf Stufe 2
1. AppIndex über `shell:AppsFolder` (Win32 + UWP), FuzzyMatcher + Tests → `probe apps`
2. Launcher-Fallback im Overlay (App-Kacheln bei 0 Fenstertreffern), Start per AUMID
3. SettingsStore + SettingsWindow (Autostart HKCU\Run, Hotkey-Auswahl, VD-Schalter als Platzhalter)
4. LowLevelHookHotkeyService (eigener Thread + Message-Loop, Startmenü-Unterdrückung via Dummy-Key), Umschalten zur Laufzeit
5. NOTES.md inkl. UIAccess-Dokumentation → **Stopp, Abnahme**

## Ablauf Stufe 3
1. Bibliothekswahl verifizieren: welches Paket unterstützt 26100 nachweislich (Slions.VirtualDesktop vs. VirtualDesktopAccessor.dll) → Entscheidung in NOTES.md
2. Wrapper hinter `IVirtualDesktopService`, Build-Erkennung, Selbsttest, Fallback auf Null-Implementierung, Log + Tray-Hinweis
3. Laufzeit-Schalter im Tray/Settings (init / dispose)
4. Desktop-Leiste im Overview (wechseln, anlegen, entfernen, Fenster nach Desktop), Cache-Vorschauen für Fenster anderer Desktops
5. NOTES.md → **Stopp, Abnahme**

## Git / Gitea
- Lokale Commits, sprechende Messages. Remote auf `git.sds-systemtechnik.de:3000` erst nach Freigabe (Repo-Name/-Pfad von dir).
- Kein Push zu GitHub o. ä.

## Laufzeit / Bedienung während der Entwicklung
- `dotnet run --project src/WinFM.App` startet die Tray-App; nur eine Instanz (Mutex), damit Test-Läufe sich nicht doppeln.
- `--exit-after <sek>` als Debug-Option, damit meine Testläufe sich selbst beenden und keine Hotkeys/Hooks verwaist zurückbleiben.
