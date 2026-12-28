param([string]$Unity='E:\Unity566\Editor\Unity.exe')
$ErrorActionPreference='Stop';$o=Split-Path $PSScriptRoot -Parent
$u=Join-Path $o 'review\Unity';$e=Join-Path $u 'Assets\Editor';[IO.Directory]::CreateDirectory($e)|Out-Null
foreach($n in 'NavalFXMuzzle.shader','NavalFXVolume.shader','NavalFXSlice.cginc'){Copy-Item -LiteralPath "$o\assets\shaders\$n" -Destination "$e\$n" -Force}
Copy-Item -LiteralPath "$PSScriptRoot\BakeWorld.cs" -Destination "$e\Bake11.cs" -Force
$args2=@('-batchmode','-quit','-nographics','-projectPath',('"{0}"' -f $u),'-buildTarget','Win64','-executeMethod','Bake11.Run','-logFile',('"{0}"' -f "$o\review\shader.log"))
$p=Start-Process -FilePath $Unity -WindowStyle Hidden -ArgumentList $args2 -Wait -PassThru
if($p.ExitCode -ne 0 -or !(Select-String -LiteralPath "$o\review\shader.log" -SimpleMatch '[cache1_1] bundle ready')-or (Select-String -LiteralPath "$o\review\shader.log" -Pattern 'Shader error|error CS')){throw 'Check review/shader.log'}
Get-FileHash -LiteralPath "$o\candidate\navalfx_cache1.bundle"
