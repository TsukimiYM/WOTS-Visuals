using System;
using System.Collections.Generic;
using Ceto;
using UnityEngine;

namespace WotsOcean
{
    // Thin, physically-lit, wind-advected sea-skimming spray mist lifted by naval muzzle blast.
    // Zero per-frame GC allocations, single Graphics.DrawMesh call when active, zero draw calls idle.
    internal static class BlastMist
    {
        internal const int PuffsPerMesh = 192;

        struct Puff
        {
            public bool Active;
            public float SeaX, SeaZ, Y;
            public float VelX, VelZ, VelY;
            public float Age, Life;
            public float StartSize, EndSize;
            public float PeakAlpha, Seed, Scroll;
        }

        static Puff[] Puffs = new Puff[PuffsPerMesh];
        static readonly Vector3[] Verts = new Vector3[PuffsPerMesh * 4];
        static readonly List<Vector4> Uvs = new List<Vector4>(PuffsPerMesh * 4);
        static readonly Color[] Colors = new Color[PuffsPerMesh * 4];
        static readonly int[] Tris = new int[PuffsPerMesh * 6];
        static bool trisBuilt;

        static readonly List<Mesh> meshes=new List<Mesh>();
        static Material material;
        static Shader cachedShader;
        static Texture2D cachedCurl;
        static int activePuffs;
        static uint rngState = 0x51A7F3C9u;

        internal static int ActivePuffs { get { return activePuffs; } }

        static float Next01()
        {
            uint x = rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rngState = x;
            return (x & 0x00FFFFFFu) * (1f / 16777216f);
        }

        static bool OutsideHull(float seaX, float seaZ, float hx, float hz, float fx, float fz, float halfW, float halfL)
        {
            if (halfW <= 0.01f || halfL <= 0.01f) return true;
            float rx = seaX - hx, rz = seaZ - hz;
            float along = Mathf.Abs(rx * fx + rz * fz);
            float side = Mathf.Abs(rx * fz - rz * fx);
            float u = side / halfW;
            float v = along / halfL;
            return (u * u * u + v * v * v) >= 1.25f;
        }

        internal static void EmitForBlast(
            float originX, float originZ,
            float dirX, float dirZ,
            float fanLength, float fanWidth, float seaStrength,
            Vector2 windVelScene,
            float hullX, float hullZ, float hullFwdX, float hullFwdZ, float hullHalfW, float hullHalfL,
            bool mergeTopup)
        {
            if (seaStrength < 0.32f) return;
            float sideX = -dirZ, sideZ = dirX;
            int count = mergeTopup
                ? Mathf.Clamp(Mathf.RoundToInt(2f + 2.5f * seaStrength), 2, 5)
                : Mathf.Clamp(Mathf.RoundToInt(4f + 7.5f * seaStrength), 4, 13);

            for (int n = 0; n < count; n++)
            {
                // Spread wisps across forward blast fan (0.20..0.82 * fanLength, +/- 48 deg) — thin gossamer sea-skimming sheet.
                float fFrac = 0.20f + 0.62f * Next01();
                float angle = (Next01() * 2f - 1f) * 0.84f;
                float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
                float rayX = dirX * ca + sideX * sa;
                float rayZ = dirZ * ca + sideZ * sa;
                float dist = fFrac * fanLength;
                float sx = originX + rayX * dist + sideX * ((Next01() - 0.5f) * fanWidth * 0.38f);
                float sz = originZ + rayZ * dist + sideZ * ((Next01() - 0.5f) * fanWidth * 0.38f);

                if (!OutsideHull(sx, sz, hullX, hullZ, hullFwdX, hullFwdZ, hullHalfW, hullHalfL))
                    continue;

                int slot = AllocateSlot();
                if (slot < 0) break;

                // Brief radial blast shear speed (10..26 m/s -> 1.0..2.6 scene units/s) decaying via drag to ambient wind.
                float kick = (1.05f + 1.45f * Next01()) * Mathf.Lerp(0.55f, 1.15f, Mathf.Clamp01(seaStrength));
                float startSz = Mathf.Clamp((0.28f + 0.24f * Next01()) * fanLength, 0.45f, 2.45f);
                // Keep mist strictly gossamer-thin and documentary-subtle (peak alpha 0.075..0.155).
                float peakA = Mathf.Clamp((0.075f + 0.062f * seaStrength) * (0.78f + 0.32f * Next01()), 0.065f, 0.16f);

                Puffs[slot] = new Puff
                {
                    Active = true,
                    SeaX = sx,
                    SeaZ = sz,
                    Y = 0.04f + 0.09f * Next01(), // 0.4..1.3 m above ocean surface
                    VelX = windVelScene.x + rayX * kick,
                    VelZ = windVelScene.y + rayZ * kick,
                    VelY = (0.06f + 0.11f * Next01()) * Mathf.Lerp(0.6f, 1.05f, Mathf.Clamp01(seaStrength)),
                    Age = 0f,
                    Life = Mathf.Clamp(1.05f + 0.90f * seaStrength + 0.45f * Next01(), 0.95f, 2.45f),
                    StartSize = startSz,
                    EndSize = startSz * (1.95f + 0.60f * Next01()),
                    PeakAlpha = peakA,
                    Seed = Next01(),
                    Scroll = 0f
                };
            }
        }

