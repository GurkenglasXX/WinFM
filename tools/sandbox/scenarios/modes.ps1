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

Start-Process cmd.exe -ArgumentList '/k', 'title Kappa'
Start-Process powershell.exe -ArgumentList '-NoExit'
Start-Process explorer.exe -ArgumentList 'C:\WinFM'
Start-Sleep -Seconds 4

Start-Process -FilePath $App -ArgumentList '--exit-after', '90'
Start-Sleep -Seconds 5

# Window matches, Down from the bottom row switches to apps, Up switches back.
Invoke-Probe 'keys-open-1.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'keys-type-1.txt' @('type', 'powershell')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-1.txt' @('screenshot', (Join-Path $OutDir '1-windows.png'))
Invoke-Probe 'keys-down-1.txt' @('sendkeys', 'down')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-2.txt' @('screenshot', (Join-Path $OutDir '2-apps.png'))
Invoke-Probe 'keys-up.txt' @('sendkeys', 'up')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-3.txt' @('screenshot', (Join-Path $OutDir '3-back.png'))
Invoke-Probe 'keys-down-2.txt' @('sendkeys', 'down', 'enter')
Start-Sleep -Seconds 4
Invoke-Probe 'windows-launched.txt' @('windows')

# Close a window with the X of its tile.
Invoke-Probe 'keys-open-2.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'keys-type-2.txt' @('type', 'kappa')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-4.txt' @('screenshot', (Join-Path $OutDir '4-kappa.png'))
Invoke-Probe 'click.txt' @('click', '2238', '694')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-5.txt' @('screenshot', (Join-Path $OutDir '5-closed.png'))
Invoke-Probe 'windows-closed.txt' @('windows')
