param([string]$Set='pilot',[string]$Unity='E:\Unity566\Editor\Unity.exe')
$ErrorActionPreference='Stop';$o=Split-Path $PSScriptRoot -Parent;$u=Join-Path $o 'review\Unity'
$fixture=Join-Path (Split-Path $o -Parent) 'cache1\review\local-fixture'
$app=@('-batchmode','-quit','-force-d3d11','-projectPath',('"{0}"' -f $u),'-buildTarget','Win64','-executeMethod','WakeProof.Run','-logFile',('"{0}"' -f "$o\review\run-$Set.log"),'-fx-fixture-root',('"{0}"' -f $fixture),'-set',$Set)
$p=Start-Process -WindowStyle Hidden -FilePath $Unity -Wait -PassThru -ArgumentList $app
if($p.ExitCode -ne 0 -or (Select-String -LiteralPath "$o\review\run-$Set.log" -Pattern 'error CS|Shader error|Exception:')) {Get-Content -LiteralPath "$o\review\run-$Set.log" -Tail 35;throw "Review failed $Set"}
Select-String -LiteralPath "$o\review\run-$Set.log" -Pattern '\[probe11\]|\[verified11\]|\[renderer11\]'|% Line
