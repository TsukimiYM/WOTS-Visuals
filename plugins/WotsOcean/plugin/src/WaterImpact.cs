using System;
using System.Collections.Generic;
using Ceto;
using HarmonyLib;
using UnityEngine;

namespace WotsOcean
{
    internal static class WaterImpact
    {
        internal const int MaxImpacts = 32;
        const int MaxTrackedEmitters = 96;

        internal struct Profile
        {
            public float BaseRadiusScene;
            public float Strength;
            public float LifeSeconds;
            public float FlashStrength;
            public float FlashSeconds;
            public float PriorityBias;
            public bool IsDepthCharge;
            public bool Valid;
        }

        struct Slot
        {
            public bool Active;
            public float HitTime;
            public float SeaX, SeaZ;
            public float BaseRadiusScene;
            public float Strength;
            public float LifeSeconds;
            public float FlashStrength;
            public float FlashSeconds;
            public float PriorityBias;
            public float InDirX, InDirZ, Obliqueness;
            public float TypeKind;
            public float Seed;
        }

        struct TrackedEmitter
        {
            public AddWaveOverlayBase Emitter;
            public float ExpireTime;
        }

        static readonly Slot[] Slots = new Slot[MaxImpacts];
        static readonly Vector4[] GPos = new Vector4[MaxImpacts];
        static readonly Vector4[] GData = new Vector4[MaxImpacts];
        static readonly Vector4[] GDir = new Vector4[MaxImpacts];
        static readonly List<TrackedEmitter> TrackedEmitters = new List<TrackedEmitter>(32);

        static bool installed;
        static bool activeGate;
        static float lastOceanTime = float.NaN;
        static int seedCounter;
        static int activeCount;

        // Re-entrancy guarded water-hit capture state (main thread only).
        static int waterHitDepth;
        static Ammunition waterHitAmmo;
        static bool captureSplashEmitters;

        internal static int ActiveCount { get { return activeCount; } }
        internal static bool SuppressNativeSplashOverlays { get { return activeGate && TrackedEmitters.Count > 0; } }

        static bool Finite(float x) { return !float.IsNaN(x) && !float.IsInfinity(x); }

        static float Smoothstep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // Documentary-realism scaling across Steam & Two Oceans editions using only shared fields
        // (ammoType, shellType, damageAmount, maxRadius, splash prefab name) — zero torpedo intrusion.
        internal static Profile ComputeProfile(
            AmmoType ammoType, ShellType shellType, float damageAmount, float maxRadius,
            string fxName, float depthBelowSurfaceM, bool depthChargeDetonation)
        {
            Profile p = default(Profile);
            // Strictly never touch torpedoes or aerial torpedoes.
            if (ammoType == AmmoType.Torpedo || ammoType == AmmoType.Aerial_Torpedo) return p;

            float dmg = Finite(damageAmount) ? Mathf.Max(0f, damageAmount) : 0f;
            float rad = Finite(maxRadius) ? Mathf.Max(0f, maxRadius) : 0f;

            if (depthChargeDetonation)
            {
                float dM = Finite(depthBelowSurfaceM) ? Mathf.Clamp(depthBelowSurfaceM, 0f, 180f) : 25f;
                float depthAtten = 1f / (1f + Mathf.Pow(dM / 45f, 1.40f));
                p.BaseRadiusScene = Mathf.Clamp(1.38f + 0.011f * dM, 1.38f, 2.35f);
                p.Strength = Mathf.Clamp(1.18f * depthAtten, 0.30f, 1.22f);
                p.LifeSeconds = Mathf.Clamp(15f + 11f * depthAtten, 14f, 26f);
                p.FlashStrength = dM < 18f ? 0.42f * (1f - dM / 18f) : 0f;
                p.FlashSeconds = 0.16f;
                p.PriorityBias = 1.55f;
                p.IsDepthCharge = true;
                p.Valid = true;
                return p;
            }

            if (ammoType == AmmoType.Depth_Charge || ammoType == AmmoType.Aerial_Depth_Charge)
            {
                // Small surface entry splash when a depth charge drops into the sea.
                p.BaseRadiusScene = 0.48f;
                p.Strength = 0.48f;
                p.LifeSeconds = 5.5f;
                p.FlashStrength = 0f;
                p.FlashSeconds = 0f;
                p.PriorityBias = 0.55f;
                p.Valid = true;
                return p;
            }

            if (ammoType == AmmoType.Bomb)
            {
                float tier = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(30f, dmg) / 230f), 0.58f, 1.35f);
                if (rad > 0.6f) tier = Mathf.Max(tier, Mathf.Clamp(rad * 0.55f, 0.60f, 1.28f));
                p.BaseRadiusScene = Mathf.Clamp(1.38f * tier, 0.88f, 2.15f);
                p.Strength = Mathf.Clamp(0.96f * tier, 0.65f, 1.32f);
                p.LifeSeconds = Mathf.Clamp(12f + 10f * tier, 12f, 25f);
                p.FlashStrength = Mathf.Clamp(0.62f * tier, 0.35f, 1.02f);
                p.FlashSeconds = 0.16f;
                p.PriorityBias = 1.45f;
                p.Valid = true;
                return p;
            }

