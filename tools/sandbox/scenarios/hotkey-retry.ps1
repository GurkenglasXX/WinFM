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

# Another program holds Ctrl+Alt+Space for 12 s; exiting the process frees it.
$holder = @'
Add-Type 'using System; using System.Runtime.InteropServices; public static class H { [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint vk); }'
$ok = [H]::RegisterHotKey([IntPtr]::Zero, 1, 0x4003, 0x20)
Set-Content -Path $args[0] -Value "holder registriert: $ok"
Start-Sleep -Seconds 12
'@
$holderFile = Join-Path $env:TEMP 'holder.ps1'
Set-Content -Path $holderFile -Value $holder
Start-Process powershell.exe -WindowStyle Hidden -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $holderFile, (Join-Path $OutDir 'holder.txt')
Start-Process cmd.exe -ArgumentList '/k', 'title Notes'
Start-Sleep -Seconds 3

Start-Process -FilePath $App -ArgumentList '--exit-after', '60'
Start-Sleep -Seconds 4

Invoke-Probe 'keys-busy.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-busy.txt' @('screenshot', (Join-Path $OutDir '1-busy.png'))

# Holder exits after 12 s, WinFM retries every 5 s.
Start-Sleep -Seconds 15
Invoke-Probe 'keys-free.txt' @('sendkeys', 'ctrl+alt+space')
Start-Sleep -Seconds 2
Invoke-Probe 'shot-free.txt' @('screenshot', (Join-Path $OutDir '2-free.png'))
