using System;
using System.IO;
using UnityEngine;
namespace Tsukimi.NavalFX {
internal sealed class SpriteShader {
    internal AssetBundle Bundle;internal Shader Program;internal Shader Volume,Water;
    internal void Open(string file,uint crc){
        if(!File.Exists(file))throw new FileNotFoundException("V12C1 shader bundle missing",file);
        Bundle=AssetBundle.LoadFromFile(file,crc);
        if(!Bundle)throw new IOException("invalid V12C1 shader bundle/CRC");
        Program=Bundle.LoadAsset<Shader>("assets/navalfxcard.shader");
        if(!Program||!Program.isSupported)throw new NotSupportedException("V12C1 sprite shader not supported");
        if(SystemInfo.supports3DTextures&&SystemInfo.graphicsShaderLevel>=40){
            var v=Bundle.LoadAsset<Shader>("assets/navalfxvolume.shader");
            if(v&&v.isSupported)Volume=v;
            var w=Bundle.LoadAsset<Shader>("assets/navalfxwater.shader");
            if(w&&w.isSupported)Water=w;
        }
    }
    internal void Close(){Program=null;Volume=null;Water=null;if(Bundle)Bundle.Unload(true);Bundle=null;}
}
}
