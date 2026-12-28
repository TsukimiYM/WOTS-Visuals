using System;
using System.Globalization;
using UnityEngine;
namespace Tsukimi.NavalFX {
// At most six primary visual checkouts per combat session. Observation only. No sound playback.
internal sealed class HitProbe {
    struct Pending {internal GameObject Root;internal int Frame;internal string Route;}
    readonly Pending[] wait=new Pending[6];int used;readonly Action<string> log;
    internal HitProbe(Action<string> write){log=write;}
    internal void Add(GameObject root,string route){
        if(!root||used>=wait.Length)return;
        wait[used].Root=root; wait[used].Frame=Time.frameCount; wait[used].Route=route; used++;
    }
    internal void Update(Visuals visuals){for(int i=0;i<used;i++)if(wait[i].Root&&Time.frameCount-wait[i].Frame>=2)Read(i,visuals,"+2frames");}
    internal void Recycle(GameObject g,Visuals v){if(!g)return;for(int i=0;i<used;i++)if(wait[i].Root==g)Read(i,v,"beforeRecycle");}
    static string F(float x){return x.ToString("0.##",CultureInfo.InvariantCulture);}
    void Read(int i,Visuals v,string moment){
        GameObject g=wait[i].Root;wait[i].Root=null;if(!g)return;
        try{
            var a=g.GetComponent<AudioSource>();string state="no root AudioSource";
            if(a){
                var listener=AudioManager.instance?AudioManager.instance.audioListener:null;
                var l=listener?listener.GetComponent<AudioListener>():null;
                state="clip="+(a.clip?a.clip.name:"none")+", clipState="+(a.clip?a.clip.loadState.ToString():"none")+
                    ", enabled="+a.enabled+", mute="+a.mute+", playing="+a.isPlaying+", volume="+F(a.volume)+
                    ", rolloff="+a.rolloffMode+", virtual="+a.isVirtual+", blend="+F(a.spatialBlend)+", maxDist="+F(a.maxDistance)+", listenerDist="+
                    (listener?F(Vector3.Distance(listener.position,a.transform.position)):"unknown")+
                    ", listenerEnabled="+(l?l.isActiveAndEnabled.ToString():"unknown")+
                    ", listenerVolume="+F(AudioListener.volume)+", listenerPause="+AudioListener.pause+
                    ", mixer="+(a.outputAudioMixerGroup?a.outputAudioMixerGroup.name:"none");
            }
            log("impact_large_shell sample "+(i+1)+" "+moment+" route="+wait[i].Route+", cardSeen="+(v!=null&&v.Seen(g))+"; "+state);
        }catch(Exception ex){log("hit audio observation unavailable: "+ex.Message);}
    }
}
}