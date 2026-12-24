using System;
using System.Collections;
using System.Reflection;
using Ceto;
using HarmonyLib;
using UnityEngine;

namespace WotsOcean
{
    internal static class GunBlast
    {
        internal const int MaxBlasts = 16;
        const float MinCalibreMm = 95f;
        const float MergeWindowSec = 0.45f;

        internal struct Profile
        {
            public float SeaStrength;
            public float FlashStrength;
            public float FanLength;
            public float FanWidth;
            public float LifeSeconds;
            public float FlashSeconds;
            public bool Valid;
        }

        struct Slot
        {
            public bool Active;
            public WeaponMount Mount;
            public UnitSea Ship;
            public int TurretIndex;
            public int Calibre;
            public int Barrels;
            public float FireTime;
            public float LastBarrelTime;
            public float SeaX, SeaZ;
            public float MuzzleHeight;
            public float DirX, DirZ;
            public float ElevDeg;
            public float SeaStrength, FlashStrength;
            public float FanLength, FanWidth;
            public float LifeSeconds, FlashSeconds;
            public float Seed;
            public float HullX, HullZ, HullFwdX, HullFwdZ, HullHalfW, HullHalfL;
        }

        static readonly Slot[] Slots = new Slot[MaxBlasts];
        static readonly Vector4[] GPos = new Vector4[MaxBlasts];
        static readonly Vector4[] GDir = new Vector4[MaxBlasts];
        static readonly Vector4[] GFlash = new Vector4[MaxBlasts];
        static readonly Vector4[] GHullPos = new Vector4[MaxBlasts];
        static readonly Vector4[] GHullDim = new Vector4[MaxBlasts];

        static bool installed;
        static bool activeGate;
        static float lastOceanTime = float.NaN;
        static int seedCounter;
        static int activeCount;

        internal static int ActiveCount { get { return activeCount; } }

        static bool Finite(float x) { return !float.IsNaN(x) && !float.IsInfinity(x); }

        static float Smoothstep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // Documentary-realism Hopkinson-Cranz & optical fireball scaling from real WWII naval ordnance.
        // Inputs: calibre in mm, concurrent barrels in turret, muzzle height above sea in real metres,
        // barrel elevation angle in degrees (positive upward). Outputs fan dimensions in scene units (1 = 10 m).
        internal static Profile ComputeProfile(int calibreMm, int barrels, float muzzleHeightM, float elevDeg)
        {
            Profile p = default(Profile);
            if (calibreMm < MinCalibreMm || !Finite(muzzleHeightM) || !Finite(elevDeg)) return p;

            int n = Mathf.Clamp(barrels, 1, 6);
            float dRatio = Mathf.Clamp((float)calibreMm / 406f, 0.22f, 1.35f);
            float h = Mathf.Clamp(muzzleHeightM, 1.8f, 60f);
            float elevClamped = Mathf.Clamp(elevDeg, -10f, 85f);
            float elevRad = Mathf.Max(0f, elevClamped) * Mathf.Deg2Rad;

            // Elevation coupling: low flat trajectories hammer the sea; high-angle/AA shoots over it.
            float cosE = Mathf.Cos(elevRad);
            float fElev = Mathf.Lerp(1f, 0.12f, Smoothstep(8f, 52f, elevClamped)) * Mathf.Pow(Mathf.Max(0f, cosE), 1.6f);

            // Characteristic blast length scale R_ref (metres) scales with (charge mass)^(1/3) ~ d^0.92 * N^0.25.
            float rRefM = 26f * Mathf.Pow(dRatio, 0.92f) * Mathf.Pow(n, 0.25f);
            float zRatio = h / Mathf.Max(2f, rRefM);

            // Surface aerodynamic impingement strength (0..1.35). Low-freeboard DD 127mm stays crisp,
            // while high-superstructure BB 127mm secondary naturally attenuates sharply.
            float seaStr = (1f / (0.42f + Mathf.Pow(zRatio, 1.55f))) * fElev * Mathf.Pow(dRatio, 0.55f);
            seaStr = Mathf.Clamp(seaStr, 0f, 1.35f);

            // Fireball optical luminosity still illuminates the sea at elevated angles (e.g. night star/AA).
            float flashStr = Mathf.Pow(dRatio, 1.65f) * Mathf.Pow(n, 0.50f) / (0.65f + 0.032f * h);
            flashStr = Mathf.Clamp(flashStr * (0.45f + 0.55f * Mathf.Max(0.25f, cosE)), 0f, 1.55f);

            if (seaStr < 0.04f && flashStr < 0.06f) return p;

            // Forward blast scouring reach in real metres (Iowa 406mm triple low broadside ~ 68 m -> 6.8 scene units).
            float fanM = Mathf.Clamp(56f * Mathf.Pow(dRatio, 0.84f) * Mathf.Pow(n, 0.18f) * (0.56f + 0.44f * fElev), 11f, 88f);
            float widthFactor = n >= 3 ? 0.76f : (n == 2 ? 0.68f : 0.58f);

            p.SeaStrength = seaStr;
            p.FlashStrength = flashStr;
            p.FanLength = fanM * 0.1f;
            p.FanWidth = p.FanLength * widthFactor;
            p.LifeSeconds = Mathf.Clamp(2.2f + 1.85f * Mathf.Pow(dRatio, 0.65f) + 0.16f * (n - 1), 2.1f, 4.5f);
            p.FlashSeconds = Mathf.Clamp(0.26f + 0.14f * Mathf.Pow(dRatio, 0.6f), 0.24f, 0.44f);
            p.Valid = true;
            return p;
        }