            if (ammoType == AmmoType.Rocket)
            {
                p.BaseRadiusScene = 0.66f;
                p.Strength = 0.66f;
                p.LifeSeconds = 8.5f;
                p.FlashStrength = 0.30f;
                p.FlashSeconds = 0.11f;
                p.PriorityBias = 0.72f;
                p.Valid = true;
                return p;
            }

            if (ammoType == AmmoType.Air_Gun || ammoType == AmmoType.Air_Turret)
            {
                p.BaseRadiusScene = 0.25f;
                p.Strength = 0.26f;
                p.LifeSeconds = 2.6f;
                p.FlashStrength = 0f;
                p.FlashSeconds = 0f;
                p.PriorityBias = 0.14f;
                p.Valid = true;
                return p;
            }

            // Naval Shell (AmmoType.Shell): combines edition-calibrated splash tier name with continuous damage scaling.
            float dmgNorm = Mathf.Clamp01(Mathf.Pow(dmg / 245f, 0.56f));
            float sTier = dmgNorm;
            if (!string.IsNullOrEmpty(fxName))
            {
                if (fxName.IndexOf("large", StringComparison.OrdinalIgnoreCase) >= 0)
                    sTier = Mathf.Max(dmgNorm, 0.86f);
                else if (fxName.IndexOf("medium", StringComparison.OrdinalIgnoreCase) >= 0)
                    sTier = Mathf.Clamp(Mathf.Lerp(0.56f, 0.78f, dmgNorm), 0.54f, 0.80f);
                else if (fxName.IndexOf("small", StringComparison.OrdinalIgnoreCase) >= 0)
                    sTier = Mathf.Clamp(Mathf.Lerp(0.32f, 0.50f, dmgNorm), 0.30f, 0.52f);
                else if (fxName.IndexOf("tiny", StringComparison.OrdinalIgnoreCase) >= 0)
                    sTier = Mathf.Clamp(Mathf.Lerp(0.16f, 0.28f, dmgNorm), 0.14f, 0.30f);
                else if (fxName.IndexOf("micro", StringComparison.OrdinalIgnoreCase) >= 0)
                    sTier = 0.08f;
            }
            if (dmg >= 290f) sTier = Mathf.Clamp(1.0f + (dmg - 290f) / 600f, 1.0f, 1.18f);

