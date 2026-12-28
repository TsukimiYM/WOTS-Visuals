using System;
using System.Collections.Generic;
using Ceto;
using HarmonyLib;
using UnityEngine;
using WotsOcean;

static class GunBlastHarness
{
    static void Check(bool cond, string label) { WakeTracksHarness.Check(cond, "GunBlast/Impact: " + label); }

    internal static void Run()
    {
        GunBlast.Release();
        WaterImpact.Release();

        // 1. Caliber monotonicity & small-caliber cutoff (< 95mm ignored).
        var p460 = GunBlast.ComputeProfile(460, 3, 15f, 7f);
        var p406 = GunBlast.ComputeProfile(406, 3, 14f, 7f);
        var p356 = GunBlast.ComputeProfile(356, 2, 13f, 7f);
        var p203 = GunBlast.ComputeProfile(203, 2, 10f, 7f);
        var p152 = GunBlast.ComputeProfile(152, 3, 9f, 7f);
        var p127dd = GunBlast.ComputeProfile(127, 1, 5.5f, 6f);
        var p127bb = GunBlast.ComputeProfile(127, 2, 20f, 10f);
        var p76 = GunBlast.ComputeProfile(76, 1, 5f, 5f);
        var p40 = GunBlast.ComputeProfile(40, 2, 6f, 10f);

        Check(p460.Valid && p406.Valid && p356.Valid && p203.Valid && p152.Valid && p127dd.Valid, "naval calibers >= 95mm valid");
        Check(!p76.Valid && !p40.Valid, "small AA/deck guns < 95mm strictly ignored");
        Check(p460.SeaStrength >= p406.SeaStrength && p406.SeaStrength > p356.SeaStrength &&
              p356.SeaStrength > p203.SeaStrength && p203.SeaStrength > p152.SeaStrength &&
              p460.LifeSeconds > p406.LifeSeconds,
              "caliber sea impingement and duration monotonic");
        Check(p460.FanLength > p406.FanLength && p406.FanLength > p356.FanLength &&
              p356.FanLength > p203.FanLength && p203.FanLength > p127dd.FanLength,
              "caliber fan footprint monotonic");
        Check(p127dd.SeaStrength > p127bb.SeaStrength * 2.0f,
              "low-freeboard DD 127mm hits sea much harder than high BB 127mm secondary");

        // 2. Elevation attenuation: flat fire >> high-angle AA, while optical flash remains active at elevation.
        var flat = GunBlast.ComputeProfile(406, 3, 14f, 6f);
        var mid = GunBlast.ComputeProfile(406, 3, 14f, 28f);
        var aa = GunBlast.ComputeProfile(406, 3, 14f, 65f);
        Check(flat.SeaStrength > mid.SeaStrength * 1.5f && aa.SeaStrength < flat.SeaStrength * 0.12f,
              "high elevation strongly attenuates aerodynamic sea impingement");
        Check(aa.FlashStrength > flat.FlashStrength * 0.40f,
              "high elevation still retains optical fireball illumination on water");

        // 3. Same-turret multi-barrel constructive merge vs separate turrets.
        var ocean = new Ocean();
        Ocean.Instance = ocean;
        ocean.OceanTime.Now = 10f;
        ocean.PositionOffset = new Vector3(100f, 0f, -50f);
        ocean.WindDirVector = new Vector3(0.6f, 0f, 0.8f);
        ocean.Spectrum.windSpeed = 10f;
        var ship = new UnitSea();
        ship.unitData.length = 270f; ship.unitData.width = 33f;
        var mount = new WeaponMount { parentUnit = ship };
        var mat = new Material(new Shader { name = "WOTS/OceanTopSide_TFA" });
        var mistShader = new Shader { name = "WOTS/BlastMist" };
        var curl = new Texture2D();
        var cam = new Camera();
        cam.transform.position = new Vector3(15f, 4f, -8f);

        // Enable gate via Tick
        GunBlast.Tick(ocean, mat, mistShader, curl, cam, true, true, true, false, false, 0f, Vector3.up, Color.clear);
        int s0 = GunBlast.RecordBlastInternal(10f, 102f, -43f, 1.4f, 1f, 0f, 7f, 406, 100f, -50f, 0f, 1f, 1.8f, 13.8f, mount, ship, 0, new Vector2(115f, -58f), new Vector2(0.5f, 0.7f), true);
        int s1 = GunBlast.RecordBlastInternal(10.08f, 102.1f, -43f, 1.4f, 1f, 0f, 7f, 406, 100f, -50f, 0f, 1f, 1.8f, 13.8f, mount, ship, 0, new Vector2(115f, -58f), new Vector2(0.5f, 0.7f), true);
        int s2 = GunBlast.RecordBlastInternal(10.10f, 102f, -57f, 1.4f, 1f, 0f, 7f, 406, 100f, -50f, 0f, 1f, 1.8f, 13.8f, mount, ship, 2, new Vector2(115f, -58f), new Vector2(0.5f, 0.7f), true);
        Check(s0 >= 0 && s1 == s0 && s2 != s0, "same turret merges constructively; distinct turrets occupy separate slots");

        // 4. FloatingOrigin invariance, wind-drifting mist draw, pause freeze, and flash decay.
        int prevMeshDraws = Graphics.MeshDraws;
        ocean.OceanTime.Now = 10.15f;
        ocean.PositionOffset = new Vector3(850f, 0f, 700f); // massive FloatingOrigin rebase!
        GunBlast.Tick(ocean, mat, mistShader, curl, cam, true, true, true, false, false, 0f, Vector3.up, Color.clear);
        Check(GunBlast.ActiveCount == 2 && Shader.GlobalFloats["Wots_BlastCount"] == 2f, "2 active turret blasts survive FloatingOrigin rebase");
        Check(BlastMist.ActivePuffs > 0 && Graphics.MeshDraws == prevMeshDraws + 1, "skimming mist emits & submits single DrawMesh");
        Check(Shader.GlobalArrays["Wots_BlastFlash"][0].x > 0.1f, "flash active right after firing");

        // Advance past flash window -> flash strictly zero while spindrift persists.
        ocean.OceanTime.Now = 10.85f;
        GunBlast.Tick(ocean, mat, mistShader, curl, cam, true, true, true, false, true, 0f, Vector3.up, Color.clear);
        Check(Shader.GlobalArrays["Wots_BlastFlash"][0].x == 0f && GunBlast.ActiveCount == 2,
              "muzzle flash extinguishes cleanly after flash window while spindrift persists");

        // Toggle off clears gun blast cleanly while keeping Wots_BlastParams.z (impact) independent.
        GunBlast.Tick(ocean, mat, mistShader, curl, cam, false, true, true, false, false, 0f, Vector3.up, Color.clear);
        Check(GunBlast.ActiveCount == 0 && BlastMist.ActivePuffs == 0 && Shader.GlobalFloats["Wots_BlastCount"] == 0f,
              "panel disable clears active blasts, mist puffs, and GPU count immediately");
        Check(mat.GetVector("Wots_BlastParams").x == 0f && mat.GetVector("Wots_BlastParams").z == 1f && mat.GetVector("Wots_BlastParams").y > 0f,
              "Wots_BlastParams preserves wind speed and independent impact flag when blast is off");

        // 5. Rewind resets cleanly, and dual-edition Install patches both SpawnAmmo and SpawnAmmos.
        GunBlast.Tick(ocean, mat, mistShader, curl, cam, true, true, true, false, false, 0f, Vector3.up, Color.clear);
        GunBlast.RecordBlastInternal(12f, 102f, -43f, 1.4f, 1f, 0f, 7f, 406, 100f, -50f, 0f, 1f, 1.8f, 13.8f, mount, ship, 0, new Vector2(115f, -58f), Vector2.right, true);
        ocean.OceanTime.Now = 12.1f;
        GunBlast.Tick(ocean, mat, mistShader, curl, cam, true, true, true, false, false, 0f, Vector3.up, Color.clear);
        Check(GunBlast.ActiveCount == 1, "fresh blast registered before rewind");
        ocean.OceanTime.Now = 5.0f; // rewind!
        GunBlast.Tick(ocean, mat, mistShader, curl, cam, true, true, true, false, false, 0f, Vector3.up, Color.clear);
        Check(GunBlast.ActiveCount == 0 && BlastMist.ActivePuffs == 0, "time rewind wipes stale blasts and mist");

        // 6. Active visual events beyond the original 16-entry reservation.
        ocean.OceanTime.Now = 20f;
        for (int k = 0; k < 22; k++)
            GunBlast.RecordBlastInternal(20f + k * 0.01f, 100f + k * 25f, 0f, 1.4f, 1f, 0f, 7f, 406, 0f, 0f, 0f, 1f, 0f, 0f, null, null, k, new Vector2(100f, 0f), Vector2.right, false);
        ocean.OceanTime.Now = 20.3f;
        GunBlast.Tick(ocean, mat, mistShader, curl, cam, true, false, true, false, false, 0f, Vector3.up, Color.clear);
        Check(GunBlast.ActiveCount == 22, "all 22 active blasts retained above original capacity");
        // Dense synthetic puffs use multiple bounded meshes, never eviction.
        int meshStart=Graphics.MeshDraws;
        for(int k=0;k<48;k++)BlastMist.EmitForBlast(k,0,1,0,3,3,1f,Vector2.zero,0,0,0,1,0,0,false);
        BlastMist.StepAndDraw(0f,ocean,mistShader,curl,cam,Vector2.zero,false,false,0f,Vector3.up,Color.clear);
        Check(BlastMist.ActivePuffs>BlastMist.PuffsPerMesh&&Graphics.MeshDraws-meshStart>1,"dense mist retains all active puffs in multiple 16-bit meshes");

        int beforePatches = Harmony.Patches;
        GunBlast.Uninstall();
        GunBlast.Install(new Harmony("gunblast-test"));
        Check(Harmony.Patches == beforePatches + 2, "dual-edition hook installs on both SpawnAmmo and SpawnAmmos when present");
        GunBlast.Release();

        // === 7. WaterImpact Ordnance Scaling, Torpedo Exclusion, Eviction, & Decal Suppression ===
        var torp = WaterImpact.ComputeProfile(AmmoType.Torpedo, ShellType.AP, 400f, 2f, "splashLarge", 0f, false);
        var airTorp = WaterImpact.ComputeProfile(AmmoType.Aerial_Torpedo, ShellType.AP, 300f, 2f, "splashTiny", 0f, false);
        Check(!torp.Valid && !airTorp.Valid, "torpedoes and aerial torpedoes strictly excluded from WaterImpact");

        var shLargeHE = WaterImpact.ComputeProfile(AmmoType.Shell, ShellType.HE, 300f, 1f, "splashLarge", 0f, false);
        var shLargeAP = WaterImpact.ComputeProfile(AmmoType.Shell, ShellType.AP, 300f, 1f, "splashLarge", 0f, false);
        var shMed = WaterImpact.ComputeProfile(AmmoType.Shell, ShellType.HE, 160f, 0.8f, "splashMedium", 0f, false);
        var shSmall = WaterImpact.ComputeProfile(AmmoType.Shell, ShellType.HE, 70f, 0.5f, "splashSmall", 0f, false);
        var shMicro = WaterImpact.ComputeProfile(AmmoType.Shell, ShellType.AAA, 6f, 0.2f, "splashMicro", 0f, false);
        var bomb = WaterImpact.ComputeProfile(AmmoType.Bomb, ShellType.HE, 280f, 1.5f, "bombWater", 0f, false);
        var dcShallow = WaterImpact.ComputeProfile(AmmoType.Depth_Charge, ShellType.HE, 200f, 2f, "depthChargeSurface", 14f, true);
        var dcDeep = WaterImpact.ComputeProfile(AmmoType.Depth_Charge, ShellType.HE, 200f, 2f, "depthChargeSurface", 90f, true);

        Check(shLargeHE.Valid && shMed.Valid && shSmall.Valid && shMicro.Valid && bomb.Valid && dcShallow.Valid,
              "shell, bomb, and depth-charge profiles valid");
        Check(shLargeHE.BaseRadiusScene > shMed.BaseRadiusScene && shMed.BaseRadiusScene > shSmall.BaseRadiusScene && shSmall.BaseRadiusScene > shMicro.BaseRadiusScene,
              "shell impact radius monotonic from Large BB to Micro AA");
        Check(shLargeHE.LifeSeconds > shMed.LifeSeconds && shMed.LifeSeconds > shSmall.LifeSeconds && shSmall.LifeSeconds > shMicro.LifeSeconds,
              "shell boil persistence monotonic across caliber tiers");
        Check(shLargeHE.FlashStrength > 0.3f && shLargeAP.FlashStrength == 0f && bomb.FlashStrength > 0.4f,
              "HE/bomb surface detonation flashes while AP shell plunges without fake fire");
        Check(dcShallow.IsDepthCharge && dcShallow.Strength > dcDeep.Strength * 1.8f && dcDeep.BaseRadiusScene > dcShallow.BaseRadiusScene,
              "shallow depth charge boils stronger; deep depth charge produces wider softer upwelling");

        // Priority eviction: flood 40 micro AA hits after 4 BB hits -> BB hits survive eviction!
        ocean.OceanTime.Now = 30f;
        WaterImpact.Tick(ocean, mat, true);
        int bbSlot = WaterImpact.RecordImpactInternal(30f, 200f, 50f, 1f, 0f, 0.4f, AmmoType.Shell, ShellType.HE, 300f, 1f, "splashLarge", 0f, false, new Vector2(200f, 50f));
        for (int k = 0; k < 40; k++)
            WaterImpact.RecordImpactInternal(30.05f + k * 0.005f, 205f + k * 2f, 50f, 1f, 0f, 0.2f, AmmoType.Air_Gun, ShellType.AAA, 5f, 0.1f, "splashMicro", 0f, false, new Vector2(200f, 50f));
        ocean.OceanTime.Now = 30.30f;
        WaterImpact.Tick(ocean, mat, true);
        Check(bbSlot >= 0 && WaterImpact.ActiveCount == 41 && mat.GetFloat("Wots_ImpactCount") == WaterImpact.ActiveCount,
              "all active impacts retained above original capacity");
        // Verify BB large radius survived among the 32 packed GPU entries!
        bool foundBB = false;
        var packedPos = mat.GetVectorArray("Wots_ImpactPos");
        for (int k = 0; k < WaterImpact.ActiveCount; k++)
            if (packedPos[k].z > 1.5f) { foundBB = true; break; }
        Check(foundBB, "heavy battleship impact survives AA machine-gun priority eviction");

        // Non-destructive splash Ceto overlay emitter muting & clean restore on disable.
        var splashGo = new GameObject();
        var splashEmitter = new AddWaveOverlayBase();
        var splashNode = new WaveOverlay();
        splashEmitter.Enqueue(splashNode);
        splashGo.Components.Add(splashEmitter);
        WaterImpact.TrackSplashObject(splashGo);
        var muted = new HashSet<Vector4[]>(WakeReference<Vector4[]>.Instance);
        WaterImpact.CollectMutedImpactCorners(muted, null);
        Check(WaterImpact.SuppressNativeSplashOverlays && muted.Contains(splashNode.Corners),
              "tracked splash AddWaveOverlayBase corners cleanly queued for silent blit suppression");

        // Rewind & disable clear everything cleanly.
        ocean.OceanTime.Now = 12f; // rewind
        WaterImpact.Tick(ocean, mat, true);
        Check(WaterImpact.ActiveCount == 0 && !WaterImpact.SuppressNativeSplashOverlays,
              "time rewind wipes stale water impacts and tracked splash emitters");

        int beforeImpactPatches = Harmony.Patches;
        WaterImpact.Uninstall();
        WaterImpact.Install(new Harmony("impact-test"));
        Check(Harmony.Patches == beforeImpactPatches + 4,
              "WaterImpact installs all 4 dual-edition hooks (CheckWaterHit, ExplodeAmmunition, Sink, CreatePooled)");
        WaterImpact.Release();
    }
}
