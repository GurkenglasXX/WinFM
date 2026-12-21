[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Scenario,

    [int]$TimeoutSeconds = 300,

    [string]$Monitor = '\\.\DISPLAY3',

    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'

$sandboxExe = Join-Path $env:windir 'System32\WindowsSandbox.exe'
if (-not (Test-Path $sandboxExe)) {
    throw 'Windows Sandbox ist nicht installiert (Feature Containers-DisposableClientVM).'
}

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$scenarioPath = (Resolve-Path $Scenario).Path
$bin = Join-Path $repo 'artifacts\sandbox\bin'

if (-not $SkipPublish) {
    foreach ($project in 'src\WinFM.App\WinFM.App.csproj', 'tools\WinFM.Probe\WinFM.Probe.csproj') {
        $name = [IO.Path]::GetFileNameWithoutExtension($project)
        dotnet publish (Join-Path $repo $project) -c Release -r win-x64 --self-contained -o (Join-Path $bin $name) --nologo -v q
        if ($LASTEXITCODE -ne 0) { throw "Publish fehlgeschlagen: $project" }
    }
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$run = Join-Path $repo "artifacts\sandbox\runs\$stamp-$([IO.Path]::GetFileNameWithoutExtension($scenarioPath))"
New-Item -ItemType Directory -Path $run | Out-Null
Copy-Item $scenarioPath (Join-Path $run 'scenario.ps1')

$wsb = @"
<Configuration>
  <Networking>Disable</Networking>
  <ClipboardRedirection>Disable</ClipboardRedirection>
  <PrinterRedirection>Disable</PrinterRedirection>
  <AudioInput>Disable</AudioInput>
  <VideoInput>Disable</VideoInput>
  <MemoryInMB>4096</MemoryInMB>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$bin</HostFolder>
      <SandboxFolder>C:\WinFM\bin</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
    <MappedFolder>
      <HostFolder>$PSScriptRoot</HostFolder>
      <SandboxFolder>C:\WinFM\scripts</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
    <MappedFolder>
      <HostFolder>$run</HostFolder>
      <SandboxFolder>C:\WinFM\run</SandboxFolder>
      <ReadOnly>false</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\WinFM\scripts\Start-GuestRun.ps1</Command>
  </LogonCommand>
</Configuration>
"@
$wsbFile = Join-Path $run 'WinFM.wsb'
Set-Content -Path $wsbFile -Value $wsb -Encoding utf8

# Only one sandbox may run at a time; a previous run may still be shutting down.
$deadline = (Get-Date).AddSeconds(60)
while ((Get-Process WindowsSandbox, WindowsSandboxClient -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 2
}
if (Get-Process WindowsSandbox, WindowsSandboxClient -ErrorAction SilentlyContinue) {
    throw 'Eine andere Sandbox läuft noch.'
}

Add-Type -Path (Join-Path $PSScriptRoot 'HostWindow.cs')
$hostLog = Join-Path $run 'host.txt'
$userForeground = [HostWindow]::Foreground()

Start-Process -FilePath $sandboxExe -ArgumentList "`"$wsbFile`""

# Keep the sandbox window on its own monitor and hand the focus back to the user.
# The client may recreate its window while connecting, so watch for new handles.
$placed = [IntPtr]::Zero
$reclaimUntil = (Get-Date).AddSeconds(15)
$done = Join-Path $run 'done.txt'
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while (-not (Test-Path $done) -and (Get-Date) -lt $deadline) {
    $sandboxProcs = @(Get-Process WindowsSandbox, WindowsSandboxClient -ErrorAction SilentlyContinue)
    $window = $sandboxProcs | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1
    if ($window -and $window.MainWindowHandle -ne $placed) {
        $placed = $window.MainWindowHandle
        $moved = [HostWindow]::MoveToMonitor($placed, $Monitor)
        Add-Content $hostLog "$(Get-Date -Format 'HH:mm:ss.fff') Fenster 0x$($placed.ToString('X')) nach $Monitor verschoben: $moved"
        $later = (Get-Date).AddSeconds(10)
        if ($later -gt $reclaimUntil) { $reclaimUntil = $later }
    }
    $fgPid = [HostWindow]::ForegroundProcessId()
    if ($fgPid -ne $lastFgPid) {
        $lastFgPid = $fgPid
        $fgName = (Get-Process -Id $fgPid -ErrorAction SilentlyContinue).ProcessName
        Add-Content $hostLog "$(Get-Date -Format 'HH:mm:ss.fff') Vordergrund: $fgName ($fgPid)"
    }
    if ((Get-Date) -lt $reclaimUntil -and $sandboxProcs.Id -contains [HostWindow]::ForegroundProcessId()) {
        $back = [HostWindow]::GiveForegroundBack($userForeground)
        Add-Content $hostLog "$(Get-Date -Format 'HH:mm:ss.fff') Fokus zurückgegeben: $back"
    }
    Start-Sleep -Milliseconds 200
}
if (-not (Test-Path $done)) {
    Write-Warning "Timeout nach $TimeoutSeconds s."
}

# The client window often stays open after the guest shut down.
$deadline = (Get-Date).AddSeconds(30)
while ((Get-Process WindowsSandbox, WindowsSandboxClient -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 2
}
Get-Process WindowsSandbox, WindowsSandboxClient -ErrorAction SilentlyContinue | Stop-Process -Force
if (Test-Path (Join-Path $run 'error.txt')) {
    Write-Warning "Szenario mit Fehler beendet, siehe error.txt."
}
$run
