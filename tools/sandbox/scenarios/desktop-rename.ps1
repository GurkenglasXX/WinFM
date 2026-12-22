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

function Assert-Name {
    param([string]$Step, [string]$Expected)
    $line = @(& $Probe desktops)[0]
    Add-Content -Path (Join-Path $OutDir 'steps.txt') -Value "$Step -> $line"
    if ($line -notmatch "^\* \S+ $Expected$") { throw "$Step -> $line" }
}

Start-Process cmd.exe -ArgumentList '/k', 'title Kappa'
Start-Sleep -Seconds 3
Start-Process -FilePath $App -ArgumentList '--exit-after', '60'
Start-Sleep -Seconds 5

Invoke-Probe 'open.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'click-1.txt' @('click', '1478', '294')
Invoke-Probe 'type-1.txt' @('type', 'labor')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-1.txt' @('screenshot', (Join-Path $OutDir '1-editing.png'))
Invoke-Probe 'enter-1.txt' @('sendkeys', 'enter')
Start-Sleep -Seconds 1
Assert-Name 'rename' 'labor'

# The overlay stays open; Esc only cancels the edit.
Invoke-Probe 'click-2.txt' @('click', '1478', '294')
Invoke-Probe 'type-2.txt' @('type', 'falsch')
Invoke-Probe 'esc.txt' @('sendkeys', 'esc')
Start-Sleep -Seconds 1
Assert-Name 'cancel' 'labor'

# Afterwards typing goes to the search again.
Invoke-Probe 'type-3.txt' @('type', 'kap')
Start-Sleep -Seconds 1
Invoke-Probe 'shot-2.txt' @('screenshot', (Join-Path $OutDir '2-search.png'))

# An empty name restores the default.
Invoke-Probe 'click-3.txt' @('click', '1478', '294')
Invoke-Probe 'clear.txt' @('sendkeys', 'back', 'enter')
Start-Sleep -Seconds 1
Assert-Name 'clear' 'Desktop 1'
