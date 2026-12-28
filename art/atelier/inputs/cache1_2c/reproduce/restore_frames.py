"""Recreate verified per-pane PNGs from the local artistic comparison FFV1 master.
Filenames are rebuilt from the local sequence index; never overwrite differing pixels.
Use --check for a read-only full decode audit, or --one for just the first pair."""
from pathlib import Path
import json,re,subprocess as sp,sys
from PIL import Image
O=Path(__file__).resolve().parents[1];V=O/'review';W,H=720,404
def run():
 ff=Path('D:/Tools/yt-dlp/ffmpeg.exe'); idx=json.loads((V/'index.json').read_text())
 assert len(idx)==1862
 root=V/'frames'; bound=V.resolve()
 def target(base):
  path=base.resolve()
  if not path.is_relative_to(bound) or path==bound or path!=base.absolute():raise ValueError('unsafe destination')
  return path
 target(root)
 seen=set(); dests=[];check='--check' in sys.argv;one='--one' in sys.argv
 for tile,g,i in idx:
  assert tile in (256,512) and isinstance(g,str) and re.fullmatch('[A-Za-z0-9_]+',g) and type(i) is int and 0<=i<500
  key=(tile,g,i);assert key not in seen;seen.add(key)
  dests.append([target(root/(str(tile)+s)/g/(str(i).zfill(4)+'.png')) for s in 'AB'])
 lim=1 if one else len(idx);args=[str(ff),'-v','error','-i',str(V/'Cache1_2c_Comparison_Lossless.mkv'),'-map','0:v:0','-an','-frames:v',str(lim),'-f','rawvideo','-pix_fmt','rgb24','pipe:1']
 p=sp.Popen(args,stdout=sp.PIPE);n=0
 try:
  for j in range(lim):
   rgb=p.stdout.read(2*W*H*3);assert len(rgb)==2*W*H*3
   im=Image.frombytes('RGB',(2*W,H),rgb)
   for side,out in enumerate(dests[j]):
    piece=im.crop((side*W,0,(side+1)*W,H))
    if out.exists():
     with Image.open(out) as old:assert old.convert('RGB').tobytes()==piece.tobytes(),str(out)
    elif not check:
     out.parent.mkdir(parents=True,exist_ok=True)
     with out.open('xb') as handle:piece.save(handle,format='PNG',compress_level=3)
    n+=1
  assert not p.stdout.read(1) and p.wait()==0
 finally:
  p.stdout.close()
  if p.poll() is None:p.kill();p.wait()
 print(('checked' if check else 'restored/verified'),n,'RGB panes')
if __name__=='__main__':run()
