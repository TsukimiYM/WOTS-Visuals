param([ValidateSet("pilot","isolate","comparisons","full","ship","proof","controls","profile")][string]$Mode="pilot",[string]$Unity="E:\Unity566\Editor\Unity.exe")
$ErrorActionPreference="Stop"
$o=Split-Path $PSScriptRoot -Parent
$u=Join-Path $o "work\Unity"
$e=Join-Path $u "Assets\Editor"
[IO.Directory]::CreateDirectory($e) | Out-Null
Copy-Item "$o\art\shaders\*" $e -Force
Copy-Item "$PSScriptRoot\*.cs" $e -Force
if($Mode -in "controls","comparisons","isolate","ship"){
  $old=Join-Path $e "Original"
  [IO.Directory]::CreateDirectory($old) | Out-Null
  foreach($n in "NavalFXMuzzle.shader","NavalFXVolume.shader","NavalFXSlice.cginc"){
    $s=Get-Content -LiteralPath "$o\..\cache1_2ccc\art\shaders\$n" -Raw
    Set-Content -LiteralPath "$old\$n" -Value ($s.Replace("Tsukimi/NavalFX/","Compare/NavalFX/")) -Encoding utf8
  }
}
$log="$o\work\$Mode.log"
$argv=@("-batchmode","-quit","-force-d3d11","-projectPath",('"{0}"' -f $u),"-buildTarget","Win64","-executeMethod","Table.Run","-logFile",('"{0}"' -f $log),"-plate",$Mode)
$p=Start-Process -FilePath $Unity -WindowStyle Hidden -ArgumentList $argv -PassThru -Wait
Select-String -Path $log -Pattern 'error CS|Exception:|Shader error|\[plate\]|\[device\]|\[studio\]' | ForEach-Object Line
if($p.ExitCode -ne 0 -or !(Select-String -Path $log -SimpleMatch '[studio] complete') -or (Select-String -Path $log -Pattern 'Shader error|error CS|Exception:')){throw "Check $log"}