        internal static void Install(Harmony harmony)
        {
            if (installed || harmony == null) return;
            var post = new HarmonyMethod(typeof(GunBlast), nameof(AfterSpawnAmmo));
            var steam = AccessTools.Method(typeof(WeaponMount), "SpawnAmmo",
                new[] { typeof(int), typeof(int), typeof(bool), typeof(float) });
            var ext = AccessTools.Method(typeof(WeaponMount), "SpawnAmmos",
                new[] { typeof(int), typeof(int), typeof(bool), typeof(float), typeof(float) });
            if (steam != null) harmony.Patch(steam, postfix: post);
            if (ext != null) harmony.Patch(ext, postfix: post);
            installed = true;
        }

        internal static void Uninstall()
        {
            installed = false;
            Clear();
        }

        internal static void Clear()
        {
            activeGate = false;
            activeCount = 0;
            lastOceanTime = float.NaN;
            for (int i = 0; i < MaxBlasts; i++) Slots[i] = default(Slot);
            BlastMist.Clear();
            PushZeroGlobals();
        }

        internal static void Release()
        {
            Clear();
            BlastMist.Release();
        }

        static void PushZeroGlobals()
        {
            try { Shader.SetGlobalFloat("Wots_BlastCount", 0f); } catch { }
        }

        static void AfterSpawnAmmo(WeaponMount __instance, int __0, int __1, bool __2, ref IEnumerator __result)
        {
            if (!activeGate || __result == null || !__instance) return;
            if (__instance.ammoType != AmmoType.Shell) return;
            var md = __instance.mountData;
            if (md == null || md.calibre < MinCalibreMm) return;
            var u = __instance.parentUnit;
            if (!u || !u.unitSea) return;
            __result = WrapShot(__result, __instance, __0, __1, __2);
        }

        static int ReadTurretAmmo(WeaponMount mount, int index)
        {
            if (!mount) return 0;
            var rem = mount.ammoRemaining;
            if (rem == null) return 0;
            int rows = rem.GetLength(0), cols = rem.GetLength(1);
            if (rows <= 0 || cols <= 0) return 0;
            int row = mount.isLinked ? 0 : index;
            if (row < 0 || row >= rows) return 0;
            int total = 0;
            for (int c = 0; c < cols; c++) total += rem[row, c];
            return total;
        }

