using System;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace WotsOcean
{
    partial class OceanPlugin
    {
        private static readonly string[] LutFiles = { "Wots_Lut_Pacific_TFA.png", "Wots_Lut_NorthAtlantic_Cold.png", "Wots_Lut_Neutral_Check.png" };
        private static readonly string[] LutModes = { "Off", "Auto", "Pacific", "Atlantic", "Neutral" };
        private Texture2D[] loadedLuts = new Texture2D[3];
        private ConfigEntry<int> lutModeEntry;
        private ConfigEntry<float> lutStrengthEntry;
        private int lutMode;
        private float lutStrength;
        private static readonly FieldInfo LutVolumeTransition = typeof(AmplifyColorBase)
            .GetField("volumesBlending", BindingFlags.Instance | BindingFlags.NonPublic);
        private AmplifyColorEffect lutOwner, yieldedLut;
        private Texture lutBefore, lutInstalled;
        private float lutAmountBefore, lutAmountInstalled;
        private string lutState = "Native";
        private string lutProblem = "";
        private string LutStatus
        {
            get { return "LUT: " + lutState + " | Pacific " + (loadedLuts[0] ? "ready" : "missing") +
                " | Atlantic " + (loadedLuts[1] ? "ready" : "missing") + " | Neutral " + (loadedLuts[2] ? "ready" : "missing") + lutProblem; }
        }

        private void InitLutControls()
        {
            lutModeEntry = Config.Bind("Color grade", "Mode", 1, "0 off, 1 auto, 2 Pacific, 3 Atlantic, 4 neutral check.");
            lutStrengthEntry = Config.Bind("Color grade", "Strength", 0.35f, "Regional LUT blend weight 0..1.");
            lutMode = lutModeEntry.Value >= 0 && lutModeEntry.Value <= 4 ? lutModeEntry.Value : 1;
            lutStrength = SafeLutStrength(lutStrengthEntry.Value);
        }

        private static float SafeLutStrength(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? 0.35f : Mathf.Clamp01(value);
        }

        private void SaveLutControls()
        {
            lutModeEntry.Value = lutMode;
            lutStrengthEntry.Value = lutStrength;
        }

        private void DrawLutControls()
        {
            GUILayout.Label(LutStatus);
            GUILayout.Label("Color grade mode (above water only)");
            int mode = GUILayout.Toolbar(lutMode, LutModes);
            GUILayout.Label("LUT strength: " + lutStrength.ToString("0.00"));
            float strength = GUILayout.HorizontalSlider(lutStrength, 0f, 1f);
            if (mode != lutMode || strength != lutStrength)
            {
                lutMode = mode;
                lutStrength = strength;
                TickNow();
            }
            if (GUILayout.Button("Reload regional LUT PNGs"))
            {
                ReloadLuts();
                TickNow();
            }
        }

        private void ReloadLuts()
        {
            var next = new Texture2D[3];
            try
            {
                for (int i = 0; i < next.Length; i++) next[i] = ReadLut(Path.Combine(AssetsPath, LutFiles[i]));
            }
            catch (Exception e)
            {
                DestroyLuts(next);
                lutProblem = "\nLUT reload failed: " + e.Message;
                LogWarning(lutProblem);
                return;
            }
            RestoreLut();
            DestroyLuts(loadedLuts);
            loadedLuts = next;
            lutProblem = "";
        }

        private Texture checkedBase;
        private bool plumShadows;
        // The game's water camera keeps its base grade even with our LUT off.
        // Never replace that LUT. Only compensate the known grade on the ocean.
        private float DaylightGradeWeight(bool cold)
        {
            var camera = ThirdPersonCamera.instance;
            var effect = camera ? camera.postColor : null;
            if (!effect || !effect.isActiveAndEnabled || !effect.LutTexture || NativeLutTransition(effect) != null) return 0f;
            if (checkedBase != effect.LutTexture)
            {
                checkedBase = effect.LutTexture;
                plumShadows = checkedBase.name == "Blockbuster 15";
            }
            if (!plumShadows) return 0f;
            float baseWeight = effect.LutBlendTexture ? 1f - Mathf.Clamp01(effect.BlendAmount) : 1f;
            return (cold ? 1f : .75f) * Mathf.Clamp01(baseWeight / .65f);
        }

        private void ApplyLut(bool cold)
        {
            var camera = ThirdPersonCamera.instance;
            var effect = camera ? camera.postColor : null;
            int index = lutMode == 1 ? (cold ? 1 : 0) : (lutMode >= 2 ? lutMode - 2 : 0);
            var wanted = loadedLuts[index];
            if (lutMode == 0 || lutStrength <= 0f || !wanted || !effect || !effect.gameObject.activeInHierarchy || !effect.enabled)
            {
                RestoreLut();
                if (lutMode != 0 && lutStrength > 0f)
                    lutState = !wanted ? "Native (regional PNG missing)" : "Native (color effect unavailable/disabled)";
                return;
            }
            string liveTransition = NativeLutTransition(effect);
            if (liveTransition != null)
            {
                RestoreLut();
                lutState = "Native (" + liveTransition + ")";
                return;
            }
            if(yieldedLut==effect){lutState="Native (another LUT writer)";return;}
            if(lutOwner && lutOwner!=effect)RestoreLut();
            if (lutOwner == effect && (effect.LutBlendTexture!=lutInstalled || effect.BlendAmount != lutAmountInstalled))
            {
                // Another writer changed the amount while our texture was bound.
                // Release our texture without overwriting that new amount.
                RestoreLut();
                yieldedLut=effect; lutState = "Native (another LUT writer)";
                return;
            }
            if (!lutOwner)
            {
                // A serialized/populated slot or static BlendAmount does not indicate a
                // live transition. Save the pair exactly; never change the base LUT.
                lutOwner = effect;
                lutBefore = effect.LutBlendTexture;
                lutAmountBefore = effect.BlendAmount;
            }
            effect.LutBlendTexture = lutInstalled = wanted;
            // Relax nocturnal regional LUT blend so clean dark shadows counter Blockbuster 15's purple floor.
            bool nightRegion = index < 2 && boundBattle != null && Is(boundBattle.environmentTime, "Night");
            effect.BlendAmount = lutAmountInstalled = nightRegion ? Mathf.Min(1f, lutStrength * 1.6f) : lutStrength;
            lutState = Path.GetFileNameWithoutExtension(LutFiles[index]) + " @ " + (lutAmountInstalled*100f).ToString("0.#") + "%";
        }

        private static string NativeLutTransition(AmplifyColorEffect effect)
        {
            if (effect.IsBlending) return "live Amplify BlendTo: IsBlending=true";
            if (LutVolumeTransition == null)
                return effect.UseVolumes ? "volumesBlending unavailable" : null;
            try
            {
                return (bool)LutVolumeTransition.GetValue(effect) ? "live Amplify volume transition: volumesBlending=true" : null;
            }
            catch (Exception)
            {
                return "volumesBlending unreadable";
            }
        }

        private void RestoreLut()
        {
            if (lutOwner && lutOwner.LutBlendTexture == lutInstalled)
            {
                lutOwner.LutBlendTexture = lutBefore;
                if (lutOwner.BlendAmount == lutAmountInstalled)
                    lutOwner.BlendAmount = lutAmountBefore;
            }
            lutOwner = null;
            lutBefore = lutInstalled = null;
            yieldedLut=null;
            lutState = "Native";
        }

        private void ReleaseLuts()
        {
            RestoreLut();
            DestroyLuts(loadedLuts);
            loadedLuts = new Texture2D[3];
        }

        private static void DestroyLuts(Texture2D[] luts)
        {
            foreach (var t in luts) if (t) UnityEngine.Object.Destroy(t);
        }

        private static Texture2D ReadLut(string fileName)
        {
            byte[] bytes;
            try
            {
                using (var file = File.OpenRead(fileName))
                using (var reader = new BinaryReader(file))
                {
                    if (file.Length < 33 || file.Length > 1024 * 1024)
                        throw new IOException(Path.GetFileName(fileName) + ": invalid file size");
                    bytes = reader.ReadBytes((int)file.Length);
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            if (bytes.Length < 33 || PngWord(bytes,0) != 0x89504e47 || PngWord(bytes,4) != 0x0d0a1a0a ||
                PngWord(bytes,8) != 13 || PngWord(bytes,12) != 0x49484452 ||
                PngWord(bytes,16) != 1024 || PngWord(bytes,20) != 32 || bytes[24] != 8 || bytes[25] != 2)
                throw new IOException(Path.GetFileName(fileName) + ": expected 1024x32 RGB24 PNG");
            var lut = new Texture2D(1024,32,TextureFormat.RGB24,false,true);
            try
            {
                if (!lut.LoadImage(bytes,true) || lut.width != 1024 || lut.height != 32 || lut.mipmapCount != 1)
                    throw new IOException(Path.GetFileName(fileName) + ": Unity rejected the LUT layout");
                lut.name = Path.GetFileNameWithoutExtension(fileName);
                lut.wrapMode = TextureWrapMode.Clamp;
                lut.filterMode = FilterMode.Bilinear;
                lut.anisoLevel = 0;
                return lut;
            }
            catch
            {
                UnityEngine.Object.Destroy(lut);
                throw;
            }
        }
    }
}
