[CmdletBinding()]param([switch]$Apply)
$ErrorActionPreference='Stop'
$expected='E:\War on the Sea 1.09A\codex\blast\cache\cache1_2c'; $r=(Resolve-Path -LiteralPath (Split-Path $PSScriptRoot -Parent)).ProviderPath
if(!$r.Equals($expected,[StringComparison]::OrdinalIgnoreCase)){throw 'This cleanup may be run only in the original, explicitly named new folder.'}
function NoLink([string]$path){$a=(Get-Item -LiteralPath $path -Force).Attributes;if(($a -band [IO.FileAttributes]::ReparsePoint)-ne 0){throw "refuse reparse: $path"}}
for($a=$r;$a;){NoLink $a;$parent=[IO.Directory]::GetParent($a);if(!$parent){break};$a=$parent.FullName}
function Size([string]$path){[long]((Get-ChildItem -LiteralPath $path -Force -File -Recurse | Measure-Object -Property Length -Sum).Sum)}
function Check([string]$p){$x=(Resolve-Path -LiteralPath $p).ProviderPath;if(!$x.StartsWith($r+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw "outside boundary: $x"};for($t=$x;$t -ne $r;){NoLink $t;$t=[IO.Directory]::GetParent($t).FullName};$x}
$q=Get-Content -LiteralPath (Join-Path $r 'review\proof\decoded.json') -Raw | ConvertFrom-Json;if(!$q.equal_to_unity_rgb -or $q.frames -ne 1862 -or $q.late_total -ne 271 -or $q.no_added_sea_surface_frames -ne 10 -or $q.pages.Count -ne 64){throw 'incomplete image evidence'}
if($q.'late_1.25_s_identical' -ne 271){throw 'late baseline comparison incomplete'}
$videos=@(Get-Content -LiteralPath (Join-Path $r 'review\proof\videos.json') -Raw | ConvertFrom-Json);if ($videos.Count -ne 3){throw 'three deliverable previews required'}
foreach($v in $videos){$p=Check (Join-Path (Join-Path $r 'delivery') $v.file);if((Get-Item -LiteralPath $p).Length -ne $v.bytes -or $v.info.streams.Count -ne 1 -or $v.info.streams[0].codec_type -ne 'video' -or $v.bytes -ge 20971520){throw 'incomplete video evidence'}}
$lock=Get-Content -LiteralPath (Join-Path $r 'delivery\package-lock.json') -Raw | ConvertFrom-Json
$repack=Get-Content -LiteralPath (Join-Path $r 'review\proof\self-contained-repack.json') -Raw | ConvertFrom-Json
foreach($tier in 'HQ','Low'){$package=$lock.$tier;$p=Check (Join-Path (Join-Path $r 'delivery') $package.zip);if((Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash -ne $package.sha256 -or $package.sha256 -ne $repack.$tier.sha256){throw 'bad package'}}
if((Get-Item -LiteralPath (Join-Path $r 'review\Cache1_2c_Comparison_Lossless.mkv')).Length -ne 462189030){throw 'master missing/changed'}
if((Get-Content -LiteralPath (Join-Path $r 'review\proof\gpu-paired.json') -Raw | ConvertFrom-Json).valid_timestamps -ne 1536){throw 'missing paired run'}
if((Get-Content -LiteralPath (Join-Path $r 'review\proof\baseline-seal.json') -Raw | ConvertFrom-Json).verified_unique_manifest_records -ne 488){throw 'baseline verification is wrong'}
$allowed=@('review\frames','review\pilotframes','review\Unity\Library','review\Unity\Temp','review\Unity\obj','review\Unity\Logs','review\data','review\field\axial.raw','review\field\lobes.raw','review\Unity\Assets\Editor\cacheaxial.asset','review\Unity\Assets\Editor\cachelobes.asset','obj','candidate\candidate','candidate\candidate.manifest','reproduce\media.py','reproduce\bake_spatial_field.py')
$list=@();$before=Size $r
foreach($rel in $allowed){$p=Join-Path $r $rel;if(!(Test-Path -LiteralPath $p)){continue};$path=Check $p;$it=Get-Item -LiteralPath $path -Force
 if($it.PSIsContainer){$link=Get-ChildItem -LiteralPath $path -Recurse -Force | Where-Object {($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0} | Select-Object -First 1;if($link){throw "refuse child link: $($link.FullName)"};$bytes=Size $path}else{$bytes=$it.Length}
 $list+=[PSCustomObject]@{relative=$rel;path=$path;bytes=$bytes;directory=$it.PSIsContainer}
}
$sum=[long](($list|Measure-Object bytes -Sum).Sum);Write-Host "Inspected $($list.Count) exact regenerated targets, $sum bytes, whole before $before."
if(!$Apply){$list|Select-Object relative,bytes;return};if(!$list.Count){Write-Host 'Nothing new to clean.';return}
foreach($item in $list){$path=Check $item.path;if($item.directory){Remove-Item -LiteralPath $path -Recurse -Force}else{Remove-Item -LiteralPath $path -Force}}
$after=Size $r
$record=[PSCustomObject]@{boundary=$r;before_bytes=$before;after_bytes_before_writing_this_record_and_manifest=$after;removed_bytes=$sum;protected='prior caches, game, main library, all siblings, artwork sources, candidate binaries, test packages, FFV1 master and proofs';removed=@($list|Select-Object relative,bytes)}
[IO.File]::WriteAllText((Join-Path $r 'review\proof\cleanup.json'),($record|ConvertTo-Json -Depth 5),[Text.UTF8Encoding]::new($false))
Write-Host "Cleaned $sum; remaining $after before the final manifest."
