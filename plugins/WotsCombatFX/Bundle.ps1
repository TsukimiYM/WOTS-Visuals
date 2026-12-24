[CmdletBinding()]param([string]$Unity=$env:WOTS_UNITY)
$ErrorActionPreference='Stop';$r=$PSScriptRoot;$p=Join-Path $r QAUnity;$ed=Join-Path $p 'Assets\Editor';[IO.Directory]::CreateDirectory($ed)|Out-Null
Copy-Item -LiteralPath "$r\qa\BundleBuilder.cs" -Destination $ed -Force
Copy-Item -LiteralPath "$r\assets\NavalFXCard.shader" -Destination "$p\Assets" -Force
Copy-Item -LiteralPath "$r\assets\NavalFXVolume.shader" -Destination "$p\Assets" -Force
Copy-Item -LiteralPath "$r\assets\NavalFXWater.shader" -Destination "$p\Assets" -Force
Copy-Item -LiteralPath "$r\assets\NavalFXSlice.cginc" -Destination "$p\Assets" -Force
foreach($f in 'NavalFXCard.shader','NavalFXVolume.shader','NavalFXWater.shader','NavalFXSlice.cginc'){
 Copy-Item -LiteralPath "$r/assets/$f.meta" -Destination "$p/Assets/$f.meta" -Force
}
$log="$r\qa\shader-build.log";$cmd=@('-batchmode','-quit','-force-d3d11','-projectPath',('"{0}"' -f $p),'-buildTarget','Win64','-executeMethod','NavalFxBundle.Build','-logFile',('"{0}"' -f $log))
$proc=Start-Process -FilePath $Unity -WindowStyle Hidden -ArgumentList $cmd -Wait -PassThru
Select-String -LiteralPath $log -Pattern '\[NavalFX\]|error CS|Shader error'|% Line
if ($proc.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch '[NavalFX] BUNDLE crc=')){throw 'shader bundle failed'}
