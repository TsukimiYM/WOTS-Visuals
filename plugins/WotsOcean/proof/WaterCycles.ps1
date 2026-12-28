[CmdletBinding()]param([Parameter(Mandatory)][string]$Baseline,[int]$BaselineLoads=1)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$output=Join-Path $root 'obj/tests'
if(!(Test-Path -LiteralPath "$output/WotsOcean/wots_ocean_wake.bundle")){throw 'Run tests/Verify.ps1 first'}
$sdk=dotnet --list-sdks | Select-Object -Last 1
if($sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Missing .NET SDK'}
$csc=Join-Path $Matches[2] "$($Matches[1])/Roslyn/bincore/csc.dll"
$refs=@('mscorlib','System','System.Core' | ForEach-Object {"/r:$env:windir\Microsoft.NET\Framework64\v4.0.30319\$_.dll"})
$tests=@('WakeTrackStubs','WakeTracksHarness','WakeRendererHarness','GunBlastHarness','SurfaceEventsHarness' | ForEach-Object {"$Baseline/tests/$_.cs"})
$tests+="$root/tests/WakeRenderStubs.cs"
$tests+="$PSScriptRoot/WaterCycles.cs"
foreach($which in 'baseline','candidate'){
    $src=if($which -eq 'baseline'){$Baseline}else{$root}
    $expected=if($which -eq 'baseline'){$BaselineLoads}else{1}
    $files=@('SurfaceEvents','ResiduePaint','WakeTracks','WakeRenderer','GunBlast','BlastMist','WaterImpact','Spray','Plugin','Diagnostics' | ForEach-Object {"$src/plugin/src/$_.cs"})
    $exe=Join-Path $output "Cycles-$which.exe"
    & dotnet $csc /nologo /noconfig /nostdlib+ /langversion:7.3 /warnaserror+ /target:exe /main:WotsOcean.OceanPlugin @refs "/out:$exe" @tests @files
    if($LASTEXITCODE){throw "Failed to compile $which"}
    $stage=$output
    if($which -eq 'baseline'){
        $stage=Join-Path $output 'cycle-baseline'
        [IO.Directory]::CreateDirectory("$stage/WotsOcean")|Out-Null
        Copy-Item -LiteralPath "$Baseline/vendor/wots_ocean_wake.bundle" -Destination "$stage/WotsOcean" -Force
    }
    Push-Location -LiteralPath $stage
    try {
        Write-Output $which
        & $exe $expected
        if($LASTEXITCODE){throw "Cycles failed in $which"}
    } finally {Pop-Location}
}
