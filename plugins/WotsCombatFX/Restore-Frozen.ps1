# Recover the immutable compressed page banks without a GPU rebake (exact bytes from the final packages).
[CmdletBinding()]param([string]$Packages=(Join-Path $PSScriptRoot 'delivery'))
$ErrorActionPreference='Stop';$r=$PSScriptRoot;$id=Get-Content -Raw -Encoding utf8 -LiteralPath "$r/docs/cache4_4-identity.json"|ConvertFrom-Json;Add-Type -AssemblyName System.IO.Compression.FileSystem
foreach($tier in 'HQ','Low'){$tile=@{HQ=512;Low=256}[$tier];$p="$Packages/WotsCombatFX-cache4_4-0.4.1-$tier.zip";$z=[IO.Compression.ZipFile]::OpenRead($p)
try{foreach($n in 'pages.idx','pages.bin'){$hash=$id.$tier.$n;$e=$z.GetEntry("NavalFX/Cache4_4/$tile/$n");if(!$e){throw 'missing entry'}
$to="$r/assets/hot44/$tier/$n";[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))|Out-Null;$staged="$to.restore";[IO.Compression.ZipFileExtensions]::ExtractToFile($e,$staged,$true);if((Get-FileHash -LiteralPath $staged).Hash -ne $hash){throw 'page verification failed'};Copy-Item -LiteralPath $staged -Destination $to -Force;Remove-Item -LiteralPath $staged
}}finally{$z.Dispose()}}