        static int AllocateSlot()
        {
            int i=0;
            while(i<Puffs.Length&&Puffs[i].Active)i++;
            Expand.Ensure(ref Puffs,checked(i+1));
            return i;
        }

        internal static void Clear()
        {
            activePuffs = 0;
            for (int i = 0; i < Puffs.Length; i++) Puffs[i].Active = false;
        }

        internal static void Release()
        {
            Clear();
            foreach(var m in meshes)if(m){try{UnityEngine.Object.Destroy(m);}catch{}}meshes.Clear();
            if (material) { try { UnityEngine.Object.Destroy(material); } catch { } material = null; }
            cachedShader = null;
            cachedCurl = null;
        }

        internal static void Step(float dt, Vector2 windVelScene)
        {
            int alive = 0;
            // Aerodynamic drag pulls radial blast spray smoothly into ambient wind drift.
            float drag = dt > 0f ? Mathf.Exp(-2.35f * dt) : 1f;
            float windMag = windVelScene.magnitude;

            for (int i = 0; i < Puffs.Length; i++)
            {
                if (!Puffs[i].Active) continue;
                Puffs[i].Age += dt;
                if (Puffs[i].Age >= Puffs[i].Life)
                {
                    Puffs[i].Active = false;
                    continue;
                }
                if (dt > 0f)
                {
                    Puffs[i].VelX = windVelScene.x + (Puffs[i].VelX - windVelScene.x) * drag;
                    Puffs[i].VelZ = windVelScene.y + (Puffs[i].VelZ - windVelScene.y) * drag;
                    // Gentle gravity settling keeps mist hugging the sea surface (<= ~4-5 m).
                    Puffs[i].VelY = Mathf.Max(-0.18f, Puffs[i].VelY - 0.24f * dt);
                    Puffs[i].SeaX += Puffs[i].VelX * dt;
                    Puffs[i].SeaZ += Puffs[i].VelZ * dt;
                    Puffs[i].Y = Mathf.Clamp(Puffs[i].Y + Puffs[i].VelY * dt, 0.01f, 0.55f);
                    Puffs[i].Scroll += (0.28f + 0.35f * windMag) * dt;
                }
                alive++;
            }
            activePuffs = alive;
        }

        static void EnsureResources(Shader mistShader, Texture2D curlTex)
        {
            if (!trisBuilt)
            {
                Uvs.Clear();
                for (int i = 0; i < PuffsPerMesh * 4; i++) Uvs.Add(Vector4.zero);
                for (int i = 0; i < PuffsPerMesh; i++)
                {
                    int v = i * 4, t = i * 6;
                    Tris[t + 0] = v + 0; Tris[t + 1] = v + 1; Tris[t + 2] = v + 2;
                    Tris[t + 3] = v + 0; Tris[t + 4] = v + 2; Tris[t + 5] = v + 3;
                }
                trisBuilt = true;
            }
            if (!material || cachedShader != mistShader || cachedCurl != curlTex)
            {
                if (material) { try { UnityEngine.Object.Destroy(material); } catch { } }
                material = new Material(mistShader) { hideFlags = HideFlags.HideAndDontSave };
                material.SetTexture("Wots_WakeCurl", curlTex);
                cachedShader = mistShader;
                cachedCurl = curlTex;
            }
        }