        static IEnumerator WrapShot(IEnumerator inner, WeaponMount mount, int index, int number, bool airTarget)
        {
            int before = ReadTurretAmmo(mount, index);
            while (true)
            {
                if (inner.MoveNext())
                {
                    yield return inner.Current;
                    before = ReadTurretAmmo(mount, index);
                }
                else
                {
                    int after = ReadTurretAmmo(mount, index);
                    if (after < before)
                    {
                        try { RecordLiveShot(mount, index, number, airTarget); } catch { }
                    }
                    yield break;
                }
            }
        }

        static void RecordLiveShot(WeaponMount mount, int index, int number, bool airTarget)
        {
            if (!activeGate || !mount || mount.ammoType != AmmoType.Shell) return;
            var md = mount.mountData;
            var unit = mount.parentUnit;
            var ocean = Ocean.Instance;
            if (md == null || !unit || !unit.unitSea || !ocean || ocean.OceanTime == null) return;
            var sea = unit.unitSea;
            if (sea.isDestroyed || sea.currentWaterLevel < -0.4f) return;

            Transform src = null;
            if (mount.elevateTransforms != null && index >= 0 && index < mount.elevateTransforms.Length)
                src = mount.elevateTransforms[index];
            if (!src && mount.baseTransforms != null && index >= 0 && index < mount.baseTransforms.Length)
                src = mount.baseTransforms[index];
            if (!src) return;

            Vector3 fwd = src.forward;
            if (!Finite(fwd.x + fwd.y + fwd.z) || fwd.sqrMagnitude < 1e-4f) return;
            fwd.Normalize();

            float zOff = Finite(mount.muzzleFlashZOffset) && mount.muzzleFlashZOffset > 0f
                ? mount.muzzleFlashZOffset
                : md.calibre * 0.0018f;
            Vector3 muzzle = src.position + fwd * zOff;
            if (!Finite(muzzle.x + muzzle.y + muzzle.z)) return;

            float elevDeg = Mathf.Asin(Mathf.Clamp(fwd.y, -0.95f, 0.99f)) * Mathf.Rad2Deg;
            if (airTarget && elevDeg < 28f) elevDeg = 28f;

            Vector2 dirXZ = new Vector2(fwd.x, fwd.z);
            if (dirXZ.sqrMagnitude < 1e-5f)
            {
                Vector3 bf = (mount.baseTransforms != null && index >= 0 && index < mount.baseTransforms.Length && mount.baseTransforms[index])
                    ? mount.baseTransforms[index].forward
                    : sea.transform.forward;
                dirXZ = new Vector2(bf.x, bf.z);
            }
            if (dirXZ.sqrMagnitude < 1e-5f) dirXZ = Vector2.right;
            else dirXZ.Normalize();

            Vector3 posOff = ocean.PositionOffset;
            float oceanLevel = ocean.level;
            float now = ocean.OceanTime.Now;
            if (!Finite(now) || !Finite(oceanLevel) || !Finite(posOff.x + posOff.z)) return;

            float hullHalfW = 0f, hullHalfL = 0f;
            if (sea.unitData != null && Finite(sea.unitData.width) && Finite(sea.unitData.length) &&
                sea.unitData.width > 0f && sea.unitData.length > 0f)
            {
                hullHalfW = 0.052f * sea.unitData.width + 0.08f;
                hullHalfL = 0.051f * sea.unitData.length + 0.08f;
            }
            Vector3 sf = sea.transform.forward;
            Vector2 hullFwd = new Vector2(sf.x, sf.z);
            hullFwd = hullFwd.sqrMagnitude > 1e-4f ? hullFwd.normalized : Vector2.up;
            Vector3 sp = sea.transform.position;

            var rig = ThirdPersonCamera.instance;
            Vector2 camSea = (rig && rig.thisCamera)
                ? new Vector2(rig.thisCamera.transform.position.x + posOff.x, rig.thisCamera.transform.position.z + posOff.z)
                : new Vector2(muzzle.x + posOff.x, muzzle.z + posOff.z);

            Vector2 windVel = ReadWindVelScene(ocean);

            RecordBlastInternal(
                now,
                muzzle.x + posOff.x, muzzle.z + posOff.z,
                Mathf.Max(0.18f, muzzle.y - oceanLevel),
                dirXZ.x, dirXZ.y,
                elevDeg, md.calibre,
                sp.x + posOff.x, sp.z + posOff.z,
                hullFwd.x, hullFwd.y, hullHalfW, hullHalfL,
                mount, sea, index,
                camSea, windVel, true);
        }

