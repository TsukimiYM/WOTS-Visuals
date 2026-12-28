param([ValidateSet(512,256)][int]$Tile=512,[string]$Unity='E:\Unity566\Editor\Unity.exe')
$ErrorActionPreference='Stop';$r=$PSScriptRoot
if(Get-Process WarOnTheSea,Unity -EA 0){throw 'GPU is in use; please defer without closing applications'}
python -B "$r\tools\prepare_four_qa.py" $Tile;if($LASTEXITCODE){throw 'Cannot stage QA'}
$env:NAVALFX_ROOT=$r;$env:NAVALFX_QA_TILE=$Tile.ToString();$pdir="$r\obj\FourQA";$proof="$r\delivery\proof\four-$Tile";if(Test-Path -LiteralPath $proof){$old=(Resolve-Path -LiteralPath $proof).Path;$expected=[IO.Path]::GetFullPath((Join-Path $r ('delivery/proof/four-'+$Tile)));if($old -ne $expected -or (Get-Item -LiteralPath $old).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw 'Unexpected evidence path'};$stash=Join-Path $r ('obj/old-qa-'+$Tile+'-'+[DateTime]::UtcNow.Ticks);Move-Item -LiteralPath $old -Destination $stash};[IO.Directory]::CreateDirectory($proof)|Out-Null
$proc=Start-Process $Unity -WindowStyle Hidden -ArgumentList @('-batchmode','-quit','-force-d3d11','-projectPath',('"'+$pdir+'"'),'-buildTarget','Win64','-executeMethod','Table.ProveFour','-logFile',('"'+$proof+'\unity.log"')) -PassThru
$watch=[Diagnostics.Stopwatch]::StartNew()
while(!$proc.WaitForExit(1000)){if($watch.Elapsed.TotalMinutes -gt 28){throw 'QA still running after 28 minutes; inspect evidence (process not killed)'}}
if($proc.ExitCode -ne 0 -or !(Test-Path -LiteralPath "$proof\SUCCESS.txt")){throw "Did not pass. See $proof\status.log or unity.log"}
Get-Content -LiteralPath "$proof\SUCCESS.txt"