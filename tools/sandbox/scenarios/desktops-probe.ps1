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

# Desktop calls of the probe without WinFM: does the guest support virtual desktops, and what do the calls do?
Start-Process cmd.exe -ArgumentList '/k', 'title Kappa'
Start-Process cmd.exe -ArgumentList '/k', 'title Sigma'
Start-Sleep -Seconds 3

Invoke-Probe '01-list.txt' @('desktops')
Invoke-Probe '02-create.txt' @('desktops', 'create')
Invoke-Probe '03-move.txt' @('desktops', 'move', 'Kappa', '2')
Invoke-Probe '04-windows.txt' @('windows')
Invoke-Probe '05-capture.txt' @('capture', (Join-Path $OutDir 'capture'))
Invoke-Probe '06-switch.txt' @('desktops', 'switch', '2')
Start-Sleep -Seconds 1
Invoke-Probe '07-shot.txt' @('screenshot', (Join-Path $OutDir '1-desktop2.png'))
Invoke-Probe '08-windows.txt' @('windows')

# Activating a window on another desktop: does Windows switch by itself?
Invoke-Probe '09-activate.txt' @('activate', 'Sigma')
Start-Sleep -Seconds 1
Invoke-Probe '10-list.txt' @('desktops')
Invoke-Probe '11-windows.txt' @('windows')
Invoke-Probe '12-shot.txt' @('screenshot', (Join-Path $OutDir '2-sigma.png'))

Invoke-Probe '13-remove.txt' @('desktops', 'remove', '2')
Start-Sleep -Seconds 1
Invoke-Probe '14-windows.txt' @('windows')