        internal static Vector2 ReadWindVelScene(Ocean ocean)
        {
            if (!ocean) return Vector2.zero;
            Vector3 w = ocean.WindDirVector;
            Vector2 dir = new Vector2(w.x, w.z);
            if (!Finite(dir.sqrMagnitude) || dir.sqrMagnitude < 1e-6f) dir = Vector2.right;
            else dir.Normalize();
            float speed = (ocean.Spectrum != null && Finite(ocean.Spectrum.windSpeed))
                ? Mathf.Clamp(ocean.Spectrum.windSpeed, 0f, 35f) * 0.085f
                : 0.35f;
            return dir * speed;
        }

        // Core deterministic registration & same-turret constructive merge (also exercised directly by unit tests).
        internal static int RecordBlastInternal(
            float now,
            float seaX, float seaZ, float muzzleHeightScene,
            float dirX, float dirZ, float elevDeg, int calibreMm,
            float hullX, float hullZ, float hullFwdX, float hullFwdZ, float hullHalfW, float hullHalfL,
            WeaponMount mount, UnitSea ship, int turretIndex,
            Vector2 camSea, Vector2 windVelScene, bool spawnMist)
        {
            // 1. Check for same-turret merge (multi-barrel twin/triple/quad volley).
            if (mount != null)
            {
                for (int i = 0; i < MaxBlasts; i++)
                {
                    if (!Slots[i].Active) continue;
                    if (ReferenceEquals(Slots[i].Mount, mount) && Slots[i].TurretIndex == turretIndex &&
                        now - Slots[i].LastBarrelTime >= -0.001f && now - Slots[i].LastBarrelTime <= MergeWindowSec)
                    {
                        int nextBarrels = Mathf.Min(6, Slots[i].Barrels + 1);
                        Profile merged = ComputeProfile(calibreMm, nextBarrels, muzzleHeightScene * 10f, elevDeg);
                        if (!merged.Valid) return i;
                        Slots[i].Barrels = nextBarrels;
                        Slots[i].LastBarrelTime = now;
                        Slots[i].SeaX = Mathf.Lerp(Slots[i].SeaX, seaX, 0.35f);
                        Slots[i].SeaZ = Mathf.Lerp(Slots[i].SeaZ, seaZ, 0.35f);
                        Slots[i].MuzzleHeight = muzzleHeightScene;
                        Slots[i].SeaStrength = merged.SeaStrength;
                        Slots[i].FlashStrength = merged.FlashStrength;
                        Slots[i].FanLength = merged.FanLength;
                        Slots[i].FanWidth = merged.FanWidth;
                        Slots[i].LifeSeconds = merged.LifeSeconds;
                        Slots[i].FlashSeconds = merged.FlashSeconds;
                        Slots[i].HullX = hullX; Slots[i].HullZ = hullZ;
                        Slots[i].HullFwdX = hullFwdX; Slots[i].HullFwdZ = hullFwdZ;
                        Slots[i].HullHalfW = hullHalfW; Slots[i].HullHalfL = hullHalfL;
                        if (spawnMist && merged.SeaStrength >= 0.32f)
                            BlastMist.EmitForBlast(seaX, seaZ, dirX, dirZ, merged.FanLength, merged.FanWidth,
                                merged.SeaStrength, windVelScene, hullX, hullZ, hullFwdX, hullFwdZ, hullHalfW, hullHalfL, true);
                        return i;
                    }
                }
            }

            Profile prof = ComputeProfile(calibreMm, 1, muzzleHeightScene * 10f, elevDeg);
            if (!prof.Valid) return -1;

            // 2. Find a free slot or evict the lowest-priority slot (farthest/weakest/oldest).
            int target = -1;
            float worstScore = float.PositiveInfinity;
            for (int i = 0; i < MaxBlasts; i++)
            {
                if (!Slots[i].Active || now - Slots[i].FireTime >= Slots[i].LifeSeconds)
                {
                    target = i;
                    break;
                }
                float age = Mathf.Max(0f, now - Slots[i].FireTime);
                float rem = Mathf.Clamp01(1f - age / Mathf.Max(0.5f, Slots[i].LifeSeconds));
                float dx = Slots[i].SeaX - camSea.x, dz = Slots[i].SeaZ - camSea.y;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                float score = (Slots[i].SeaStrength + 0.65f * Slots[i].FlashStrength) * rem / (1f + dist * 0.08f);
                if (score < worstScore) { worstScore = score; target = i; }
            }

            if (target < 0) return -1;
            float newDx = seaX - camSea.x, newDz = seaZ - camSea.y;
            float newScore = (prof.SeaStrength + 0.65f * prof.FlashStrength) / (1f + Mathf.Sqrt(newDx * newDx + newDz * newDz) * 0.08f);
            if (Slots[target].Active && now - Slots[target].FireTime < Slots[target].LifeSeconds && newScore < worstScore)
                return -1;

            Slots[target] = new Slot
            {
                Active = true,
                Mount = mount,
                Ship = ship,
                TurretIndex = turretIndex,
                Calibre = calibreMm,
                Barrels = 1,
                FireTime = now,
                LastBarrelTime = now,
                SeaX = seaX,
                SeaZ = seaZ,
                MuzzleHeight = muzzleHeightScene,
                DirX = dirX,
                DirZ = dirZ,
                ElevDeg = elevDeg,
                SeaStrength = prof.SeaStrength,
                FlashStrength = prof.FlashStrength,
                FanLength = prof.FanLength,
                FanWidth = prof.FanWidth,
                LifeSeconds = prof.LifeSeconds,
                FlashSeconds = prof.FlashSeconds,
                Seed = (++seedCounter * 0.61803399f) % 1f,
                HullX = hullX,
                HullZ = hullZ,
                HullFwdX = hullFwdX,
                HullFwdZ = hullFwdZ,
                HullHalfW = hullHalfW,
                HullHalfL = hullHalfL,
            };

            if (spawnMist && prof.SeaStrength >= 0.32f)
                BlastMist.EmitForBlast(seaX, seaZ, dirX, dirZ, prof.FanLength, prof.FanWidth,
                    prof.SeaStrength, windVelScene, hullX, hullZ, hullFwdX, hullFwdZ, hullHalfW, hullHalfL, false);

            return target;
        }

