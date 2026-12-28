#Requires -Version 5.1
[CmdletBinding()]param([string]$GameRoot=$env:WOTS_GAME_ROOT,[string]$ManagedRoot=$env:WOTS_MANAGED_ROOT,[string]$CoreRoot=$env:WOTS_BEPINEX_CORE,[string]$Python='python')
$ErrorActionPreference='Stop'; $r=$PSScriptRoot;[IO.Directory]::CreateDirectory((Join-Path $r 'delivery'))|Out-Null
& $Python -B (Join-Path $r 'tools/restore_page_chunks.py')
if($LASTEXITCODE){throw 'Integrity check for offline hot-page chunks failed'}
if(!$ManagedRoot){if(!$GameRoot){throw 'Set WOTS_GAME_ROOT or pass -GameRoot'};$ManagedRoot=Join-Path $GameRoot 'WarOnTheSea_Data\Managed'}
if(!$CoreRoot){if(!$GameRoot){throw 'Set WOTS_BEPINEX_CORE or pass -CoreRoot'};$CoreRoot=Join-Path $GameRoot 'BepInEx\core'}
$flags=@(foreach($n in 'mscorlib','System','System.Core','UnityEngine','UnityEngine.UI','Assembly-CSharp'){ $p=(Resolve-Path -LiteralPath (Join-Path $ManagedRoot "$n.dll")).Path;"/r:$p" };foreach($n in 'BepInEx','0Harmony'){ $p=(Resolve-Path -LiteralPath (Join-Path $CoreRoot "$n.dll")).Path;"/r:$p" })
$sdk=dotnet --list-sdks | Select-Object -Last 1
if($sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Install a .NET SDK with Roslyn.'}
$csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"; $obj=Join-Path $r 'obj';[IO.Directory]::CreateDirectory($obj)|Out-Null
$version=(Get-Content -Raw -LiteralPath "$r\VERSION").Trim(); if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid VERSION'}
$d=Join-Path $r 'dist/NavalFX';[IO.Directory]::CreateDirectory($d)|Out-Null
$src=@((Get-ChildItem -LiteralPath (Join-Path $r 'src') -Filter *.cs -File |Sort-Object Name).FullName)
$gen=Join-Path $obj 'BundleInfo.cs';[uint32]$crc=Get-Content -Raw -LiteralPath "$r/vendor/navalfx_card.crc"; [IO.File]::WriteAllText($gen,('namespace Tsukimi.NavalFX {internal static class BundleInfo {internal const uint Crc='+$crc+'U;}}'))
& dotnet $csc /nologo /noconfig /nostdlib+ /deterministic+ /optimize+ /warnaserror+ /langversion:7.3 /target:library "/out:$d\NavalFX.dll" @flags @src $gen
if($LASTEXITCODE){throw "Compiler failed: $LASTEXITCODE"}
& $Python -B "$r/tools/package.py"
if($LASTEXITCODE){throw "Packaging failed: $LASTEXITCODE"}
