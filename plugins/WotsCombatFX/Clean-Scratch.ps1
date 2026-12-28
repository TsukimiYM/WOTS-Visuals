[CmdletBinding()]param()
$ErrorActionPreference='Stop';$root=(Resolve-Path -LiteralPath $PSScriptRoot).Path
if((Split-Path $root -Leaf) -ne 'work-combatfx-cache4_4' -or !(Test-Path -LiteralPath "$root/delivery/proof/RESULTS.md") -or !(Test-Path -LiteralPath "$root/delivery/WotsCombatFX-cache4_4-source.zip")){throw 'Only the verified 4-4 output workspace may be cleaned.'}
$allowed=@('obj','QAUnity/Library','QAUnity/Temp','QAUnity/Assets/Runtime','QAUnity/Assets/Editor','ShaderBuilder/Library','ShaderBuilder/Temp')
$cleaned=@()
foreach($rel in $allowed){$target=Join-Path $root $rel;if(!(Test-Path -LiteralPath $target)){continue};$full=(Resolve-Path -LiteralPath $target).Path
 if($full -ne [IO.Path]::GetFullPath((Join-Path $root $rel)) -or !$full.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Unexpected path: $full"}
 $q=Get-Item -LiteralPath $full -Force; for($a=$q;$a -and $a.FullName.Length -ge $root.Length;$a=$a.Parent){if(($a.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw "Reparse in ancestry: $full"}}
 if(@(Get-ChildItem -LiteralPath $full -Force -Recurse -Attributes ReparsePoint|Select-Object -First 1).Count){throw "Reparse in generated tree: $full"}
 $bytes=(Get-ChildItem -LiteralPath $full -Recurse -File -Force |Measure-Object Length -Sum).Sum
 Remove-Item -LiteralPath $full -Recurse -Force;$cleaned+="$rel : $bytes bytes"
}
foreach($rel in 'qa/Gpu44.aux','qa/Gpu44.extra','qa/Moving44.csfrag','qa/GpuAB.cs','tools/make_gpu44_dev.py','tools/add_live44_dev.py','tools/prepare44_dev.py','QAUnity/Assets/Runtime.meta','QAUnity/Assets/Editor.meta'){
 $t=Join-Path $root $rel;if(Test-Path -LiteralPath $t -PathType Leaf){Remove-Item -LiteralPath $t -Force}}
foreach($file in Get-ChildItem -LiteralPath "$root/qa" -File){if($file.Extension -notin '.csv','.png','.log'){continue};if($file.Extension -eq '.log' -and !(Test-Path -LiteralPath (Join-Path "$root/delivery/proof" $file.Name))){continue};Remove-Item -LiteralPath $file.FullName -Force}
[IO.File]::WriteAllLines("$root/delivery/proof/cleanup.txt",[string[]]$cleaned);$cleaned
