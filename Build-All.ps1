#Requires -Version 5.1
[CmdletBinding()]param([string]$GameRoot=$env:WOTS_GAME_ROOT,[string]$ManagedRoot=$env:WOTS_MANAGED_ROOT,[string]$CoreRoot=$env:WOTS_BEPINEX_CORE,[string]$Python='python')
$ErrorActionPreference='Stop';$out=Join-Path $PSScriptRoot 'dist'; [IO.Directory]::CreateDirectory($out)|Out-Null
foreach($p in @('WotsOcean','WotsCombatFX')){
 $dir=Join-Path $PSScriptRoot "plugins/$p";$v=(Get-Content -Raw "$dir/VERSION").Trim()
 & "$dir/Build.ps1" -GameRoot $GameRoot -ManagedRoot $ManagedRoot -CoreRoot $CoreRoot -Python $Python
 $names=if($p -eq 'WotsOcean'){@("WotsOcean-$v.zip")}else{@("WotsCombatFX-$v-Low.zip","WotsCombatFX-$v-HQ.zip")}
 foreach($n in $names){foreach($s in @($n,($n+'.sha256'))){Copy-Item -LiteralPath "$dir/dist/$s" -Destination $out -Force}}
}
