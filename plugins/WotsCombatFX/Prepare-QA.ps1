[CmdletBinding()]param([switch]$BaselineOnly,[string]$GameRoot=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path,[string]$Baseline=(Join-Path $PSScriptRoot 'reproduction/baseline'))
$ErrorActionPreference='Stop';$r=$PSScriptRoot;Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -Path (Resolve-Path -LiteralPath "$GameRoot/BepInEx/core/Mono.Cecil.dll").Path
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new();foreach($s in 'BepInEx/core','WarOnTheSea_Data/Managed'){$resolver.AddSearchDirectory((Resolve-Path -LiteralPath "$GameRoot/$s").Path)}
$rp=[Mono.Cecil.ReaderParameters]::new();$rp.AssemblyResolver=$resolver
foreach($tier in 'HQ','Low'){foreach($leg in 'b','c'){if($leg -eq 'c' -and $BaselineOnly){continue}
    if($leg -eq 'b'){$zip="$Baseline/WotsCombatFX-0.4.1-$tier.zip";$expect=@{HQ='2A6C6EF0E1FB4E0BC52DB895442EDD0F24AA3EEA837229B1C1BD2E6E8B76AE75';Low='0D43B56B6F9852F8F39BEF2ACAD52BE71ECB58B024E9C6A4B9A74FC990460025'}[$tier]}
    else{$zip="$r/delivery/WotsCombatFX-cache4_4-0.4.1-$tier.zip";$expect=(Get-Content -Raw -LiteralPath ($zip+'.sha256')).Split(' ')[0]}
    if((Get-FileHash -LiteralPath $zip).Hash -ne $expect){throw "ZIP mismatch $tier $leg"}
    $dest="$r/obj/AB/$tier/$leg";$z=[IO.Compression.ZipFile]::OpenRead($zip)
    try{foreach($e in $z.Entries){
        if($e.FullName -notmatch '^NavalFX/(NavalFX\.dll|Cache4_(3c|4)/(256|512)/(navalfx_cache4_3c\.bundle|navalfx_hot44\.bundle|roll(128|80)\.rgba|pages\.(idx|bin)))$'){continue}
        $to=Join-Path $dest $e.FullName;[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))|Out-Null
        [IO.Compression.ZipFileExtensions]::ExtractToFile($e,$to,$true)
    }}finally{$z.Dispose()}
    if($leg -eq 'b'){$a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$dest/NavalFX/NavalFX.dll",$rp);try{$a.Name.Name='NavalFXBaseline';$a.Write("$dest/NavalFX/NavalFXBaseline.dll")}finally{$a.Dispose()}}
}}