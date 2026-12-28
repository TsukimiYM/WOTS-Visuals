"""Recompute silhouettes relative to the independent background; do not use compressed video."""
from pathlib import Path
from PIL import Image
import json,csv,numpy as np
root=Path(__file__).resolve().parents[1];work=root/'obj/FourStore/cache1_3c/work';dest=root/'delivery/proof'
load=lambda p:np.array(Image.open(p).convert('RGB'),dtype=np.int16)
out=[];summary={}
for family in ('2ccc','3c','3cc','3ccc'):
 for seq in ['kongo','orbit','side0','side1','side2','tail0','tail1','tail2']:
  ref=work/f'ref-{family}-{seq}';pairs=sorted(ref.glob('*.png'));base=load(pairs[0]) if seq=='kongo' else None
  agg={q:[] for q in ('512','256')}
  for p in pairs:
   a=load(p);bg=base if base is not None else a[0,0,:];ma=np.max(abs(a-bg),axis=2)>12;fronta=np.quantile(np.where(ma)[1],.01) if ma.any() else None
   for q in agg:
    b=load(work/f'pack{q}-{family}-{seq}'/p.name);mb=np.max(abs(b-bg),axis=2)>12;u=ma|mb;n=u.sum();iou=(ma&mb).sum()/n if n else 1
    frontb=np.quantile(np.where(mb)[1],.01) if mb.any() else None;dx=abs(float(fronta-frontb)) if fronta is not None and frontb is not None else None
    d=np.abs(a-b);mx=int(d.max());idx=int(p.stem);entry=[q,family,seq,idx,int(n),round(float(iou),7),round(dx,4) if dx is not None else '',mx,int((d.max(axis=2)>0).sum())];out.append(entry);agg[q].append(entry)
  for q,rows in agg.items():
   visible=[x for x in rows if x[4]>500 and x[6]!=''];late=[x for x in rows if seq=='kongo' and x[3]>=15];summary[q+'/'+family+'/'+seq]={'frames':len(rows),'visible_frames':len(visible),'min_visible_iou':min((x[5] for x in visible),default=None),'max_visible_xfront_delta_px':max((x[6] for x in visible),default=None),'exact_frames':sum(x[7]==0 for x in rows),'late_kongo_frames':len(late),'late_kongo_max_channel':max((x[7] for x in late),default=None),'late_kongo_exact':sum(x[7]==0 for x in late)}
with (dest/'contours.csv').open('w',newline='',encoding='utf8') as f:
 c=csv.writer(f);c.writerow(('quality','family','sequence','frame','area_union','iou','xfront_q01_delta','max_channel','different_pixels'));c.writerows(out)
(dest/'contours.json').write_text(json.dumps(summary,indent=2),encoding='utf8')
print(json.dumps({k:v for k,v in summary.items() if k.startswith('512/') and k.endswith('/kongo')},indent=1))