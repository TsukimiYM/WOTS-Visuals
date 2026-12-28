[CmdletBinding()]param([Parameter(Mandatory)][string]$Steam,[Parameter(Mandatory)][string]$Extended,[Parameter(Mandatory)][string]$Core,[string]$Python='python')
$ErrorActionPreference='Stop'
$r=Split-Path $PSScriptRoot
Add-Type -Path (Join-Path $Core 'Mono.Cecil.dll')
$reference=$null
foreach($set in @($Steam,$Extended)){
    $inputDll=(Resolve-Path (Join-Path $set 'Assembly-CSharp.dll')).Path
    $hostHash=(Get-FileHash $inputDll).Hash
    $a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($inputDll)
    try {
        $types=@{}
        foreach($t in $a.MainModule.GetTypes()){ $types[$t.FullName]=$t }
        function Test-VisualCall([string]$type,[string]$method,[string[]]$need){
            $m=$types[$type].Methods | Where-Object Name -eq $method
            if(!$m){throw "Missing $type.$method"}
            $il=($m.Body.Instructions | ForEach-Object ToString) -join ' '
            foreach($key in $need){if(!$il.Contains($key)){throw "No $key in $type.$method"}}
        }
        Test-VisualCall 'EnvironmentSwitch' 'SwitchToUnderwater' @('EnvironmentSwitch::SetFog','stfld System.Boolean EnvironmentSwitch::isUnderwater','ThirdPersonCamera::ApplyPostProcessingLut','ThirdPersonCamera::LateUpdate')
        Test-VisualCall 'EnvironmentSwitch' 'ManualUnderwaterSwitch' @('EnvironmentSwitch::SwitchToUnderwater')
        Test-VisualCall 'EngagementManager' 'InitialiseEngagement' @('EngagementManager::engagementData')
        Test-VisualCall 'EngagementManager' 'ClearEngagementScene' @('EngagementManager::engagementData')
        Write-Output "PASS water switch, nested LUT and camera, engagement init and clear $hostHash"
        Test-VisualCall 'UnitAir' 'ApplyUnitMovement' @('airSplashShallow','airSplashSteep','ObjectPoolManager::CreatePooled')
        Test-VisualCall 'UnitAir' $(if($set -eq $Steam){'OnCollisionEnter'}else{'OnCollisionStay'}) @('airHitSea','ObjectPoolManager::CreatePooled')
        Test-VisualCall 'DamageableSea' 'CheckSinking' @('sinkingFoamObject','ObjectPoolManager::CreatePooled','Ceto.FoamFadeOverlay::size','DamageableSea::sinkingFoam','DamageableSea::parentUnitSea','UnitSea::overlay')
        Test-VisualCall 'UnitSea' $(if($set -eq $Steam){'UpdateMovementData'}else{'ApplyUnitMovementDelay'}) @('Unit::isDestroyed','Unit::damageableSea','DamageableSea::CheckSinking')
        Test-VisualCall 'UnitSea' 'InitialiseFoams' @('UnitSea::overlay','UnitData::hullFoamWidth','Ceto.AddWaveOverlay::width')
        Test-VisualCall 'Ceto.AddWaveOverlay' 'Start' @('Ceto.AddWaveOverlay::foamTexture','set_FoamTex','OverlayManager::Add')
        Test-VisualCall 'Ceto.FoamFadeOverlay' 'AddFoam' @('Ceto.AddWaveOverlayBase::m_overlays','Ceto.OverlayManager::Add')
        Test-VisualCall 'Ceto.AddWaveOverlayBase' 'get_Overlays' @('System.Collections.Generic.List','m_overlays')
        Test-VisualCall 'Ceto.OverlayManager' 'RenderFoamOverlays' @('ldc.i4.2','ldc.i4.5','get_Corners','::Blit')
        Write-Output "PASS pool, keys, separate ship hull + fade, Ceto list, foam passes, corners $hostHash"
    }finally{$a.Dispose()}
    & "$r/Build.ps1" -ManagedRoot $set -CoreRoot $Core -Python $Python
    $hash=(Get-FileHash "$r/dist/WotsOcean/WotsOcean.dll").Hash
    Write-Output "DLL $hash"
    if($reference -and $hash -ne $reference){throw 'Build differs across hosts'}
    $reference=$hash
}
