using System;
using System.Collections.Generic;
using UnityEngine;

namespace WotsOcean
{
    public sealed partial class OceanPlugin
    {
        const string SprayTintProperty="_TintColor";
        bool sprayEnabled=true;

        struct SpraySource
        {
            public UnitSea Ship;
            public bool Stern;
        }

        sealed class SprayBinding
        {
            public Material Original, Clone;
            public Shader Shader;
            public Texture Texture;
            public Color OriginalTint, AppliedTint;
            public float InvFade;
            public int Queue;
        }

        readonly Dictionary<ParticleSystemRenderer,SpraySource> spraySources=new Dictionary<ParticleSystemRenderer,SpraySource>();
        readonly Dictionary<ParticleSystemRenderer,SprayBinding> sprayBindings=new Dictionary<ParticleSystemRenderer,SprayBinding>();
        readonly HashSet<ParticleSystemRenderer> sprayYielded=new HashSet<ParticleSystemRenderer>();
        readonly List<ParticleSystemRenderer> sprayExpired=new List<ParticleSystemRenderer>();

        // The stock bow and stern systems both use the unlit alpha-blended
        // foam128 material. Acquire only this known material via ship fields.
        static bool NativeSpray(Material material)
        {
            if(!material || !material.shader || material.shader.name!="Particles/Alpha Blended" ||
                (material.name!="bow wave" && material.name!="bow wave (Instance)") ||
                !material.HasProperty(SprayTintProperty) || !material.HasProperty("_MainTex") || !material.HasProperty("_InvFade")) return false;
            var texture=material.GetTexture("_MainTex");
            return texture && texture.name=="foam128";
        }

        void RememberSpray(UnitSea ship,ParticleSystem particles,bool stern)
        {
            if(!particles)return;
            var renderer=particles.GetComponent<ParticleSystemRenderer>();
            if(!renderer)return;
            SpraySource prior;
            if(spraySources.TryGetValue(renderer,out prior))
            {
                if(prior.Ship!=ship || prior.Stern!=stern) spraySources[renderer]=default(SpraySource);
            }
            else spraySources.Add(renderer,new SpraySource{Ship=ship,Stern=stern});
        }

        static bool KeepsSprayValues(SprayBinding binding)
        {
            var clone=binding.Clone;
            return clone && clone.shader==binding.Shader && clone.GetTexture("_MainTex")==binding.Texture &&
                clone.GetColor(SprayTintProperty).Equals(binding.AppliedTint) && clone.GetFloat("_InvFade")==binding.InvFade &&
                clone.renderQueue==binding.Queue;
        }

        // Preserve the native second (trail) slot and any other renderer slots.
        static bool ReplaceSprayMaterial(ParticleSystemRenderer renderer,Material expected,Material replacement)
        {
            if(!renderer || !expected || !replacement)return false;
            var materials=renderer.sharedMaterials;
            if(materials==null || materials.Length==0 || materials[0]!=expected)return false;
            materials[0]=replacement;
            renderer.sharedMaterials=materials;
            return true;
        }

        static void RestoreSprayMaterial(ParticleSystemRenderer renderer,SprayBinding binding)
        {
            try
            {
                if(!KeepsSprayValues(binding))return; // Another writer adopted the clone.
                if(renderer)
                {
                    if(renderer.sharedMaterial==binding.Clone && !ReplaceSprayMaterial(renderer,binding.Clone,binding.Original))return;
                    foreach(var material in renderer.sharedMaterials)
                        if(material==binding.Clone)return;
                }
                Destroy(binding.Clone);
            }
            catch { }
        }

