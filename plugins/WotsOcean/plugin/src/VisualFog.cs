using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WotsOcean
{
    partial class OceanPlugin
    {
        float renderedFog=1f;
        Camera fogOwner;
        Scene fogScene;
        float savedDensity, installedDensity;

        static bool FairWeather(EngagementData b)
        {
            return b!=null && !b.isRaining && !b.isSnowing && !b.isStorm &&
                (Is(b.environmentWeather,"Clear") || Is(b.environmentWeather,"Scattered")) &&
                Good(b.currentVisibilityModifier) && b.currentVisibilityModifier>.30f;
        }

        float DayFogFactor(EngagementData b)
        {
            if(!FairWeather(b) || !Is(b.environmentTime,"Day")) return 1f;
            float t=Mathf.Clamp01((b.currentVisibilityModifier-.30f)*10f);
            float weather=Is(b.environmentWeather,"Clear")?1f:.75f;
            return Mathf.Lerp(1f,clearFog,weather*t*t*(3f-2f*t));
        }

        // Both world cameras render with the same density. Ceto may render
        // nested cameras, which must never rescale or release their parent's fog.
        void BeginVisualFog(Camera camera)
        {
            if(!started || broken || !isActiveAndEnabled || !ownsTop || Mode==0 ||
               nativeDepth!=0 || !surfaceHooksReady || !ReferenceEquals(fogOwner,null)) return;
            try
            {
                var rig=ThirdPersonCamera.instance;
                if(rig && camera==rig.thisCamera) renderedFog=1f;
                var view=EnvironmentSwitch.instance;
                var manager=EngagementManager.instance;
                var ocean=Ceto.Ocean.Instance;
                if(!rig || !camera || (camera!=rig.thisCamera && camera!=rig.horizonCamera) ||
                   !rig.thisCamera || !rig.thisCamera.isActiveAndEnabled ||
                   !view || view.isUnderwater || !manager || !manager.gameObject.activeInHierarchy ||
                   boundBattle!=manager.engagementData || !ocean || rig.thisCamera.transform.position.y<ocean.level ||
                   !grid || grid!=ocean.Grid || grid.oceanTopSideMat!=top || !top || top.shader!=custom ||
                   !RenderSettings.fog || RenderSettings.fogMode==FogMode.Linear) return;
                float factor=DayFogFactor(boundBattle);
                if(factor>=1f) return;
                float native=RenderSettings.fogDensity;
                if(!Good(native) || native<=0f || native!=view.surfaceFogDensity) return;
                fogScene=SceneManager.GetActiveScene();
                savedDensity=native;
                installedDensity=native*factor;
                fogOwner=camera;
                RenderSettings.fogDensity=installedDensity;
                if(camera==rig.thisCamera) renderedFog=factor;
            }
            catch(Exception e){Trip(e);}
        }

        void EndVisualFog(Camera camera)
        {
            if(ReferenceEquals(fogOwner,camera)) RestoreVisualFog();
        }

        void RestoreVisualFog()
        {
            if(ReferenceEquals(fogOwner,null)) return;
            fogOwner=null;
            // Scene changes select another RenderSettings object. Never overwrite
            // that scene, or a later density written by the game or another mod.
            if(fogScene==SceneManager.GetActiveScene() && RenderSettings.fogDensity==installedDensity)
                RenderSettings.fogDensity=savedDensity;
        }
    }
}
