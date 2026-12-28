[CmdletBinding()]param([ValidateSet('build','quick','movie','checks','orbit','history')][string]$Mode='quick',[string]$Unity='E:\Unity566\Editor\Unity.exe',[switch]$Before)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$project=Join-Path $root shader
if($Mode -ne 'build'){
  $project=Join-Path $root 'obj/Viewer'
  $editor="$project/Assets/Editor"
  [IO.Directory]::CreateDirectory($editor)|Out-Null
  [IO.Directory]::CreateDirectory("$project/ProjectSettings")|Out-Null
  foreach($name in 'GraphicsSettings.asset','ProjectSettings.asset','ProjectVersion.txt'){
    Copy-Item -LiteralPath "$root/shader/ProjectSettings/$name" -Destination "$project/ProjectSettings/$name"
  }
  foreach($path in 'proof/EventProof.cs','proof/LegacyTest.shader','plugin/src/ResiduePaint.cs'){
    Copy-Item -LiteralPath "$root/$path" -Destination $editor
  }
}
$tag=if($Before){'before'}else{'after'}
$log=Join-Path $root "obj/$Mode-$tag.log"
[IO.Directory]::CreateDirectory((Split-Path $log))|Out-Null
$method=if($Mode -eq 'build'){'BuildOceanV2.Run'}else{'EventProof.Run'}
$argv=@('-batchmode','-force-d3d11','-quit','-projectPath',('"{0}"' -f $project),'-buildTarget','Win64','-executeMethod',$method,'-logFile',('"{0}"' -f $log),('-'+$Mode),('-'+$tag))
$start=(Get-Date).AddSeconds(-2)
$p=Start-Process -FilePath $Unity -WindowStyle Hidden -Wait -PassThru -ArgumentList $argv
$t=Get-Content $log -Raw
Select-String -Path $log -Pattern '\[OceanV2\]|\[EventProof\]|Renderer:|error CS|Shader error|[a-z]Exception:|Assertion failed|Exiting batchmode'|ForEach-Object {$_.Line} |Select-Object -First 40
if((Get-Item $log).LastWriteTime -lt $start -or $p.ExitCode -ne 0 -or $t -notmatch '\[(OceanV2|EventProof)\] SUCCESS' -or $t -match 'Shader error|error CS|[a-z]Exception:|Assertion failed'){throw "Check $log"}
if($Mode -eq 'build' -and $t -notmatch 'total internal programs: 784, unique: 784'){throw 'Unexpected D3D11 variant count'}
