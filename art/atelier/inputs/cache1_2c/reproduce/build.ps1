[CmdletBinding()]param([string]$GameRoot='E:\War on the Sea 1.09A',[string]$Unity='E:\Unity566\Editor\Unity.exe',[switch]$VisualReview)
$ErrorActionPreference='Stop'; $r=(Resolve-Path -LiteralPath (Split-Path $PSScriptRoot -Parent)).Path
if ((Split-Path -Leaf $r) -ne 'cache1_2c') { throw 'Refuse to build outside cache1_2c' }
function CheckedPython([string]$File,[string[]]$Options=@()){ & python -B (Join-Path $PSScriptRoot $File) @Options; if($LASTEXITCODE){throw "Python failed: $File"} }
foreach($d in ('review/field','review/proof','candidate','delivery')){[IO.Directory]::CreateDirectory((Join-Path $r $d))|Out-Null}
CheckedPython 'sculpt.py'
CheckedPython 'stage.py'
& (Join-Path $PSScriptRoot 'build-bundle.ps1') -Unity $Unity
CheckedPython 'stage.py' @('--sign')
& (Join-Path $PSScriptRoot 'compile.ps1') -GameRoot $GameRoot
$codex=[IO.Directory]::GetParent([IO.Directory]::GetParent([IO.Directory]::GetParent($r).FullName).FullName).FullName
$prior=Join-Path (Split-Path $r -Parent) 'cache1_1\delivery\WotsCombatFX_4-3c_Cache1_1_HQ.zip'
$base=Join-Path $codex 'work-combatfx-cache4_3c\dist\WotsCombatFX-0.4.1-HQ.zip'
if((Test-Path -LiteralPath $prior) -and (Test-Path -LiteralPath $base)){ CheckedPython 'package.py' } else { CheckedPython 'selfpack.py' }
if($VisualReview){
 & (Join-Path $PSScriptRoot 'run-review.ps1') -Set full -Unity $Unity
 CheckedPython 'publish_media.py' @('all')
}
Write-Host 'This builds in the test directory only; never installs a plugin.'
