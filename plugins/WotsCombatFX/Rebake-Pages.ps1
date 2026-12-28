# Optional: reconstruct offline pages from the original flow fields. Compiled game references are not required.
[CmdletBinding()]param([string]$Unity='E:\Unity566\Editor\Unity.exe',[string]$Python='python')
$ErrorActionPreference='Stop';$r=$PSScriptRoot;$proj=Join-Path $r 'obj/rebake/Unity';$out=Join-Path $r 'obj/rebake';$ed="$proj/Assets/Editor";foreach($p in $ed,"$out/tools","$proj/ProjectSettings"){[IO.Directory]::CreateDirectory($p)|Out-Null}
Copy-Item -LiteralPath "$r/QAUnity/ProjectSettings/ProjectVersion.txt" "$proj/ProjectSettings/";Get-ChildItem -LiteralPath "$r/reproduction/ShaderBake" -File | Where-Object {$_.Name -ne 'Bake44.cs'}|Copy-Item -Destination "$proj/Assets" -Force
Copy-Item -LiteralPath "$r/reproduction/ShaderBake/Bake44.cs" $ed -Force;Copy-Item -LiteralPath "$r/reproduction/build_hulls.py" "$out/tools" -Force
$env:FX44_ROOT=$r;$env:FX44_BAKE=$out;$log="$out/bake.log";$p=Start-Process -FilePath $Unity -WindowStyle Hidden -Wait -PassThru -ArgumentList @('-batchmode','-quit','-force-d3d11','-projectPath',('"'+$proj+'"'),'-executeMethod','Bake44.Run','-logFile',('"'+$log+'"'))
if($p.ExitCode -or !(Select-String -LiteralPath $log -SimpleMatch '[Bake44] PASS')){throw 'rebake failed'}
& $Python -B "$out/tools/build_hulls.py";if($LASTEXITCODE){throw 'hulls'};& $Python -B "$r/tools/pack_pages.py" $out "$out/packed";if($LASTEXITCODE){throw 'pack'}

$lock=Get-Content -LiteralPath "$r/docs/cache4_4-identity.json" -Raw -Encoding utf8|ConvertFrom-Json;foreach($tier in 'HQ','Low'){foreach($n in 'pages.idx','pages.bin'){if((Get-FileHash -LiteralPath "$out/packed/$tier/$n").Hash -ne $lock.$tier.$n){throw "Different bake: $tier/$n; frozen assets were not replaced."}}};Write-Output '[Bake44] both index files and complete page banks match the frozen version.'