"""Review every rendered frame. Downsample-free silhouette and brightness measurements."""
from pathlib import Path
import sys, json, csv
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from PIL import Image
O=Path(__file__).resolve().parents[1]
W=O/'work'
def time_of(name,i):
    if name.startswith('life'):return i/30
    if name.startswith('ship'):return i/60
    if name.startswith('orbit'):return i*3
    return i/240 if i<144 else .6+(i-144)/60
def analyze(name):
    paths=sorted((W/name).glob('*.png'))
    if not paths:raise FileNotFoundError(name)
    ship=name.startswith('ship')
    blank=np.asarray(Image.open(paths[0]),dtype=np.int16) if ship else np.asarray(Image.open(paths[0]),dtype=np.int16)[0,0]
    rows=[]; prev=None; pp=None
    for p in paths:
        i=int(p.stem); t=time_of(name,i)
        im=np.asarray(Image.open(p),dtype=np.int16)
        dy=im-blank
        delta=np.maximum(abs(dy[:,:,0]),np.maximum(abs(dy[:,:,1]),abs(dy[:,:,2])))
        width=im.shape[1]
        # Robust column quantiles ignore stray sparks and faint fringe pixels.
        cols=np.clip(delta-10,0,90).sum(0)
        cdf=np.cumsum(cols)
        qm=np.interp(np.array([.005,.02,.5,.98])*cdf[-1],cdf,np.arange(width)) if cdf[-1] else [0]*4
        mask=delta>30
        x=np.flatnonzero(mask.sum(0)>5)
        y=np.flatnonzero(mask.sum(1)>5)
        heat=np.maximum(0,im[:,:,0]-im[:,:,2]-30)*(delta>15)
        strength=heat.sum()/1.e5
        count=int(mask.sum())
        diff=0 if prev is None else np.abs(im-prev).mean()
        if pp is not None:rows[-1][-1]=float(np.abs(2*prev-im-pp).mean())
        pp=prev;prev=im
        border=max(int(delta[[0,-1]].max()),int(delta[:,[0,-1]].max()))
        rows.append([i,t,count,border,x[0] if len(x) else 0,x[-1] if len(x) else 0,y[0] if len(y) else 0,y[-1] if len(y) else 0,*qm,strength,diff,0])
    arr=np.array(rows,float)
    with open(W/(name+'.csv'),'w',newline='') as f:
        writer=csv.writer(f);writer.writerow('index time area border left right top bottom p005 p02 p50 p98 heat delta residual'.split())
        writer.writerows(np.round(arr,5))
    ans={'frames':len(rows),'edge_peak':int(arr[:,3].max()),'last_area':int(arr[-1,2])}
    if not name.startswith('orbit'):
        active=arr[(arr[:,1]>.062)&(arr[:,1]<.61)]
        if len(active):
            rank=np.argsort(-active[:,14])[:5]
            ans['inspect_peak_residual']=[[int(x[0]),round(x[-1],3)] for x in active[rank]]
            ans['heat_peak_s']=round(float(arr[arr[:,12].argmax(),1]),4)
        if name.startswith('side'):
            hand=arr[(arr[:,1]>=[.2,.16,.11][int(name[-1])]) & (arr[:,1]<=1.5)]
            ans['p02_max_retreat_px']=round(float((hand[:,9]-np.minimum.accumulate(hand[:,9])).max()),3)
            ans['p02_px']={str(u):round(float(arr[np.argmin(abs(arr[:,1]-u)),9]),2) for u in [.2,.3,.4,.5,.6,.8,1,1.25,1.5]}
    return name,ans
if __name__=='__main__':
    editions=['3c','3cc','3ccc']
    names=sys.argv[1:] or [view+v+str(t) for view in ('side','high') for v in editions+['ccc','2c'] for t in range(3)]+['life'+v+str(t) for v in editions for t in range(3)]+['orbit'+v+'_'+str(t) for v in editions for t in range(5)]+['ship'+v+'0' for v in editions+['ccc']]
    with ThreadPoolExecutor(4) as pool:
        result=dict(pool.map(analyze,names))
    print(json.dumps(result,ensure_ascii=False))
    if len(sys.argv)==1:(O/'review/motion.json').write_text(json.dumps(result,indent=2))
