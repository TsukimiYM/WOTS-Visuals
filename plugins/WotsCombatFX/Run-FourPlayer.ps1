param([string]$Unity='E:\Unity566\Editor\Unity.exe',[ValidateSet(256,512)][int[]]$Tiles=@(512,256))
$ErrorActionPreference='Stop';$r=$PSScriptRoot;$proj="$r\obj\FourPlayerProject";$out="$r\obj\FourPlayerBuild\FourAsyncProof.exe";$env:NAVALFX_ROOT=$r;$env:NAVALFX_PLAYER_OUT=$out
if(Get-Process WarOnTheSea,Unity,FourAsyncProof -EA 0){throw 'GPU already occupied; do not interrupt any application'}
foreach($d in 'Assets/Editor','Assets/Scripts','Assets/Plugins','ProjectSettings'){[IO.Directory]::CreateDirectory((Join-Path $proj $d))|Out-Null}
Copy-Item -LiteralPath "$r\qa\FourPlayer.cs","$r\qa\gputimer\MemoryEvidence.cs" -Destination "$proj\Assets\Scripts" -Force
Copy-Item -LiteralPath "$r\qa\FourPlayerBuild.cs" -Destination "$proj\Assets\Editor" -Force
Copy-Item -LiteralPath "$r\QAUnity\Assets\Plugins\x86_64" -Destination "$proj\Assets\Plugins" -Recurse -Force
Copy-Item "$r\QAUnity\ProjectSettings\*" -Destination "$proj\ProjectSettings" -Force
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($out))|Out-Null
$p=Start-Process $Unity -WindowStyle Hidden -ArgumentList @('-batchmode','-quit','-force-d3d11','-projectPath',('"'+$proj+'"'),'-buildTarget','Win64','-executeMethod','FourPlayerBuild.Build','-logFile',('"'+$r+'\obj\four-player-build.log"')) -Wait -PassThru
if($p.ExitCode -ne 0 -or !(Test-Path -LiteralPath ($out+'.ok'))){throw 'Unable to build the separate player'}
foreach($q in $Tiles){$env:NAVALFX_QA_TILE=$q.ToString();$proof="$r\delivery\proof\four-$q";$p=Start-Process $out -WindowStyle Hidden -ArgumentList @('-batchmode','-screen-show-selector','0','-force-d3d11','-screen-fullscreen','0','-screen-width','320','-screen-height','180','-popupwindow','-logFile',('"'+$proof+'\player.log"')) -Wait -PassThru
 if(!(Test-Path -LiteralPath "$proof\PLAYER-PASS.txt")){Get-Content "$proof\player-status.log" -Tail 8;throw "Standalone proof failed: $q"};Get-Content "$proof\PLAYER-PASS.txt"
}