param([string]$Unity='E:\Unity566\Editor\Unity.exe');$ErrorActionPreference='Stop';$r=$PSScriptRoot
if(Get-Process WarOnTheSea,Unity -ErrorAction SilentlyContinue){throw 'Game or Unity in use; defer GPU pass'}
python -B "$r\tools\four_inputs.py";if($LASTEXITCODE){throw "Cannot restore verified raw sources"}
$p=Start-Process $Unity -WindowStyle Hidden -ArgumentList @('-batchmode','-quit','-force-d3d11','-projectPath',('"'+$r+'\ShaderBuilder"'),'-buildTarget','Win64','-executeMethod','BuildFour.Run','-logFile',('"'+$r+'\qa\build-four.log"')) -PassThru -Wait
if($p.ExitCode -ne 0){throw 'Unity bake failed'};foreach($n in 'four-shaders','fire-3c','fire-3cc','fire-3ccc'){if(!(Test-Path -LiteralPath "$r\assets\four\bundles\$n.bundle")){throw "Missing $n output"}}
Write-Output 'four baked'