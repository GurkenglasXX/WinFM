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

Start-Process explorer.exe -ArgumentList 'C:\WinFM'
Start-Sleep -Seconds 3

Invoke-Probe 'apps.txt' @('apps')
Invoke-Probe 'apps-powrshell.txt' @('apps', 'powrshell')

Start-Process -FilePath $App -ArgumentList '--exit-after', '60'
Start-Sleep -Seconds 5

Invoke-Probe 'keys-open.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'keys-type.txt' @('type', 'powrshell')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-apps.txt' @('screenshot', (Join-Path $OutDir '1-apps.png'))

Invoke-Probe 'keys-enter.txt' @('sendkeys', 'enter')
Start-Sleep -Seconds 4
Invoke-Probe 'shot-launched.txt' @('screenshot', (Join-Path $OutDir '2-launched.png'))
Invoke-Probe 'windows-after.txt' @('windows')
