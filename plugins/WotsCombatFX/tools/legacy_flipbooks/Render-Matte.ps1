#Requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory=$true)][ValidateSet('Bomb','Shell','Heavy')][string]$Event,
      [Parameter(Mandatory=$true)][string]$DataRoot,[string]$Unity=$env:WOTS_UNITY,
      [int]$First=0,[int]$Last=-1,[string]$Run='run')
$ErrorActionPreference='Stop'
if(!$Unity){throw 'Set WOTS_UNITY or specify -Unity'}
if($Run -notmatch '^[a-zA-Z0-9_-]{1,48}$'){throw 'Run must be a simple folder name'}
$root=Split-Path (Split-Path $PSScriptRoot)
$data=(Resolve-Path -LiteralPath $DataRoot).Path
$unityExe=(Resolve-Path -LiteralPath $Unity).Path
$work=Join-Path $root "obj/legacy-flipbooks/$Run"
$project=Join-Path $work UnityProject
$matte=Join-Path $work matte
$max=if($Event -eq 'Heavy'){287}elseif($Event -eq 'Bomb'){275}else{215}
if($Last -lt 0){$Last=$max}
if($First -lt 0 -or $Last -lt $First -or $Last -gt $max){throw 'Invalid frame range'}
if($Event -eq 'Heavy'){
    if(!(Test-Path -LiteralPath (Join-Path $data 'ejecta_open.bin') -PathType Leaf)){throw 'Missing the historical cached open-art particles'}
    for($i=$First;$i -le $Last;$i++){
        if(!(Test-Path -LiteralPath (Join-Path $data ('Open/{0:d4}.bin' -f $i)) -PathType Leaf)){throw "Missing artwork volume frame $i"}
    }
}else{
    foreach($item in @('waves.rgba16f','coupled.bin')){
        if(!(Test-Path -LiteralPath (Join-Path $data "$Event/$item") -PathType Leaf)){throw "Missing cached art input $Event/$item"}
    }
}
for($i=$First;$i -le $Last;$i++){
    if(Test-Path -LiteralPath (Join-Path $matte ("$Event/{0:d4}.rgba" -f $i))){throw 'Choose an empty run or a disjoint frame range'}
}
$ed=Join-Path $project 'Assets/Editor'
$settings=Join-Path $project ProjectSettings
[IO.Directory]::CreateDirectory($ed)|Out-Null
[IO.Directory]::CreateDirectory($settings)|Out-Null
foreach($name in 'LegacyMatte.cs','VolumeV9.shader','FragmentsV9.shader','VolumeV10.shader','FragmentsV10.shader','Transport.compute'){
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "render/$name") -Destination $ed -Force
}
# Reuse the tracked, game-independent Unity project graphics/version settings only.
foreach($name in 'ProjectVersion.txt','ProjectSettings.asset','GraphicsSettings.asset'){
    Copy-Item -LiteralPath (Join-Path $root "QAUnity/ProjectSettings/$name") -Destination $settings -Force
}
$log=Join-Path $work ("$Event-$First-$Last.log")
$argv=@('-batchmode','-force-d3d11','-quit','-projectPath',('"{0}"' -f $project),
    '-buildTarget','Win64','-executeMethod','LegacyMatte.Run','-logFile',('"{0}"' -f $log),
    '-legacy-event',$Event,'-legacy-art-data',('"{0}"' -f $data),'-legacy-art-out',('"{0}"' -f $matte),
    '-legacy-start',"$First",'-legacy-stop',"$Last")
$proc=Start-Process $unityExe -Wait -PassThru -WindowStyle Hidden -ArgumentList $argv
if($proc.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch '[LegacyMatte] SUCCESS') -or (Select-String -LiteralPath $log -Pattern 'error CS|Shader error|^[A-Za-z]+Exception:')){
    throw "Legacy matte capture failed: $log"
}
for($i=$First;$i -le $Last;$i++){
    $frame=Get-Item -LiteralPath (Join-Path $matte ("$Event/{0:d4}.rgba" -f $i))
    if($frame.Length -ne (1024*1024*4)){throw "Bad frame size: $i"}
}
Write-Host "[LegacyMatte] Complete: $Event $First..$Last"
