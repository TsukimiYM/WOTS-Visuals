param([string]$Unity='E:\Unity566\Editor\Unity.exe')
$ErrorActionPreference='Stop';$r=$PSScriptRoot
$gpu=(nvidia-smi|Out-String)
foreach($p in @(Get-Process -Name WarOnTheSea,Unity,ffmpeg -ErrorAction SilentlyContinue)){if(!(($p.Name -eq 'WarOnTheSea') -and $p.HasExited -and $p.Threads.Count -eq 0 -and $p.MainWindowHandle -eq 0 -and $p.WorkingSet64 -lt 262145 -and $p.PrivateMemorySize64 -lt 262145 -and ($gpu -notmatch ('(?m)\s'+$p.Id+'\s+')))){throw "Busy GPU: $($p.Name) $($p.Id)"}}
& python -B -c "import sys,zipfile,pathlib; r=pathlib.Path(sys.argv[1]); z=zipfile.ZipFile(r/'reproduction/cache1_2ccc/Cache1_2ccc-source.zip'); (r/'assets/cache1_2ccc/roll.rgba').write_bytes(z.read('art/roll.rgba'))" $r
if($LASTEXITCODE){throw 'Cannot read self-contained accepted art'}
$argsList=@('-batchmode','-quit','-force-d3d11','-projectPath',('"'+$r+'\ShaderBuilder"'),'-buildTarget','Win64','-executeMethod','BuildCache1.Run','-logFile',('"'+$r+'\qa\build-2ccc.log"'))
$p=Start-Process -FilePath $Unity -WindowStyle Hidden -ArgumentList $argsList -PassThru -Wait
if($p.ExitCode -ne 0 -or !(Select-String -LiteralPath "$r\qa\build-2ccc.log" -SimpleMatch '[Cache1] ccc built')){throw 'Build failed'}