        static Color SprayTint(Color original,float gameSpeed,bool stern,bool night)
        {
            // WOTS stores movement at 1:10 scale (0.0514444 game m/s per knot).
            float knots=Mathf.Abs(gameSpeed)*(1.943846f/.1f);
            float t=Mathf.InverseLerp(1f,22f,knots);
            t=t*t*(3f-2f*t);
            float rgb=stern?Mathf.Lerp(.23f,.80f,t):Mathf.Lerp(.32f,.90f,t);
            float alpha=stern?Mathf.Lerp(.10f,.76f,t):Mathf.Lerp(.12f,.90f,t);
            // The material is unlit; simulate illumination loss at night while
            // allowing visible displacement spray at cruising/flank speed.
            if(night){rgb*=.34f;alpha*=.45f;}
            return new Color(original.r*rgb,original.g*rgb,original.b*rgb,original.a*alpha);
        }

        void UpdateSprayMaterial(ParticleSystemRenderer renderer,SpraySource source,bool night)
        {
            if(sprayYielded.Contains(renderer))return;
            SprayBinding binding;
            if(sprayBindings.TryGetValue(renderer,out binding))
            {
                if(renderer.sharedMaterial!=binding.Clone || !KeepsSprayValues(binding))
                {
                    RestoreSprayMaterial(renderer,binding);
                    sprayBindings.Remove(renderer);
                    sprayYielded.Add(renderer);
                    return;
                }
            }
            else
            {
                var original=renderer.sharedMaterial;
                if(!NativeSpray(original))return;
                binding=new SprayBinding{Original=original,Shader=original.shader,Texture=original.GetTexture("_MainTex"),
                    OriginalTint=original.GetColor(SprayTintProperty),InvFade=original.GetFloat("_InvFade"),Queue=original.renderQueue};
                binding.Clone=new Material(original);
                binding.AppliedTint=binding.Clone.GetColor(SprayTintProperty);
                try
                {
                    binding.Clone.hideFlags=HideFlags.HideAndDontSave;
                    if(!ReplaceSprayMaterial(renderer,original,binding.Clone))
                    {
                        Destroy(binding.Clone);
                        return;
                    }
                    sprayBindings.Add(renderer,binding);
                }
                catch { RestoreSprayMaterial(renderer,binding); throw; }
            }
            var tint=SprayTint(binding.OriginalTint,source.Ship.currentSpeed,source.Stern,night);
            if(!tint.Equals(binding.AppliedTint))
            {
                binding.Clone.SetColor(SprayTintProperty,tint);
                binding.AppliedTint=binding.Clone.GetColor(SprayTintProperty);
            }
        }

        void ApplySpray(EngagementManager manager,bool night)
        {
            if(!sprayEnabled || !manager || manager.allSeaUnits==null){ReleaseSpray();return;}
            try
            {
                spraySources.Clear();
                foreach(var unit in manager.allSeaUnits)
                {
                    if(!unit)continue;
                    var sea=(unit as UnitSea)??unit.unitSea;
                    if(!sea || !sea.isActiveAndEnabled || sea.isDestroyed || sea.isGrounded || sea.currentWaterLevel<-.5f ||
                        float.IsNaN(sea.currentSpeed) || float.IsInfinity(sea.currentSpeed))continue;
                    RememberSpray(sea,sea.bowwave,false);
                    RememberSpray(sea,sea.propwash,true);
                }
                sprayExpired.Clear();
                foreach(var item in sprayBindings)
                {
                    SpraySource source;
                    if(!item.Key || !spraySources.TryGetValue(item.Key,out source) || !source.Ship)
                    {
                        RestoreSprayMaterial(item.Key,item.Value);
                        sprayExpired.Add(item.Key);
                    }
                }
                foreach(var renderer in sprayExpired)sprayBindings.Remove(renderer);
                sprayYielded.RemoveWhere(renderer=>!renderer || !spraySources.ContainsKey(renderer));
                foreach(var item in spraySources)
                    if(item.Value.Ship)UpdateSprayMaterial(item.Key,item.Value,night);
            }
            catch { ReleaseSpray(); }
        }

        void ReleaseSpray()
        {
            foreach(var item in sprayBindings)RestoreSprayMaterial(item.Key,item.Value);
            sprayBindings.Clear(); spraySources.Clear(); sprayYielded.Clear(); sprayExpired.Clear();
        }
    }
}
