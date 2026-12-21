$ErrorActionPreference = 'Stop'
$run = 'C:\WinFM\run'

Start-Transcript -Path (Join-Path $run 'transcript.txt') | Out-Null
try {
    # LogonCommand fires before the shell is fully up.
    while (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Sleep -Milliseconds 500 }
    Start-Sleep -Seconds 5

    & (Join-Path $run 'scenario.ps1') `
        -App 'C:\WinFM\bin\WinFM.App\WinFM.App.exe' `
        -Probe 'C:\WinFM\bin\WinFM.Probe\WinFM.Probe.exe' `
        -OutDir $run
}
catch {
    $_ | Out-String | Set-Content -Path (Join-Path $run 'error.txt')
}
finally {
    $log = Join-Path $env:LOCALAPPDATA 'WinFM\log.txt'
    if (Test-Path $log) { Copy-Item $log (Join-Path $run 'winfm-log.txt') }
    Stop-Transcript | Out-Null
    Set-Content -Path (Join-Path $run 'done.txt') -Value (Get-Date -Format o)
    Stop-Computer -Force
}