            p.BaseRadiusScene = Mathf.Clamp(0.24f + 1.52f * Mathf.Pow(Mathf.Max(0.04f, sTier), 0.86f), 0.25f, 1.98f);
            p.Strength = Mathf.Clamp(0.26f + 0.96f * Mathf.Pow(Mathf.Max(0.04f, sTier), 0.72f), 0.26f, 1.28f);
            p.LifeSeconds = Mathf.Clamp(3.0f + 20.5f * Mathf.Pow(Mathf.Max(0.04f, sTier), 0.92f), 2.8f, 25.5f);
            p.PriorityBias = Mathf.Lerp(0.16f, 1.40f, Mathf.Clamp01(sTier));
            // Brief surface detonation reflection ONLY for medium/heavy HE shells; AP plunges cleanly without fake fire.
            if (shellType == ShellType.HE && sTier >= 0.44f)
            {
                p.FlashStrength = Mathf.Clamp(Mathf.Lerp(0.26f, 0.68f, (sTier - 0.44f) / 0.56f), 0.22f, 0.76f);
                p.FlashSeconds = Mathf.Lerp(0.10f, 0.15f, Mathf.Clamp01(sTier));
            }
            p.Valid = true;
            return p;
        }

        internal static void Install(Harmony harmony)
        {
            if (installed || harmony == null) return;
            var checkWater = AccessTools.Method(typeof(Ammunition), "CheckWaterHit", Type.EmptyTypes);
            var explode = AccessTools.Method(typeof(Ammunition), "ExplodeAmmunition",
                new[] { typeof(GameObject), typeof(bool), typeof(bool), typeof(Unit) });
            var sinkFixed = AccessTools.Method(typeof(AmmunitionMoveSink), "FixedUpdate", Type.EmptyTypes);
            var createPooled = AccessTools.Method(typeof(ObjectPoolManager), "CreatePooled",
                new[] { typeof(GameObject), typeof(Vector3), typeof(Quaternion) });

            if (checkWater != null)
                harmony.Patch(checkWater,
                    prefix: new HarmonyMethod(typeof(WaterImpact), nameof(BeforeCheckWaterHit)),
                    finalizer: new HarmonyMethod(typeof(WaterImpact), nameof(AfterCheckWaterHit)));
            if (explode != null)
                harmony.Patch(explode,
                    prefix: new HarmonyMethod(typeof(WaterImpact), nameof(BeforeExplodeAmmunition)),
                    finalizer: new HarmonyMethod(typeof(WaterImpact), nameof(AfterExplodeAmmunition)));
            if (sinkFixed != null)
                harmony.Patch(sinkFixed,
                    prefix: new HarmonyMethod(typeof(WaterImpact), nameof(BeforeSinkFixedUpdate)),
                    finalizer: new HarmonyMethod(typeof(WaterImpact), nameof(AfterSinkFixedUpdate)));
            if (createPooled != null)
                harmony.Patch(createPooled,
                    postfix: new HarmonyMethod(typeof(WaterImpact), nameof(AfterCreatePooled)));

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
            waterHitDepth = 0;
            waterHitAmmo = null;
            captureSplashEmitters = false;
            lastOceanTime = float.NaN;
            for (int i = 0; i < MaxImpacts; i++) Slots[i] = default(Slot);
            TrackedEmitters.Clear();
            PushZeroGlobals();
        }

        internal static void Release()
        {
            Clear();
        }

        static void PushZeroGlobals()
        {
            try { Shader.SetGlobalFloat("Wots_ImpactCount", 0f); } catch { }
        }

        static void BeforeCheckWaterHit(Ammunition __instance)
        {
            if (!activeGate || !__instance) return;
            if (__instance.ammoType == AmmoType.Torpedo || __instance.ammoType == AmmoType.Aerial_Torpedo) return;
            waterHitDepth++;
            waterHitAmmo = __instance;
            if (__instance.ammoType == AmmoType.Depth_Charge || __instance.ammoType == AmmoType.Aerial_Depth_Charge)
            {
                captureSplashEmitters = true;
                try { RecordLiveImpact(__instance, null, 0f, false); } catch { }
            }
        }

        static Exception AfterCheckWaterHit(Exception __exception)
        {
            if (waterHitDepth > 0) waterHitDepth--;
            if (waterHitDepth == 0)
            {
                waterHitAmmo = null;
                captureSplashEmitters = false;
            }
            return __exception;
        }

        static void BeforeExplodeAmmunition(Ammunition __instance, GameObject __0, bool __2, Unit __3)
        {
            if (!activeGate || !__instance || waterHitDepth <= 0 || !ReferenceEquals(__instance, waterHitAmmo)) return;
            if (__2 || __3 != null) return; // direct hit on unit/terrain, never water splash
            if (__instance.ammoType == AmmoType.Torpedo || __instance.ammoType == AmmoType.Aerial_Torpedo) return;
            captureSplashEmitters = true;
            try { RecordLiveImpact(__instance, __0 ? __0.name : null, 0f, false); } catch { }
        }

        static Exception AfterExplodeAmmunition(Exception __exception)
        {
            captureSplashEmitters = false;
            return __exception;
        }

        static void BeforeSinkFixedUpdate(AmmunitionMoveSink __instance, out bool __state)
        {
            __state = false;
            if (!activeGate || !__instance || !__instance.enabled) return;
            var tr = __instance.transform;
            if (!tr) return;
            Vector3 pos = tr.position;
            if (!Finite(pos.y) || pos.y > __instance.explodeDepth) return;
            var ammo = __instance.parentAmmunition;
            if (!ammo || ammo.ammoType == AmmoType.Torpedo || ammo.ammoType == AmmoType.Aerial_Torpedo) return;
            var ocean = Ocean.Instance;
            float depthM = ocean && Finite(ocean.level) ? Mathf.Max(0f, (ocean.level - pos.y) * 10f) : 25f;
            captureSplashEmitters = true;
            __state = true;
            try { RecordLiveImpact(ammo, "depthChargeSurface", depthM, true); } catch { }
        }

        static Exception AfterSinkFixedUpdate(Exception __exception, bool __state)
        {
            if (__state) captureSplashEmitters = false;
            return __exception;
        }

        static void AfterCreatePooled(GameObject __result)
        {
            if (!captureSplashEmitters || !__result) return;
            try
            {
                TrackSplashObject(__result);
            }
            catch { }
        }

        // Non-destructive tracking: records only Ceto.AddWaveOverlayBase references on vanilla splash objects
        // so WakeRenderer.BeforeBlit can skip flat Ceto foam decals while leaving 3D particles 100% intact.
        internal static void TrackSplashObject(GameObject go)
        {
            if (!go) return;
            var ocean = Ocean.Instance;
            float now = (ocean && ocean.OceanTime != null && Finite(ocean.OceanTime.Now)) ? ocean.OceanTime.Now : lastOceanTime;
            if (!Finite(now)) now = 0f;
            var emitters = go.GetComponentsInChildren<AddWaveOverlayBase>(true);
            if (emitters == null || emitters.Length == 0) return;
            for (int i = 0; i < emitters.Length; i++)
            {
                var em = emitters[i];
                if (!em) continue;
                bool exists = false;
                for (int k = 0; k < TrackedEmitters.Count; k++)
                {
                    if (ReferenceEquals(TrackedEmitters[k].Emitter, em))
                    {
                        TrackedEmitters[k] = new TrackedEmitter { Emitter = em, ExpireTime = now + 30f };
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                {
                    if (TrackedEmitters.Count >= MaxTrackedEmitters) TrackedEmitters.RemoveAt(0);
                    TrackedEmitters.Add(new TrackedEmitter { Emitter = em, ExpireTime = now + 30f });
                }
            }
        }

        internal static void CollectMutedImpactCorners(HashSet<Vector4[]> dst, HashSet<WaveOverlay> shipRegistered)
        {
            if (!activeGate || TrackedEmitters.Count == 0 || dst == null) return;
            for (int i = TrackedEmitters.Count - 1; i >= 0; i--)
            {
                var em = TrackedEmitters[i].Emitter;
                if (!em) { TrackedEmitters.RemoveAt(i); continue; }
                var overlays = em.Overlays;
                if (overlays == null) continue;
                foreach (var node in overlays)
                {
                    if (node == null || node.Hide || node.Kill) continue;
                    if (shipRegistered != null && shipRegistered.Contains(node)) continue;
                    var corners = node.Corners;
                    if (corners != null) dst.Add(corners);
                }
            }
        }

        static void RecordLiveImpact(Ammunition ammo, string fxName, float depthBelowSurfaceM, bool depthChargeDetonation)
        {
            if (!activeGate || !ammo) return;
            var ocean = Ocean.Instance;
            if (!ocean || ocean.OceanTime == null) return;
            var tr = ammo.transform;
            if (!tr) return;

            Vector3 pos = tr.position;
            Vector3 posOff = ocean.PositionOffset;
            float now = ocean.OceanTime.Now;
            if (!Finite(now) || !Finite(pos.x + pos.z + posOff.x + posOff.z)) return;

            // Compute incoming horizontal shell direction & obliqueness from lastPos -> pos.
            Vector3 delta = pos - ammo.lastPos;
            Vector2 inDir = Vector2.right;
            float oblique = 0f;
            if (!depthChargeDetonation && Finite(delta.x + delta.y + delta.z))
            {
                float horiz = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);
                float vert = Mathf.Abs(delta.y);
                if (horiz > 1e-4f)
                {
                    inDir = new Vector2(delta.x / horiz, delta.z / horiz);
                    // Flat grazing trajectories (horiz >> vert) yield noticeable forward splash skew;
                    // steep plunging bombs/shells (vert >> horiz) stay circular.
                    oblique = Mathf.Clamp01(horiz / Mathf.Max(0.01f, horiz + vert * 1.35f));
                }
            }

            var rig = ThirdPersonCamera.instance;
            Vector2 camSea = (rig && rig.thisCamera)
                ? new Vector2(rig.thisCamera.transform.position.x + posOff.x, rig.thisCamera.transform.position.z + posOff.z)
                : new Vector2(pos.x + posOff.x, pos.z + posOff.z);

            RecordImpactInternal(
                now,
                pos.x + posOff.x, pos.z + posOff.z,
                inDir.x, inDir.y, oblique,
                ammo.ammoType, ammo.shellType, ammo.damageAmount, ammo.maxRadius,
                fxName, depthBelowSurfaceM, depthChargeDetonation,
                camSea);
        }

        // Core deterministic impact registration & priority eviction (exercised directly by unit tests).
        internal static int RecordImpactInternal(
            float now,
            float seaX, float seaZ,
            float inDirX, float inDirZ, float obliqueness,
            AmmoType ammoType, ShellType shellType, float damageAmount, float maxRadius,
            string fxName, float depthBelowSurfaceM, bool depthChargeDetonation,
            Vector2 camSea)
        {
            Profile prof = ComputeProfile(ammoType, shellType, damageAmount, maxRadius, fxName, depthBelowSurfaceM, depthChargeDetonation);
            if (!prof.Valid) return -1;

            int target = -1;
            float worstScore = float.PositiveInfinity;
            for (int i = 0; i < MaxImpacts; i++)
            {
                if (!Slots[i].Active || now - Slots[i].HitTime >= Slots[i].LifeSeconds)
                {
                    target = i;
                    break;
                }
                float age = Mathf.Max(0f, now - Slots[i].HitTime);
                float rem = Mathf.Clamp01(1f - age / Mathf.Max(0.5f, Slots[i].LifeSeconds));
                float dx = Slots[i].SeaX - camSea.x, dz = Slots[i].SeaZ - camSea.y;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                float score = Slots[i].PriorityBias * (0.35f + Slots[i].Strength) * (0.25f + 0.75f * rem) / (1f + dist * 0.04f);
                if (score < worstScore) { worstScore = score; target = i; }
            }

            if (target < 0) return -1;
            float nDx = seaX - camSea.x, nDz = seaZ - camSea.y;
            float newScore = prof.PriorityBias * (0.35f + prof.Strength) / (1f + Mathf.Sqrt(nDx * nDx + nDz * nDz) * 0.04f);
            if (Slots[target].Active && now - Slots[target].HitTime < Slots[target].LifeSeconds && newScore < worstScore)
                return -1;

            float dLen = Mathf.Sqrt(inDirX * inDirX + inDirZ * inDirZ);
            float dxN = dLen > 1e-4f ? inDirX / dLen : 1f;
            float dzN = dLen > 1e-4f ? inDirZ / dLen : 0f;

            Slots[target] = new Slot
            {
                Active = true,
                HitTime = now,
                SeaX = seaX,
                SeaZ = seaZ,
                BaseRadiusScene = prof.BaseRadiusScene,
                Strength = prof.Strength,
                LifeSeconds = prof.LifeSeconds,
                FlashStrength = prof.FlashStrength,
                FlashSeconds = prof.FlashSeconds,
                PriorityBias = prof.PriorityBias,
                InDirX = dxN,
                InDirZ = dzN,
                Obliqueness = Mathf.Clamp01(obliqueness),
                TypeKind = prof.IsDepthCharge ? 1f : 0f,
                Seed = (++seedCounter * 0.61803399f) % 1f
            };
            return target;
        }

        internal static void Tick(Ocean ocean, bool impactEnabled)
        {
            if (!impactEnabled || !ocean || ocean.OceanTime == null)
            {
                if (activeCount > 0 || activeGate || TrackedEmitters.Count > 0) Clear();
                return;
            }

            activeGate = true;
            float now = ocean.OceanTime.Now;
            if (!Finite(now)) { Clear(); return; }
            if (!float.IsNaN(lastOceanTime) && now < lastOceanTime - 0.01f)
            {
                Clear();
                activeGate = true;
            }
            lastOceanTime = now;

            // Prune expired or destroyed splash decal emitters.
            for (int i = TrackedEmitters.Count - 1; i >= 0; i--)
            {
                if (!TrackedEmitters[i].Emitter || now >= TrackedEmitters[i].ExpireTime)
                    TrackedEmitters.RemoveAt(i);
            }

            int count = PackGpuArrays(now);
            activeCount = count;

            Shader.SetGlobalFloat("Wots_ImpactCount", count);
            if (count > 0)
            {
                Shader.SetGlobalVectorArray("Wots_ImpactPos", GPos);
                Shader.SetGlobalVectorArray("Wots_ImpactData", GData);
                Shader.SetGlobalVectorArray("Wots_ImpactDir", GDir);
            }
        }

        internal static int PackGpuArrays(float now)
        {
            int count = 0;
            for (int i = 0; i < MaxImpacts; i++)
            {
                if (!Slots[i].Active) continue;
                float age = now - Slots[i].HitTime;
                if (age < 0f || age >= Slots[i].LifeSeconds)
                {
                    Slots[i].Active = false;
                    continue;
                }

                float flashInt = 0f;
                if (Slots[i].FlashStrength > 0.001f && age < Slots[i].FlashSeconds)
                {
                    float u = age / Mathf.Max(0.04f, Slots[i].FlashSeconds);
                    flashInt = Slots[i].FlashStrength * Smoothstep(0f, 0.12f, u) * Mathf.Pow(1f - u, 2.0f);
                }

                GPos[count] = new Vector4(Slots[i].SeaX, Slots[i].SeaZ, Slots[i].BaseRadiusScene, age);
                GData[count] = new Vector4(Slots[i].Strength, Slots[i].LifeSeconds, flashInt, Slots[i].Seed);
                GDir[count] = new Vector4(Slots[i].InDirX, Slots[i].InDirZ, Slots[i].Obliqueness, Slots[i].TypeKind);
                count++;
            }
            return count;
        }
    }
}
