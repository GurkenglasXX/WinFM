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
Start-Process cmd.exe -ArgumentList '/k', 'title Kappa' -WindowStyle Minimized
Start-Process cmd.exe -ArgumentList '/k', 'title Lambda' -WindowStyle Minimized
Start-Process explorer.exe -ArgumentList 'C:\WinFM'
Start-Sleep -Seconds 3

Invoke-Probe 'windows-before.txt' @('windows')

# Probe runs in the background: exercises restore and the fallback stages.
Invoke-Probe 'activate-kappa.txt' @('activate', 'Kappa')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-probe-kappa.txt' @('screenshot', (Join-Path $OutDir '1-probe-kappa.png'))
Invoke-Probe 'activate-notes.txt' @('activate', 'Notes')

Start-Process -FilePath $App -ArgumentList '--exit-after', '60'
Start-Sleep -Seconds 5

Invoke-Probe 'keys-open.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'keys-type.txt' @('type', 'lambda')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-filter.txt' @('screenshot', (Join-Path $OutDir '2-filter.png'))
Invoke-Probe 'keys-enter.txt' @('sendkeys', 'enter')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-activated.txt' @('screenshot', (Join-Path $OutDir '3-activated.png'))
Invoke-Probe 'windows-after.txt' @('windows')
