[CmdletBinding()]param(
 [string]$GameRoot=$env:WOTS_GAME_ROOT,
 [string]$Mono=$env:WOTS_MONO,
 [string[]]$AdditionalReferences=@()
)
$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot
$core=Join-Path $GameRoot 'BepInEx\core'
$managed=Join-Path $GameRoot 'WarOnTheSea_Data\Managed'
$plugin=Join-Path $project 'dist\NavalFX'
$sdk=dotnet --list-sdks | Select-Object -Last 1
if($sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Install Roslyn.'}
$csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$refs=@(foreach($n in 'mscorlib','System','System.Core'){"/r:$managed\$n.dll"})
[IO.Directory]::CreateDirectory("$project\obj") | Out-Null
$test="$project\obj\HookProbe.exe"
& dotnet $csc /nologo /langversion:7.3 /deterministic+ /nostdlib+ /warnaserror+ /optimize+ /target:exe "/out:$test" @refs "/r:$core\0Harmony.dll" "$PSScriptRoot\HookProbe.cs"
if($LASTEXITCODE){throw 'Hook probe build failed'}
$before=$env:MONO_PATH
try {
 foreach($dir in (@($managed)+$AdditionalReferences)){
    $ref=(Resolve-Path -LiteralPath $dir).Path
    & "$PSScriptRoot\HostChecks.ps1" -GameRoot $GameRoot -ReferenceRoot $ref
    $env:MONO_PATH="$core;$ref;$managed;$plugin"
    & $Mono $test $plugin $ref $core $managed
    if($LASTEXITCODE){throw "Hook test failed at $ref"}
 }
}finally{$env:MONO_PATH=$before}
