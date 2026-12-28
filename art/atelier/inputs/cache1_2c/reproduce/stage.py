from pathlib import Path
import sys,shutil,re,hashlib
O=Path(__file__).resolve().parents[1]; V=O/'review';S=O/'sources';U=V/'Unity'/'Assets'/'Editor'; U.mkdir(parents=True,exist_ok=True)
def put(path,s):path.parent.mkdir(exist_ok=True,parents=True);path.write_text(s,encoding='utf-8')
def cp(src,dst):dst.parent.mkdir(exist_ok=True,parents=True);shutil.copyfile(src,dst)
def subst(s,a,b):
 assert a in s,a;return s.replace(a,b)
if '--sign' in sys.argv:
 f=O/'src/Cache1Library.cs';h=hashlib.sha256((O/'candidate/navalfx_cache1.bundle').read_bytes()).hexdigest()
 st,n=re.subn(r'(PlumeLibrary\.Check\(Path\.Combine\(dir,"navalfx_cache1.bundle"\),")[a-f0-9]{64}("\);)',lambda m:m[1]+h+m[2],f.read_text(encoding='utf-8-sig'));assert n==1;put(f,st)
for obj in sorted((S/'baselineQA').glob('*.cs')):
 for side in 'AB':
  data=(obj if side=='A' else O/'src'/obj.name).read_text(encoding='utf-8-sig')
  if side=='A':data=data.replace('Tsukimi.NavalFX','Cache1Baseline').replace('NavalFX.Cache4_3c','Cache1Baseline.Primary')
  put(U/side/obj.name,data)
for side in 'AB':
 dest=V/'data'/side
 for p in (O/'assets/runtime-art').glob('*'):
  cp(S/p.name if side=='A' and p.suffix=='.nfxv' else p,dest/p.name)
 bun=V/'inputs/baseline.bundle' if side=='A' else O/'candidate/navalfx_cache1.bundle'
 if bun.exists():cp(bun,dest/'navalfx_cache1.bundle')
src=(S/'Review_1_1.cs').read_text(encoding='utf-8-sig')
src=subst(src,'if(!original)((Tsukimi.NavalFX.Cache1Library)one).Rig.Receivers.Invalidate();','Invoke(Field(Field(one,"Rig"),"Receivers"),"Invalidate");')
src=subst(src,'if(!original)vv.GetField("HullRoots",bf)','vv.GetField("HullRoots",bf)')
src=subst(src,'    static float surfaceLevel;', (O/'reproduce/ArtViews.cs.txt').read_text(encoding='utf-8-sig')+'\n    static float surfaceLevel;')
src=subst(src,'StartLib(baseline,tile);try{Scenes(run=="pilot"||run=="worldpilot");}finally{EndLib();}', '''StartLib(baseline,tile);
                    try{
                      if(run=="artpilot"){path=Path.Combine(dir,"review/pilotframes/"+quality+(original?"A":"B"));ArtViews(true);}
                      else{Scenes(false);ArtViews(false);}
                    }finally{EndLib();}''')
src=subst(src,'            foreach(var tile in new[]{512,256}){','            if(run=="bench12"){ArtBench12();return;} if(run=="paired12"){ArtBenchPaired();return;}\n            foreach(var tile in new[]{512,256}){')
put(O/'reproduce/Review11.cs',src);put(U/'Review11.cs',src)
for p in (O/'assets/shaders').glob('*'):cp(p,U/p.name)
cp(O/'reproduce/BakeWorld.cs',U/'Bake11.cs')
for name in ('Bench12.cs','Paired12.cs'):cp(O/'reproduce'/name,U/name)
print("Staged independent production renderers: A=frozen Cache1_1, B=Cache1_2c")
