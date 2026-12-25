# Builds the widget the way a person does, starts it, looks at the screen, and closes it. Usage: smoke.ps1 <folder for pictures>
param([string]$Out)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$try = Join-Path $env:RUNNER_TEMP 'MX-Bridge'
if (-not $env:RUNNER_TEMP) { $try = Join-Path $env:TEMP ('MX-Bridge-' + [guid]::NewGuid()) }
Copy-Item -Recurse $here $try
cmd /c "`"$try\program\build.cmd`" < nul"
if ($LASTEXITCODE -ne 0) { throw 'build.cmd failed' }
$exe = Join-Path $try 'MouseSwitcher2.exe'
Write-Host ('built ' + (Get-Item $exe).Length + ' bytes, version ' + (Get-Content "$try\program\built.txt"))
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
function Shot($name) {
  $b = [System.Windows.Forms.SystemInformation]::VirtualScreen
  $i = New-Object System.Drawing.Bitmap $b.Width, $b.Height
  $g = [System.Drawing.Graphics]::FromImage($i); $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size); $i.Save((Join-Path $Out $name)); $g.Dispose(); $i.Dispose()
}
$p = Start-Process $exe -PassThru; Start-Sleep 6; Shot 'bar.png'
if ($p.HasExited) { throw "the widget closed by itself: $($p.ExitCode)" }
$q = Start-Process $exe -ArgumentList '--check' -PassThru; Start-Sleep 5; Shot 'check.png'
Write-Host "the bar runs: $(-not $p.HasExited), the check runs: $(-not $q.HasExited)"
foreach ($x in $p, $q) { if (-not $x.HasExited) { Stop-Process -Id $x.Id } }
