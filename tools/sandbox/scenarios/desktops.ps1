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

function Get-Desktop {
    @(& $Probe desktops)
}

function Assert-State {
    param([string]$Step, [int]$Desktops, [int]$Current, [int]$WindowsElsewhere)
    $list = Get-Desktop
    $active = 1 + [array]::FindIndex([string[]]$list, [Predicate[string]] { param($line) $line.StartsWith('*') })
    $elsewhere = @(& $Probe windows | Select-String 'OtherDesktop').Count
    $state = "$($list.Count) desktops, current $active, $elsewhere windows elsewhere"
    Add-Content -Path (Join-Path $OutDir 'steps.txt') -Value "$Step -> $state"
    if ($list.Count -ne $Desktops -or $active -ne $Current -or $elsewhere -ne $WindowsElsewhere) { throw "$Step -> $state" }
}

Start-Process cmd.exe -ArgumentList '/k', 'title Kappa'
Start-Process cmd.exe -ArgumentList '/k', 'title Sigma'
Start-Sleep -Seconds 3
Start-Process -FilePath $App -ArgumentList '--exit-after', '120'
Start-Sleep -Seconds 5

# The bar is centred, so the positions depend on the number of desktops.
Invoke-Probe 'open-1.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'plus.txt' @('click', '1710', '187')
Start-Sleep -Seconds 2
Assert-State 'create' -Desktops 2 -Current 1 -WindowsElsewhere 0
Invoke-Probe 'shot-1.txt' @('screenshot', (Join-Path $OutDir '1-created.png'))

# Dragging a tile moves the window and does not activate it.
Invoke-Probe 'drag.txt' @('drag', '2244', '1100', '1668', '170')
Start-Sleep -Seconds 2
Assert-State 'drag' -Desktops 2 -Current 1 -WindowsElsewhere 1
Invoke-Probe 'shot-2.txt' @('screenshot', (Join-Path $OutDir '2-dragged.png'))
if (Select-String -Path (Join-Path $env:LOCALAPPDATA 'WinFM\log.txt') -Pattern 'Aktiviert' -Quiet) { throw 'drag activated a window' }

Invoke-Probe 'click-desktop.txt' @('click', '1668', '170')
Start-Sleep -Seconds 2
Assert-State 'switch' -Desktops 2 -Current 2 -WindowsElsewhere 1

# Removing the current desktop brings its window back to the neighbour.
Invoke-Probe 'open-2.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'remove.txt' @('click', '1808', '92')
Start-Sleep -Seconds 2
Assert-State 'remove' -Desktops 1 -Current 1 -WindowsElsewhere 0
Invoke-Probe 'shot-3.txt' @('screenshot', (Join-Path $OutDir '3-removed.png'))
Invoke-Probe 'esc.txt' @('sendkeys', 'esc')

Invoke-Probe 'tray-open.txt' @('click', '2636', '1802')
Start-Sleep -Seconds 1
Invoke-Probe 'tray-hover.txt' @('hover', '2596', '1680')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-4.txt' @('screenshot', (Join-Path $OutDir '4-tray.png'))
Invoke-Probe 'tray-close.txt' @('sendkeys', 'esc')

# The shell objects die with explorer.exe; WinFM has to connect again.
Stop-Process -Name explorer -Force
Start-Sleep -Seconds 8
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe; Start-Sleep -Seconds 5 }
Invoke-Probe 'open-3.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-5.txt' @('screenshot', (Join-Path $OutDir '5-explorer-restarted.png'))
Invoke-Probe 'plus-2.txt' @('click', '1710', '187')
Start-Sleep -Seconds 2
Assert-State 'create after explorer restart' -Desktops 2 -Current 1 -WindowsElsewhere 0

# An empty desktop has no window to activate; WinFM must not jump back.
Invoke-Probe 'click-empty.txt' @('click', '1668', '170')
Start-Sleep -Seconds 2
Assert-State 'switch to empty desktop' -Desktops 2 -Current 2 -WindowsElsewhere 2