        internal static void Tick(
            Ocean ocean, Material top, Shader mistShader, Texture2D curlTex, Camera cam,
            bool blastEnabled, bool mistEnabled, bool impactEnabled, bool cold, bool night, float duskWeight,
            Vector3 sunDir, Color horizonTint)
        {
            Vector2 windVel = ReadWindVelScene(ocean);
            float windSpeedScene = windVel.magnitude;
            if (top) top.SetVector("Wots_BlastParams", new Vector4(blastEnabled ? 1f : 0f, windSpeedScene, impactEnabled ? 1f : 0f, 0f));

            if (!blastEnabled || !ocean || ocean.OceanTime == null || !top)
            {
                if (activeCount > 0 || activeGate || BlastMist.ActivePuffs > 0) Clear();
                return;
            }

            activeGate = true;
            float now = ocean.OceanTime.Now;
            if (!Finite(now)) { Clear(); return; }
            if (!float.IsNaN(lastOceanTime) && now < lastOceanTime - 0.01f)
            {
                // Time rewind / battle reset: wipe stale blasts cleanly.
                Clear();
                activeGate = true;
            }
            float dt = float.IsNaN(lastOceanTime) ? 0f : Mathf.Clamp(now - lastOceanTime, 0f, 0.1f);
            lastOceanTime = now;

            Vector3 posOff = ocean.PositionOffset;

            int count = PackGpuArrays(now, posOff);
            activeCount = count;

            Shader.SetGlobalFloat("Wots_BlastCount", count);
            if (count > 0)
            {
                Shader.SetGlobalVectorArray("Wots_BlastPos", GPos);
                Shader.SetGlobalVectorArray("Wots_BlastDir", GDir);
                Shader.SetGlobalVectorArray("Wots_BlastFlash", GFlash);
                Shader.SetGlobalVectorArray("Wots_BlastHullPos", GHullPos);
                Shader.SetGlobalVectorArray("Wots_BlastHullDim", GHullDim);
            }

            if (mistEnabled && mistShader && curlTex && cam)
            {
                BlastMist.StepAndDraw(dt, ocean, mistShader, curlTex, cam, windVel, cold, night, duskWeight, sunDir, horizonTint);
            }
            else if (BlastMist.ActivePuffs > 0)
            {
                BlastMist.Clear();
            }
        }

