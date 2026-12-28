param([string]$Regular='E:\War on the Sea 1.09A',[string]$Full='E:\War On The Sea SPE V1.09')
$ErrorActionPreference='Stop';$r=$PSScriptRoot;$proof=Join-Path $r 'delivery/proof';[IO.Directory]::CreateDirectory($proof)|Out-Null
$sdk=dotnet --list-sdks|Select-Object -Last 1; if($sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Install a .NET SDK'};$csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$result=@();foreach($q in @(@('normal',$Regular),@('full',$Full))){
  $dir=$q[1];$managed=Join-Path $dir 'WarOnTheSea_Data\Managed';$core=Join-Path $dir 'BepInEx\core'
  $flags=@(foreach($name in 'mscorlib','System','System.Core','UnityEngine','UnityEngine.UI','Assembly-CSharp'){ $p=(Resolve-Path -LiteralPath (Join-Path $managed "$name.dll")).Path;"/r:$p" };foreach($name in 'BepInEx','0Harmony'){ $p=(Resolve-Path -LiteralPath (Join-Path $core "$name.dll")).Path;"/r:$p" })
  $out=Join-Path $r ('obj/hosts/'+$q[0]);[IO.Directory]::CreateDirectory($out)|Out-Null;$dll=Join-Path $out 'NavalFX.dll'
  $sources=@((Get-ChildItem -LiteralPath (Join-Path $r 'src') -Filter '*.cs' -File|Sort-Object Name).FullName)
  & dotnet $csc /nologo /noconfig /nostdlib+ /deterministic+ /optimize+ /warnaserror+ /langversion:7.3 /target:library "/out:$dll" @flags @sources "$r\obj\BundleInfo.cs"
  if($LASTEXITCODE){throw ('Reference compatibility compile failed: '+$q[0])}
  $row=[ordered]@{target=$q[0];assembly_csharp=(Get-FileHash -LiteralPath "$managed\Assembly-CSharp.dll").Hash;unity=(Get-FileHash -LiteralPath "$managed\UnityEngine.dll").Hash;compiled=(Get-FileHash -LiteralPath $dll).Hash;release=(Get-FileHash -LiteralPath "$r\dist\NavalFX\NavalFX.dll").Hash;scope='compile-time reference resolution, not launched'}
  if($row.compiled -ne $row.release){throw 'non-identical release assembly'};$result+=$row
}
[IO.File]::WriteAllText((Join-Path $proof 'host-compat.json'),(ConvertTo-Json -InputObject $result -Depth 5),(New-Object Text.UTF8Encoding($false)));$result|ConvertTo-Json -Depth 5