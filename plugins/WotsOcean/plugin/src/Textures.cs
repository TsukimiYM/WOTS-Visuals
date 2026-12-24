using System;
using System.IO;
using Ceto;
using UnityEngine;

namespace WotsOcean
{
    partial class OceanPlugin
    {
        private static readonly string[] TextureFiles = {
            "Wots_FoamDetail0_Lace.png", "Wots_FoamDetail1_Froth.png"
        };
        private Texture2D[] externalTextures = new Texture2D[2];
        private string textureMessage = "";
        private Ocean textureOcean;
        private readonly FoamBinding[] foam = {
            new FoamBinding(), new FoamBinding()
        };

        private string TextureStatus
        {
            get
            {
                return "Lace: " + TextureLabel(0, "original") +
                    " | Froth: " + TextureLabel(1, "original") +
                    (textureOcean ? "" : " (not applied)") + textureMessage;
            }
        }
        private string TextureLabel(int index, string fallback)
        {
            return externalTextures[index] ? "external" : fallback;
        }

        private void ReloadTextures()
        {
            var pending = new Texture2D[2];
            try
            {
                for (int i = 0; i < pending.Length; i++)
                    pending[i] = LoadExternalPng(Path.Combine(AssetsPath, TextureFiles[i]));
                SwapTextures(pending);
                textureMessage = "";
            }
            catch (Exception e)
            {
                DestroyOwned(pending);
                textureMessage = "\nReload failed: " + e.Message;
                LogWarning(textureMessage);
            }
        }

        private void DefaultTextures()
        {
            SwapTextures(new Texture2D[2]);
            textureMessage = "";
        }

        private void SwapTextures(Texture2D[] next)
        {
            var previous = externalTextures;
            var activeOcean = textureOcean;
            externalTextures = next;
            try
            {
                if (activeOcean) AttachTextures(activeOcean);
            }
            catch
            {
                externalTextures = previous;
                DetachTextures();
                if (activeOcean) AttachTextures(activeOcean);
                throw;
            }
            DestroyOwned(previous);
        }

        private void AttachTextures(Ocean ocean)
        {
            if (!ocean) { DetachTextures(); return; }
            if (!ReferenceEquals(textureOcean, ocean))
            {
                DetachTextures();
                textureOcean = ocean;
            }

            foam[0].Bind(ocean.foamTexture0, externalTextures[0]);
            foam[1].Bind(ocean.foamTexture1, externalTextures[1]);
        }

        private void DetachTextures()
        {
            foam[0].Restore();
            foam[1].Restore();
            textureOcean = null;
        }

        private void ReleaseTextures()
        {
            DetachTextures();
            DestroyOwned(externalTextures);
            externalTextures = new Texture2D[2];
        }

        private sealed class FoamBinding
        {
            private FoamTexture binding;
            private Texture original, installed;

            

            public void Bind(FoamTexture target, Texture replacement)
            {
                if (ReferenceEquals(target, binding) && replacement == installed &&
                    binding != null && binding.tex == installed) return;
                if(ReferenceEquals(target,binding) && binding!=null && binding.tex!=installed) return;
                Restore();
                if (target == null || !replacement) return;
                binding = target;
                original = binding.tex;
                installed = replacement;
                binding.tex = installed;

            }

            public void Restore()
            {
                if (binding != null && binding.tex == installed)
                {
                    binding.tex = original;
                    // Ocean.Update publishes the restored slot; no plugin global writes.
                }
                binding = null;
                original = installed = null;
            }
        }

        private static Texture2D LoadExternalPng(string path)
        {
            byte[] bytes;
            FileStream file;
            try { file = File.OpenRead(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            using (file)
            using (var reader = new BinaryReader(file))
            {
                if (file.Length < 33 || file.Length > 32L * 1024 * 1024)
                    throw new IOException(Path.GetFileName(path) + ": invalid file size");
                bytes = reader.ReadBytes((int)file.Length);
            }
            if (bytes.Length < 33 || PngWord(bytes, 0) != 0x89504e47 ||
                PngWord(bytes, 4) != 0x0d0a1a0a || PngWord(bytes, 8) != 13 ||
                PngWord(bytes, 12) != 0x49484452)
                throw new IOException(Path.GetFileName(path) + ": invalid PNG header");
            uint width = PngWord(bytes, 16), height = PngWord(bytes, 20);
            int max = Math.Min(4096, SystemInfo.maxTextureSize);
            if (width == 0 || height == 0 || width > max || height > max)
                throw new IOException(Path.GetFileName(path) + ": unsupported dimensions");
            if (bytes[24]!=8 || bytes[25]!=6) throw new IOException("Expected RGBA8 foam PNG");

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, true);
            try
            {
                if (!tex.LoadImage(bytes, false) || tex.width != width || tex.height != height)
                    throw new IOException(Path.GetFileName(path) + ": Unity PNG decode failed");
                tex.name = "WotsOcean:" + Path.GetFileName(path);
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 8;
                tex.Apply(true, true);
                return tex;
            }
            catch
            {
                UnityEngine.Object.Destroy(tex);
                throw;
            }
        }
        private static uint PngWord(byte[] data, int i)
        {
            return (uint)data[i] << 24 | (uint)data[i + 1] << 16 | (uint)data[i + 2] << 8 | data[i + 3];
        }
        private static void DestroyOwned(Texture2D[] textures)
        {
            foreach (var tex in textures)
                if (tex) UnityEngine.Object.Destroy(tex);
        }
    }
}
