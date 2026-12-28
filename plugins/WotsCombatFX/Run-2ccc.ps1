param([ValidateSet(512,256)][int]$Tile=512,[string]$Unity='E:\Unity566\Editor\Unity.exe')
$ErrorActionPreference='Stop';$r=$PSScriptRoot;$proj=Join-Path $r 'obj/artistUnity';$ed=Join-Path $proj 'Assets/Editor';$ref=Join-Path $ed 'Reference';[IO.Directory]::CreateDirectory($ref)|Out-Null
$gpu=nvidia-smi|Out-String
foreach($p in @(Get-Process -Name WarOnTheSea,Unity,ffmpeg -EA SilentlyContinue)){if(!(($p.Name -eq 'WarOnTheSea') -and $p.HasExited -and $p.Threads.Count -eq 0 -and $p.MainWindowHandle -eq 0 -and $p.WorkingSet64 -lt 262145 -and $p.PrivateMemorySize64 -lt 262145 -and ($gpu -notmatch ('(?m)\s'+$p.Id+'\s+')))){throw "GPU active: $($p.Name)"}}
$archive="$r/reproduction/cache1_2ccc/Cache1_2ccc-source.zip"
$donor="$r/obj/accepted-ref"
& python -B -c "import sys,zipfile,pathlib; a,d=sys.argv[1:]; z=zipfile.ZipFile(a); p=pathlib.Path(d); p.mkdir(parents=True,exist_ok=True); [z.extract(n,p) for n in z.namelist() if (n.startswith('art/') or n.startswith('reproduce/')) and '..' not in pathlib.PurePosixPath(n).parts]" $archive $donor
if($LASTEXITCODE){throw 'Unable to read self-contained donor'}
foreach($f in 'Meshes.cs','Table.cs','Context.cs'){Copy-Item -LiteralPath "$donor/reproduce/$f" -Destination $ed -Force}
Copy-Item -LiteralPath "$r/qa/ArtCompare.cs" -Destination $ed -Force
Copy-Item "$donor/art/shaders/*" -Destination $ref -Force
if(!(Test-Path -LiteralPath "$proj/ProjectSettings")){Copy-Item -LiteralPath "$r/QAUnity/ProjectSettings" -Destination $proj -Recurse}
$env:NAVALFX_ROOT=$r;$env:NAVALFX_QA_TILE=$Tile.ToString()
$log="$r/qa/accepted-$Tile.log";$argsList=@('-batchmode','-quit','-force-d3d11','-projectPath',('"'+$proj+'"'),'-executeMethod','Table.CompareDelivery','-logFile',('"'+$log+'"'))
$p=Start-Process -FilePath $Unity -WindowStyle Hidden -ArgumentList $argsList -PassThru -Wait
Select-String -LiteralPath $log -Pattern 'error CS|Shader error|\[ArtCheck\]'|% Line
if($p.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch '[ArtCheck] PASS') -or (Select-String -LiteralPath $log -Pattern 'Shader error|error CS|\[ArtCheck\] FAIL')){throw 'Actual plugin/donor render failed'}
