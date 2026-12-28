param([string]$GameRoot=$env:WOTS_GAME_ROOT,[string]$ReferenceRoot)
$ErrorActionPreference='Stop';$r=Split-Path $PSScriptRoot
$core="$GameRoot\BepInEx\core";$m="$GameRoot\WarOnTheSea_Data\Managed"
if($ReferenceRoot){$m=(Resolve-Path -LiteralPath $ReferenceRoot).Path}
Add-Type -Path "$core\Mono.Cecil.dll";$rs=[Mono.Cecil.DefaultAssemblyResolver]::new();$rs.AddSearchDirectory($m);$rs.AddSearchDirectory($core);$rp=[Mono.Cecil.ReaderParameters]::new();$rp.AssemblyResolver=$rs
$a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$r\dist\NavalFX\NavalFX.dll",$rp)
$h=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$m\Assembly-CSharp.dll",$rp)
$refs=@($a.MainModule.GetMemberReferences()|? {$_.DeclaringType.Scope.Name -eq 'Assembly-CSharp'})
foreach($ref in $refs){
    $target=$ref.Resolve()
    if(!$target -or $target.Module.Mvid -ne $h.MainModule.Mvid){throw "Wrong or unresolved host member $ref"}
}
$fields=$h.MainModule.GetType('Ammunition').Fields
if($refs.Name -contains 'calibre'){throw 'Extended-only static field binding'}
if(($h.MainModule.GetType('AmmoType').Fields|Where-Object Name -eq Shell).Constant -ne 0){throw 'Unexpected AmmoType.Shell'}
$en=$h.MainModule.GetType('AmmoType').Fields
foreach($pair in @(@('Shell',0),@('Torpedo',1),@('Aerial_Torpedo',2),@('Depth_Charge',3),@('Aerial_Depth_Charge',4),@('Bomb',5),@('Rocket',6),@('Air_Gun',7),@('Air_Turret',8))){if(($en|Where-Object Name -eq $pair[0]).Constant -ne $pair[1]){throw 'Unexpected plume owner enum'}}
$mode=if($fields.Name -contains 'calibre'){'optional calibre'}else{'Heavy fallback'}
"Host direct impact mode = $mode"
$hits=@($h.MainModule.GetType('ObjectPool').Methods|? Name -in 'Instanciate','Recycle';$h.MainModule.GetType('Ammunition').Methods|? Name -in 'CheckWaterHit','ExplodeAmmunition')|% FullName
$expected=@('UnityEngine.GameObject ObjectPool::Instanciate(UnityEngine.Vector3,UnityEngine.Quaternion)','System.Void ObjectPool::Recycle(UnityEngine.GameObject)','System.Void Ammunition::CheckWaterHit()','System.Void Ammunition::ExplodeAmmunition(UnityEngine.GameObject,System.Boolean,System.Boolean,Unit)')
foreach($s in $expected){if($hits -notcontains $s){throw "Missing $s"}}
$audio=@($a.MainModule.GetMemberReferences()|? {$_.DeclaringType.FullName -match 'UnityEngine.Audio(Source|Listener)' -and $_.Name -notmatch '^get_'})
if($audio.Count){throw 'Unexpected audio write/playback method.'}
"Host $((Get-FileHash -LiteralPath "$m\Assembly-CSharp.dll").Hash); $($refs.Count) resolved direct members, $($expected.Count) checked dynamic signatures; 0 audio mutation/playback refs."
