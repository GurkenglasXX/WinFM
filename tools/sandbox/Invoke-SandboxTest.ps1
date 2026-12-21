[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Scenario,

    [int]$TimeoutSeconds = 300,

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

Start-Process -FilePath $sandboxExe -ArgumentList "`"$wsbFile`""

$done = Join-Path $run 'done.txt'
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while (-not (Test-Path $done) -and (Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 2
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
