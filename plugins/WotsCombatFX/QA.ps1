[CmdletBinding()]param([ValidateSet(256,512)][int]$Tile=256,[string]$Unity=$env:WOTS_UNITY)
$ErrorActionPreference='Stop';$r=$PSScriptRoot;$proj=Join-Path $r 'QAUnity';$ed=Join-Path $proj 'Assets\Editor';[IO.Directory]::CreateDirectory($ed)|Out-Null
$runtime=Join-Path $proj 'Assets\Runtime';[IO.Directory]::CreateDirectory($runtime)|Out-Null
foreach($f in 'Art','AssetIdentity','FxAudit','Visuals','VolumeArt','SpriteShader','Hot44','Hot44Live','Tier','DepthSlices','C2Plume','CachePlume','FrameGuard','MuzzleStyle','MuzzleFlashRig','Cache1Library','AcceptedArt','HullReceivers','FourWarm','FourManifest','HotResidency'){Copy-Item -LiteralPath "$r\src\$f.cs" -Destination $runtime -Force}
Copy-Item "$r\qa\FriendAccess.cs" $runtime -Force
foreach($f in 'V11Proof','IndependentProof','PrimarySequence','MuzzleProof','CacheQueueProof','BaselinePlume','PassParity','OverlapCheck','V11Common','Salvo36'){Copy-Item -LiteralPath "$r\qa\$f.cs" -Destination $ed -Force}
$tag=if($Tile -eq 512){'HQ'}else{'Low'}
$env:NAVALFX_BASELINE='0';$env:NAVALFX_CAPTURE='0'
$out=Join-Path $r qa
$zip=Join-Path $r ("delivery\WotsCombatFX-cache4_4-0.4.1-"+$tag+".zip")
$dest=Join-Path $r ("obj\installed\independent-"+$Tile);[IO.Directory]::CreateDirectory($dest)|Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
    $nav=Join-Path $dest 'BepInEx/plugins/NavalFX'
    if(Test-Path -LiteralPath $nav){$resolved=(Resolve-Path -LiteralPath $nav).Path;$target=[IO.Path]::GetFullPath((Join-Path $r ("obj/installed/independent-"+$Tile+"/BepInEx/plugins/NavalFX")));if($resolved -ne $target){throw 'Unsafe QA staging path'};Remove-Item -Recurse -Force -LiteralPath $resolved}
$z=[IO.Compression.ZipFile]::OpenRead($zip)
try{foreach($entry in $z.Entries){$name=$entry.FullName;if(!$name.StartsWith('NavalFX/') -or $name.Contains('..') -or $name.Contains(':')){throw "Unexpected ZIP path: $name"};$path=Join-Path (Join-Path $dest 'BepInEx/plugins') $name;[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))|Out-Null;[IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$path,$true)}}finally{$z.Dispose()}
$env:NAVALFX_QA_TILE=$Tile.ToString();$log=Join-Path $out ("unity-d3d11-"+$Tile+".log")
$env:NAVALFX_QA_EMIT_LOG=$log;$engineLog=$log+'.engine.log'
$argsList=@('-batchmode','-force-d3d11','-quit','-projectPath',('"{0}"' -f $proj),'-executeMethod','V11Proof.Run','-logFile',('"{0}"' -f $engineLog))
$process=Start-Process -FilePath $Unity -WindowStyle Hidden -ArgumentList $argsList -Wait -PassThru
Select-String -LiteralPath $log -Pattern '\[NavalFX\]|error CS|Shader error' | ForEach-Object Line
if($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch '[NavalFX] PASS ') -or
   (Select-String -LiteralPath $log -Pattern '\[NavalFX\] FAIL|error CS|Shader error|Destroy may not be called from edit mode|^\w+Exception:')){
    throw 'Unity D3D11 proof failed; inspect log'
}
