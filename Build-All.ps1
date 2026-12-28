#Requires -Version 5.1
[CmdletBinding()]param([string]$GameRoot=$env:WOTS_GAME_ROOT,[string]$ManagedRoot=$env:WOTS_MANAGED_ROOT,[string]$CoreRoot=$env:WOTS_BEPINEX_CORE,[string]$Python='python')
$ErrorActionPreference='Stop'
function Get-ReleaseDigest([string]$Path) {
 $stream=[IO.File]::OpenRead($Path);$sha=[Security.Cryptography.SHA256]::Create()
 try{return ([BitConverter]::ToString($sha.ComputeHash($stream))).Replace('-','').ToLowerInvariant()}
 finally{$sha.Dispose();$stream.Dispose()}
}
$out=Join-Path $PSScriptRoot 'dist' 
[IO.Directory]::CreateDirectory($out)|Out-Null
foreach($p in 'WotsOcean','WotsCombatFX'){
 $dir=Join-Path $PSScriptRoot "plugins/$p";$v=(Get-Content -Raw -LiteralPath "$dir/VERSION").Trim()
 & "$dir/Build.ps1" -GameRoot $GameRoot -ManagedRoot $ManagedRoot -CoreRoot $CoreRoot -Python $Python
 $targets=if($p -eq 'WotsOcean'){@('Ocean')}else{@('HQ','Low')}
 foreach($t in $targets){
  if($p -eq 'WotsOcean'){$n="$p-$v.zip";$source=Join-Path $dir "dist/$n"}
  else{$n="$p-$v-$t.zip";$source=Join-Path $dir "delivery/WotsCombatFX-cache4_4-$v-$t.zip"}
  $h=Get-ReleaseDigest $source
  $locked=(((Get-Content -Raw -LiteralPath ($source+'.sha256')).Trim() -split '\s+')[0]).ToLowerInvariant()
  if($locked -ne $h){throw "Bad source digest: $source"}
  $to=Join-Path $out $n;Copy-Item -LiteralPath $source -Destination $to -Force
  if((Get-ReleaseDigest $to) -ne $h){throw "Bad delivery copy: $n"}
  [IO.File]::WriteAllText(($to+'.sha256'),($h+'  '+$n+[char]10),[Text.Encoding]::ASCII)
  Write-Host "$h  $n"
 }
}