        internal static int PackGpuArrays(float now, Vector3 posOff)
        {
            int count = 0;
            for (int i = 0; i < MaxBlasts; i++)
            {
                if (!Slots[i].Active) continue;
                float age = now - Slots[i].FireTime;
                if (age < 0f || age >= Slots[i].LifeSeconds)
                {
                    Slots[i].Active = false;
                    Slots[i].Mount = null;
                    Slots[i].Ship = null;
                    continue;
                }

                // Refresh live hull position/heading while the firing ship sails forward.
                var ship = Slots[i].Ship;
                if (ship && ship.transform)
                {
                    Vector3 sp = ship.transform.position;
                    Vector3 sf = ship.transform.forward;
                    if (Finite(sp.x + sp.z + sf.x + sf.z))
                    {
                        Slots[i].HullX = sp.x + posOff.x;
                        Slots[i].HullZ = sp.z + posOff.z;
                        float fl = Mathf.Sqrt(sf.x * sf.x + sf.z * sf.z);
                        if (fl > 0.01f) { Slots[i].HullFwdX = sf.x / fl; Slots[i].HullFwdZ = sf.z / fl; }
                    }
                }

                // Compute smooth transient muzzle-flash intensity & color temperature decay.
                float flashAge = Mathf.Max(0f, now - Slots[i].LastBarrelTime);
                float flashInt = 0f, flashTemp = 0f;
                if (flashAge < Slots[i].FlashSeconds)
                {
                    float u = flashAge / Mathf.Max(0.05f, Slots[i].FlashSeconds);
                    float rise = Smoothstep(0f, 0.08f, u);
                    float tail = Mathf.Pow(1f - u, 2.2f);
                    flashInt = Slots[i].FlashStrength * rise * tail;
                    flashTemp = Mathf.Clamp01(Mathf.Pow(1f - u, 1.35f));
                }

                GPos[count] = new Vector4(Slots[i].SeaX, Slots[i].SeaZ, Slots[i].MuzzleHeight, age);
                GDir[count] = new Vector4(Slots[i].DirX, Slots[i].DirZ, Slots[i].SeaStrength, Slots[i].FanLength);
                GFlash[count] = new Vector4(flashInt, flashTemp, Slots[i].LifeSeconds, Slots[i].Seed);
                GHullPos[count] = new Vector4(Slots[i].HullX, Slots[i].HullZ, Slots[i].HullFwdX, Slots[i].HullFwdZ);
                GHullDim[count] = new Vector4(Slots[i].HullHalfW, Slots[i].HullHalfL, Slots[i].FanWidth, Slots[i].Barrels);
                count++;
            }
            return count;
        }
    }
}
