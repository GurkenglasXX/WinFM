[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$App,
    [Parameter(Mandatory)][string]$Probe,
    [Parameter(Mandatory)][string]$OutDir
)

$ErrorActionPreference = 'Stop'

function Invoke-Probe {
    param([string]$Log, [string[]]$Arguments)
    Add-Content -Path (Join-Path $OutDir 'steps.txt') -Value "$(Get-Date -Format 'HH:mm:ss.fff') $($Arguments -join ' ')"
    & $Probe @Arguments *> (Join-Path $OutDir $Log)
    if ($LASTEXITCODE -ne 0) { throw "probe $($Arguments -join ' ') -> exit $LASTEXITCODE" }
}

function Get-LogMatchCount {
    param([string]$Pattern)
    @(Select-String -Path (Join-Path $env:LOCALAPPDATA 'WinFM\log.txt') -Pattern $Pattern).Count
}

$settingsDir = Join-Path $env:APPDATA 'WinFM'
New-Item -ItemType Directory -Force -Path $settingsDir | Out-Null
Set-Content -Path (Join-Path $settingsDir 'settings.json') -Value '{ "OpenSingleHit": true, "LauncherKey": "Tab" }'

Start-Process cmd.exe -ArgumentList '/k', 'title Kappa'
Start-Process explorer.exe -ArgumentList 'C:\WinFM'
Start-Sleep -Seconds 4

Start-Process -FilePath $App -ArgumentList '--exit-after', '90'
Start-Sleep -Seconds 5

# The only matching window comes to the front without Enter.
Invoke-Probe 'keys-open-1.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-1.txt' @('screenshot', (Join-Path $OutDir '1-open.png'))
Invoke-Probe 'keys-type-1.txt' @('type', 'kapp')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-2.txt' @('screenshot', (Join-Path $OutDir '2-window.png'))
if ((Get-LogMatchCount 'Aktiviert .*Kappa') -ne 1) { throw 'window was not activated exactly once' }

# No window matches and one app does: it starts, once.
Invoke-Probe 'keys-open-2.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'keys-type-2.txt' @('type', 'zeichentab')
Start-Sleep -Seconds 4
Invoke-Probe 'shot-3.txt' @('screenshot', (Join-Path $OutDir '3-app.png'))
if ((Get-LogMatchCount 'Gestartet .*charmap') -ne 1) { throw 'app was not started exactly once' }
if (@(Get-Process charmap -ErrorAction SilentlyContinue).Count -ne 1) { throw 'charmap is not running exactly once' }

# Several windows match, so nothing opens; Tab then leaves one app, which starts.
Start-Process cmd.exe -ArgumentList '/k', 'title Zeichen Eins'
Start-Process cmd.exe -ArgumentList '/k', 'title Zeichen Zwei'
Start-Sleep -Seconds 2
Invoke-Probe 'keys-open-3.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'keys-type-3.txt' @('type', 'zeichen')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-4.txt' @('screenshot', (Join-Path $OutDir '4-several.png'))
if ((Get-LogMatchCount 'Aktiviert |Gestartet ') -ne 2) { throw 'several hits must not open anything' }
Invoke-Probe 'keys-tab.txt' @('sendkeys', 'tab')
Start-Sleep -Seconds 4
Invoke-Probe 'shot-5.txt' @('screenshot', (Join-Path $OutDir '5-app-mode.png'))
if ((Get-LogMatchCount 'Gestartet .*charmap') -ne 2) { throw 'app mode did not start the only app' }