        internal static void StepAndDraw(
            float dt, Ocean ocean, Shader mistShader, Texture2D curlTex, Camera cam,
            Vector2 windVelScene, bool cold, bool night, float duskWeight,
            Vector3 sunDir, Color horizonTint)
        {
            Step(dt, windVelScene);
            if (activePuffs <= 0) return;

            EnsureResources(mistShader, curlTex);

            // Push unified physical sun/ambient lighting globals matching Optics.cginc exactly.
            var env = EnvironmentManager.instance;
            var light = env ? env.primaryLight : null;
            Color sunGamma = (light && light.isActiveAndEnabled)
                ? light.color * Mathf.Max(0f, light.intensity)
                : Color.black;
            Color ambGamma = RenderSettings.ambientLight;
            // Neutralize Night_Clear.txt purple equator tint identically to Optics.cginc:83.
            float ambR = night ? Mathf.Min(ambGamma.r, ambGamma.g * 0.96f) : ambGamma.r;

            Vector4 sunLin = new Vector4(
                sunGamma.r * sunGamma.r, sunGamma.g * sunGamma.g, sunGamma.b * sunGamma.b, night ? 1f : 0f);
            Vector4 ambLin = new Vector4(
                ambR * ambR, ambGamma.g * ambGamma.g, ambGamma.b * ambGamma.b, cold ? 1f : 0f);
            Vector4 horLin = new Vector4(
                horizonTint.r * horizonTint.r, horizonTint.g * horizonTint.g, horizonTint.b * horizonTint.b, 1f);

            Shader.SetGlobalVector("Wots_MistSunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, duskWeight));
            Shader.SetGlobalVector("Wots_MistSunColor", sunLin);
            Shader.SetGlobalVector("Wots_MistAmbColor", ambLin);
            Shader.SetGlobalVector("Wots_MistHorizon", horLin);

            Vector3 posOff = ocean.PositionOffset;
            float oceanY = ocean.level;
            Vector3 camPos = cam.transform.position;
            Vector3 camRight = cam.transform.right;
            Vector3 camUp = cam.transform.up;
            Vector3 flatRight = new Vector3(camRight.x, 0f, camRight.z);
            flatRight = flatRight.sqrMagnitude > 1e-4f ? flatRight.normalized : Vector3.right;
            // Smoothly tilt quads toward camera-up at high aerial pitch so top-down views stay wispy & readable.
            float camPitch = Mathf.Clamp01((camPos.y - oceanY - 4f) / 36f);
            Vector3 upAxis = Vector3.Lerp(Vector3.up, camUp, 0.25f + 0.65f * camPitch).normalized;

            int written = 0,batch=0;
            for (int i = 0; i < Puffs.Length; i++)
            {
                if (!Puffs[i].Active) continue;
                float uAge = Mathf.Clamp01(Puffs[i].Age / Mathf.Max(0.1f, Puffs[i].Life));
                float sz = Mathf.Lerp(Puffs[i].StartSize, Puffs[i].EndSize, Mathf.Sqrt(uAge));
                float hw = sz * 1.42f;
                float hh = sz * Mathf.Lerp(0.32f, 0.82f, camPitch);
                float alphaScaled = Puffs[i].PeakAlpha * Mathf.Lerp(1f, 0.34f, camPitch);

                Vector3 center = new Vector3(
                    Puffs[i].SeaX - posOff.x,
                    oceanY + Puffs[i].Y + hh * 0.30f * (1f - camPitch),
                    Puffs[i].SeaZ - posOff.z);

                Vector3 rx = flatRight * hw;
                Vector3 uy = upAxis * hh;
                int v = written * 4;
                Vector3 p0 = center - rx - uy;
                Vector3 p1 = center + rx - uy;
                Vector3 p2 = center + rx + uy;
                Vector3 p3 = center - rx + uy;
                float minY = oceanY - 0.03f;
                Verts[v + 0] = p0.y < minY ? new Vector3(p0.x, minY, p0.z) : p0;
                Verts[v + 1] = p1.y < minY ? new Vector3(p1.x, minY, p1.z) : p1;
                Verts[v + 2] = p2.y < minY ? new Vector3(p2.x, minY, p2.z) : p2;
                Verts[v + 3] = p3.y < minY ? new Vector3(p3.x, minY, p3.z) : p3;
                float sd = Puffs[i].Seed;
                Uvs[v + 0] = new Vector4(0f, 0f, uAge, sd);
                Uvs[v + 1] = new Vector4(1f, 0f, uAge, sd);
                Uvs[v + 2] = new Vector4(1f, 1f, uAge, sd);
                Uvs[v + 3] = new Vector4(0f, 1f, uAge, sd);
                Color meta = new Color(alphaScaled, Puffs[i].Scroll, 0f, 1f);
                Colors[v + 0] = meta; Colors[v + 1] = meta; Colors[v + 2] = meta; Colors[v + 3] = meta;
                written++;
                if(written==PuffsPerMesh){Submit(batch++,written,camPos,cam);written=0;}
            }
            if(written>0)Submit(batch,written,camPos,cam);
        }

        static void Submit(int batch,int written,Vector3 camPos,Camera cam)
        {
            if(batch==meshes.Count){
                var m=new Mesh{name="WotsBlastMist",hideFlags=HideFlags.HideAndDontSave};
                m.MarkDynamic();m.vertices=Verts;m.triangles=Tris;meshes.Add(m);
            }
            var mesh=meshes[batch];

            // Collapse unused trailing quads to zero area.
            Vector3 zero = camPos;
            for (int i = written; i < PuffsPerMesh; i++)
            {
                int v = i * 4;
                Verts[v + 0] = zero; Verts[v + 1] = zero; Verts[v + 2] = zero; Verts[v + 3] = zero;
                Colors[v + 0] = Color.clear; Colors[v + 1] = Color.clear; Colors[v + 2] = Color.clear; Colors[v + 3] = Color.clear;
            }

            mesh.vertices = Verts;
            mesh.SetUVs(0, Uvs);
            mesh.colors = Colors;
            mesh.bounds = new Bounds(camPos, Vector3.one * 4000f);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0, cam);
        }
    }
}
