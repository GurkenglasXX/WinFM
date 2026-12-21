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

$settingsDir = Join-Path $env:APPDATA 'WinFM'
New-Item -ItemType Directory -Path $settingsDir -Force | Out-Null
Set-Content -Path (Join-Path $settingsDir 'settings.json') -Value '{ "Hotkey": "Copilot" }'

Start-Process cmd.exe -ArgumentList '/k', 'title Notes'
Start-Sleep -Seconds 3

Start-Process -FilePath $App -ArgumentList '--exit-after', '60'
Start-Sleep -Seconds 4

# Copilot key = Win+Shift+F23: overlay opens, start menu stays closed.
Invoke-Probe 'keys-copilot.txt' @('sendkeys', 'win+shift+f23')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-overlay.txt' @('screenshot', (Join-Path $OutDir '1-overlay.png'))
Invoke-Probe 'keys-esc.txt' @('sendkeys', 'esc')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-after.txt' @('screenshot', (Join-Path $OutDir '2-after.png'))

# The old default must no longer react.
Invoke-Probe 'keys-old.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-old.txt' @('screenshot', (Join-Path $OutDir '3-old-hotkey.png'))
