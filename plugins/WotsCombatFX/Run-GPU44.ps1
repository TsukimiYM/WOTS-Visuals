[CmdletBinding()]param([ValidateSet('visual','benchA','benchB','stress','moving')][string]$Mode='visual',[ValidateSet('HQ','Low','both')][string]$Tier='both',[string]$Unity='E:\Unity566\Editor\Unity.exe')
$ErrorActionPreference='Stop';$r=$PSScriptRoot;$proj=Join-Path $r QAUnity;$ed=Join-Path $proj 'Assets/Editor';[IO.Directory]::CreateDirectory($ed)|Out-Null;Copy-Item -LiteralPath "$r/qa/Gpu44.cs","$r/qa/gputimer/NavalGpuTimer.cs","$r/qa/gputimer/MemoryEvidence.cs" $ed -Force
$env:AB_MODE=$Mode;$env:AB_TIER=$Tier;$log="$r/qa/gpu44-$Mode-$Tier.log"
$p=Start-Process -FilePath $Unity -WindowStyle Hidden -ArgumentList @('-batchmode','-quit','-force-d3d11','-projectPath',('"'+$proj+'"'),'-executeMethod','Gpu44.Run','-logFile',('"'+$log+'"')) -Wait -PassThru
Select-String -LiteralPath $log -Pattern '\[Gpu44\]|error CS|Shader error|Compute shader .*error|Exception:'|% Line
if($p.ExitCode -or !(Select-String -LiteralPath $log -SimpleMatch '[Gpu44] PASS') -or (Select-String -LiteralPath $log -Pattern '\[Gpu44\] FAIL|error CS|Shader error|Compute shader .*error|^\w+Exception:')){throw "GPU run failed: $log"}
