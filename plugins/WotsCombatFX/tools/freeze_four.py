from pathlib import Path
import hashlib,json
r=Path(__file__).resolve().parents[1];a=r/'assets/four'
def h(p):return hashlib.sha256(p.read_bytes()).hexdigest()
out={'registration.json':h(a/'registration.json')};small=['registration.json']
for n in ['four-shaders.bundle','fire-3c.bundle','fire-3cc.bundle','fire-3ccc.bundle']:out[n]=h(a/'bundles'/n);small.append(n)
for t in ['3c','3cc','3ccc']:
 for size in ['large','medium','small']:
  n=t+'/muzzle_'+size+'_512.nfxv';out[n]=h(a/n)
(r/'docs/four-release-assets.json').write_text(json.dumps(out,indent=2),encoding='utf8')
(r/'src/FourManifest.cs').write_text('// Generated from verified build inputs; see docs/four-release-assets.json\nnamespace Tsukimi.NavalFX {internal static class FourManifest {\n internal static readonly string[] Small={'+','.join('"'+v+'"' for v in small)+'};\n internal static string Id(string k){switch(k){\n'+''.join(' case "'+k+'":return "'+v+'";\n' for k,v in out.items())+' default:throw new System.IO.IOException("Unknown four-way resource: "+k);}}}}\n',encoding='utf8')