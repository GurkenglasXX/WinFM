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

# Notepad is a Store app on Win11 and missing in the sandbox.
Start-Process cmd.exe -ArgumentList '/k', 'title Notes'
Start-Process explorer.exe -ArgumentList 'C:\WinFM'
Start-Sleep -Seconds 3

Start-Process -FilePath $App -ArgumentList '--exit-after', '60'
Start-Sleep -Seconds 5

Invoke-Probe 'windows.txt' @('windows')
Invoke-Probe 'capture.txt' @('capture', (Join-Path $OutDir 'capture'))

Invoke-Probe 'keys-open.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-overlay.txt' @('screenshot', (Join-Path $OutDir '1-overlay.png'))

Invoke-Probe 'keys-type.txt' @('type', 'note')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-filter.txt' @('screenshot', (Join-Path $OutDir '2-filter.png'))

Invoke-Probe 'keys-enter.txt' @('sendkeys', 'enter')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-activated.txt' @('screenshot', (Join-Path $OutDir '3-activated.png'))
