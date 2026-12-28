[CmdletBinding()]param([switch]$OuterV)
$ErrorActionPreference="Stop"
$HarnessCompiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$root=Split-Path $PSScriptRoot
$d=Join-Path $root "obj/tests";[IO.Directory]::CreateDirectory($d)|Out-Null
# Stage the actual package to exercise runtime paths and CRC expectations.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead((Join-Path $root ('dist/WotsOcean-'+(Get-Content "$root/VERSION").Trim()+'.zip')))
try {foreach($e in $archive.Entries){
 if($e.FullName -notmatch '^WotsOcean/[A-Za-z0-9._/-]+$' -or $e.FullName.Contains('..')){throw 'Unexpected ZIP path'}
 $path=Join-Path $d $e.FullName;[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))|Out-Null;[IO.Compression.ZipFileExtensions]::ExtractToFile($e,$path,$true)
}} finally {$archive.Dispose()}
Push-Location -LiteralPath $d
try {
    if(!$OuterV){
    & $HarnessCompiler /nologo /warnaserror+ /out:OpticsHarness.exe "$PSScriptRoot\OpticsHarness.cs" "$root\plugin\src\Optics.cs" "$root\plugin\src\WaterLook.cs" "$root\plugin\src\VisualFog.cs"
    if($LASTEXITCODE -ne 0){throw 'Harness compiler failed'}
    & .\OpticsHarness.exe | Tee-Object -FilePath OpticsHarness.txt
    if($LASTEXITCODE -ne 0){throw 'Optics harness failed'}
    & $HarnessCompiler /nologo /warnaserror+ /out:PanelHarness.exe "$PSScriptRoot\PanelHarness.cs" "$root\plugin\src\Controls.cs" "$root\plugin\src\WaterLook.cs"
    if($LASTEXITCODE -ne 0){throw 'Panel harness compiler failed'}
    & .\PanelHarness.exe | Tee-Object -FilePath PanelHarness.txt
    if($LASTEXITCODE -ne 0){throw 'Preset panel regression'}
    & $HarnessCompiler /nologo /warnaserror+ /out:LutHarness.exe "$PSScriptRoot\LutHarness.cs" "$root\plugin\src\Lut.cs" "$root\plugin\src\Diagnostics.cs"
    if($LASTEXITCODE -ne 0){throw 'LUT harness compiler failed'}
    & .\LutHarness.exe | Tee-Object -FilePath LutHarness.txt
    if($LASTEXITCODE -ne 0){throw 'LUT ownership/night regression'}
    }
    $sdk=dotnet --list-sdks | Select-Object -Last 1
    if($sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Roslyn SDK not found (wake integration harness)'}
    $csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
    $framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    $coreRefs=@('mscorlib','System','System.Core' | ForEach-Object {"/r:$framework\$_.dll"})
    & dotnet $csc /nologo /noconfig /nostdlib+ /langversion:7.3 /warnaserror+ /target:exe @coreRefs /out:WakeTracksHarness.exe `
        "$PSScriptRoot\WakeTrackStubs.cs" "$PSScriptRoot\WakeRenderStubs.cs" `
        "$PSScriptRoot\WakeTracksHarness.cs" "$PSScriptRoot\WakeRendererHarness.cs" "$PSScriptRoot\GunBlastHarness.cs" "$PSScriptRoot\SurfaceEventsHarness.cs" `
        "$root\plugin\src\SurfaceEvents.cs" "$root\plugin\src\ResiduePaint.cs" "$root\plugin\src\WakeTracks.cs" "$root\plugin\src\WakeRenderer.cs" "$root\plugin\src\GunBlast.cs" "$root\plugin\src\BlastMist.cs" "$root\plugin\src\WaterImpact.cs" "$root\plugin\src\Spray.cs" "$root\plugin\src\OceanFrameGuard.cs" "$root\plugin\src\Plugin.cs" "$root\plugin\src\Diagnostics.cs"
    if($LASTEXITCODE -ne 0){throw 'Wake integration harness compiler failed'}
    if($OuterV){& .\WakeTracksHarness.exe --outer-v | Tee-Object -FilePath OuterV.txt}
    else {& .\WakeTracksHarness.exe | Tee-Object -FilePath WakeTracksHarness.txt}
    if($LASTEXITCODE -ne 0){throw 'Wake integration harness failed'}
}finally{Pop-Location}
