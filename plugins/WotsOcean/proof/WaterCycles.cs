using System;
using HarmonyLib;
using UnityEngine;

namespace WotsOcean
{
    public sealed partial class OceanPlugin
    {
        void SwitchView(bool under)
        {
            Harmony.WaterPrefix.Invoke(null,null);
            EnvironmentSwitch.instance.SwitchToUnderwater(under);
            BeforeNative(); AfterNative(null);
            Harmony.WaterFinalizer.Invoke(null,new object[]{null});
            ++Time.frameCount; LateUpdate();
        }

        static void Main(string[] args)
        {
            int expected=int.Parse(args[0]);
            var f=new WakeRendererHarness.Fixture();
            var plugin=Ready(f);
            if(AssetBundle.Loads!=1)throw new Exception("initial load count");
            for(int i=0;i<13;i++)
            {
                var clone=plugin.top;
                if(i<12)plugin.SwitchView(true);
                else{ f.Camera.transform.position.y=-1; plugin.LateUpdate(); }
                if(!clone.destroyed || plugin.ownsTop || RenderTexture.Live!=0 ||
                    f.Ocean.Grid.oceanTopSideMat!=f.Native || f.GridRenderer.sharedMaterial!=f.Native)
                    throw new Exception("underwater ownership");
                if(i<12)plugin.SwitchView(false);
                else{ f.Camera.transform.position.y=90; plugin.LateUpdate(); }
                if(!plugin.ownsTop || plugin.top==clone || f.GridRenderer.sharedMaterial!=plugin.top)
                    throw new Exception("resurfacing");
            }
            BeforeBindingTeardown(); AfterNative(null);
            plugin.OnDisable();
            if(AssetBundle.Loads!=expected || AssetBundle.Unloads!=expected || RenderTexture.Live!=0)
                throw new Exception("load/unload count or render target leak");
            Console.WriteLine("PASS 12 round trips + 1 height crossing + teardown, total LoadFromFile={0}, Unload={1}, RenderTexture.Live={2}",
                AssetBundle.Loads,AssetBundle.Unloads,RenderTexture.Live);
        }
    }
}
