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

Start-Process cmd.exe -ArgumentList '/k', 'title Notes'
Start-Sleep -Seconds 3

Start-Process -FilePath $App -ArgumentList '--settings', '--exit-after', '90'
Start-Sleep -Seconds 5
Invoke-Probe 'shot-1.txt' @('screenshot', (Join-Path $OutDir '1-settings.png'))

# Focus starts in the hotkey field; tab order: hotkey, app-mode key, autostart.
Invoke-Probe 'keys-record.txt' @('sendkeys', 'ctrl+alt+k')
Start-Sleep -Seconds 1
Invoke-Probe 'keys-launcher.txt' @('sendkeys', 'tab', 'down', 'tab', 'space')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-2.txt' @('screenshot', (Join-Path $OutDir '2-edited.png'))
Invoke-Probe 'keys-save.txt' @('sendkeys', 'enter')
Start-Sleep -Seconds 2

Copy-Item (Join-Path $env:APPDATA 'WinFM\settings.json') (Join-Path $OutDir 'settings.json')
& reg.exe query 'HKCU\Software\Microsoft\Windows\CurrentVersion\Run' /v WinFM *> (Join-Path $OutDir 'autostart.txt')

# The new hotkey works right away.
Invoke-Probe 'keys-new.txt' @('sendkeys', 'ctrl+alt+k')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-3.txt' @('screenshot', (Join-Path $OutDir '3-new-hotkey.png'))
