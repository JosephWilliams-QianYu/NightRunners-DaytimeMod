param(
  [string]$GameDir = (Join-Path (Split-Path (Split-Path -Parent $PSScriptRoot)) 'night-runners-private-alpha'),
  [string]$ToolsDir = (Join-Path (Split-Path (Split-Path -Parent $PSScriptRoot)) '_rainmod\tools'),
  [switch]$NoInstall
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$core = Join-Path $GameDir 'BepInEx\core'
$interop = Join-Path $GameDir 'BepInEx\interop'
$netref = Join-Path $ToolsDir 'netref'
$csc = Join-Path $ToolsDir 'roslyn\csc.dll'
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'

if (-not (Test-Path $csc)) { throw "csc not found: $csc (pass -ToolsDir)" }
if (-not (Test-Path $netref)) { throw "netref not found: $netref (pass -ToolsDir)" }
if (-not (Test-Path $interop)) { throw "interop not found: $interop (pass -GameDir)" }

$refs = New-Object System.Collections.Generic.List[string]
foreach ($f in Get-ChildItem $netref -Filter *.dll) { $refs.Add($f.FullName) }
foreach ($n in @('BepInEx.Core.dll','BepInEx.Unity.IL2CPP.dll','BepInEx.Unity.Common.dll','Il2CppInterop.Runtime.dll','Il2CppInterop.Common.dll','0Harmony.dll')) {
  $p = Join-Path $core $n
  if (Test-Path $p) { $refs.Add($p) }
}
foreach ($f in Get-ChildItem $interop -Filter *.dll) {
  if ($f.Name -eq '__Generated.dll') { continue }
  $refs.Add($f.FullName)
}

$outDir = Join-Path $root 'build'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$out = Join-Path $outDir 'ChenQianyu.NRDay.dll'

$rsp = Join-Path $outDir 'csc.rsp'
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('/noconfig')
[void]$sb.AppendLine('/nostdlib+')
[void]$sb.AppendLine('/nologo')
[void]$sb.AppendLine('/target:library')
[void]$sb.AppendLine('/langversion:latest')
[void]$sb.AppendLine('/platform:x64')
[void]$sb.AppendLine('/optimize+')
[void]$sb.AppendLine('/deterministic')
[void]$sb.AppendLine('/codepage:65001')
[void]$sb.AppendLine('/unsafe-')
[void]$sb.AppendLine('/define:IL2CPP')
[void]$sb.AppendLine('/nowarn:CS0618,CS0612')
[void]$sb.AppendLine(('/out:"' + $out + '"'))
foreach ($r in $refs) { [void]$sb.AppendLine(('/r:"' + $r + '"')) }
foreach ($f in Get-ChildItem (Join-Path $root 'src') -Filter *.cs -Recurse) { [void]$sb.AppendLine(('"' + $f.FullName + '"')) }
[System.IO.File]::WriteAllText($rsp, $sb.ToString(), (New-Object System.Text.UTF8Encoding($false)))

& $dotnet exec $csc ('@' + $rsp)
if ($LASTEXITCODE -ne 0) { throw "compile failed ($LASTEXITCODE)" }
Write-Host ("built: {0} ({1} bytes)" -f $out, (Get-Item $out).Length)

if (-not $NoInstall) {
  $dest = Join-Path $GameDir 'BepInEx\plugins\ChenQianyu.NRDay.dll'
  Copy-Item $out $dest -Force
  Write-Host "installed: $dest"
}
