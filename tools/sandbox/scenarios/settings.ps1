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

# Esc cancels: the window closes and nothing is saved.
$first = Start-Process -FilePath $App -ArgumentList '--settings' -PassThru
Start-Sleep -Seconds 5
Invoke-Probe 'keys-cancel.txt' @('sendkeys', 'ctrl+alt+j', 'esc')
Start-Sleep -Seconds 1
Invoke-Probe 'windows-cancelled.txt' @('windows')
if (Select-String -Path (Join-Path $OutDir 'windows-cancelled.txt') -Pattern 'Einstellungen' -Quiet) { throw 'settings window still open after Esc' }
if (Test-Path (Join-Path $env:APPDATA 'WinFM\settings.json')) { throw 'cancel saved the settings' }
Stop-Process -Id $first.Id -Force
$first.WaitForExit()

Start-Process -FilePath $App -ArgumentList '--settings', '--exit-after', '90'
Start-Sleep -Seconds 5
# Started from the background the window has no foreground right: keys belong to the other program and are not recorded.
Invoke-Probe 'keys-background.txt' @('sendkeys', 'ctrl+alt+j')
Invoke-Probe 'activate.txt' @('activate', 'Einstellungen')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-1.txt' @('screenshot', (Join-Path $OutDir '1-settings.png'))

# Focus starts in the hotkey field; tab order: hotkey, app-mode key, single hit, autostart.
Invoke-Probe 'keys-copilot.txt' @('sendkeys', 'win+shift+f23')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-copilot.txt' @('screenshot', (Join-Path $OutDir '1b-copilot.png'))
Invoke-Probe 'keys-record.txt' @('sendkeys', 'ctrl+alt+k')
Start-Sleep -Seconds 1
Invoke-Probe 'keys-launcher.txt' @('sendkeys', 'tab', 'down', 'tab', 'space', 'tab', 'space')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-2.txt' @('screenshot', (Join-Path $OutDir '2-edited.png'))
Invoke-Probe 'keys-save.txt' @('sendkeys', 'enter')
Start-Sleep -Seconds 2

Copy-Item (Join-Path $env:APPDATA 'WinFM\settings.json') (Join-Path $OutDir 'settings.json')
if (-not (Get-Content (Join-Path $OutDir 'settings.json') -Raw | ConvertFrom-Json).OpenSingleHit) { throw 'OpenSingleHit not saved' }
& reg.exe query 'HKCU\Software\Microsoft\Windows\CurrentVersion\Run' /v WinFM *> (Join-Path $OutDir 'autostart.txt')

# The new hotkey works right away.
Invoke-Probe 'keys-new.txt' @('sendkeys', 'ctrl+alt+k')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-3.txt' @('screenshot', (Join-Path $OutDir '3-new-hotkey.png'))
