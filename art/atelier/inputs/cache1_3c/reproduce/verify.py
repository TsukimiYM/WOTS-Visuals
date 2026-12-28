"""Measure the movie crops on the uncompressed plates after motion.py and check.py."""
from media import O,W,D,source,variants,films
from concurrent.futures import ThreadPoolExecutor
from itertools import combinations
import numpy as np
import json,hashlib
def digest(p):
    with p.open('rb') as f:
        h=hashlib.sha256()
        while buf:=f.read(1048576):h.update(buf)
    return h.hexdigest()
def track(job):
    view,v,tier=job
    tag=view+v+str(tier)
    a=np.loadtxt(W/(tag+'.csv'),delimiter=',',skiprows=1)
    box={'side':(32,40,768,488),'high':(144,108,748,508),'ship':(26,48,838,488),'life':(208,118,664,428)}[view]
    def rim(i):
        u=np.asarray(source(tag,i).crop(box),np.int16)
        return np.vstack([u[0],u[-1],u[:,0],u[:,-1]])
    if view=='ship':a=a[:181]
    blank=rim(0)
    peak=max(np.abs(rim(int(j))-blank).max() for j in a[:,0])
    out=dict(crop_edge_delta_max=int(peak))
    if view=='life':
        out['end_equals_blank']=bool(np.array_equal(source(tag,0),source(tag,int(a[-1,0]))))
    if view in ('side','high'):
        heat=a[:,12]
        warm_up=np.diff(heat[heat.argmax():]).max()/heat.max()
        out['largest_step_up_after_peak_pct']=round(float(warm_up*100),3)
        post=heat[a[:,1]>=[.25,.20,.15][tier]]
        out['largest_step_up_in_fade_pct']=round(float(np.diff(post).max()*100/heat.max()),3)
    return tag,out
def compare(i):
    ims={v:np.asarray(source('side'+v+'0',i),np.int16) for v in variants}
    masks={k:abs(im-im[0,0]).max(-1)>30 for k,im in ims.items()}
    pairs={}
    for a,b in combinations(variants,2):
        union=masks[a]|masks[b]
        pairs[a+' vs '+b]=dict(iou=round(float((masks[a]&masks[b]).sum()/union.sum()),4),
              mean_abs_RGB_delta=round(float(abs(ims[a]-ims[b])[union].mean()),3))
    return pairs
if __name__=='__main__':
    movies=json.loads((O/'review/decoded.json').read_text())
    for file,fps,n in films:
        v=movies[file]
        assert v['fps']==fps and v['frames']==n and v['sha256']==digest(D/file)
        assert [i for lo,hi in v['page_ranges'] for i in range(lo,hi+1)]==list(range(n))
    fields=json.loads((O/'review/smoke.json').read_text())
    rolls={}
    for v in variants:
        art=O.parent/('cache1_'+v)/'art'
        assert (art/'roll.rgba').stat().st_size==192*192*1152*4
        rolls[v]=digest(art/'roll.rgba')
        for kind in ['large','medium','small']:
            f=art/'runtime-art'/('muzzle_'+kind+'_512.nfxv')
            assert digest(f)==fields[v+'/'+kind]['sha256']
    assert len(set(rolls.values()))==3 and len(set(x['sha256'] for x in fields.values()))==9
    jobs=[(view,v,tier) for view in ('side','ship','high','life') for v in variants+(['ccc'] if view in ('side','ship') else []) for tier in ([0] if view in ('side','ship') else [1,2] if view=='high' else [0,1,2])]
    with ThreadPoolExecutor(4) as pool:outputs=dict(pool.map(track,jobs))
    comparisons={str(i):compare(i) for i in [41,72,168,198,234]}
    report=dict(roll_sha256=rolls,decoded_frames=sum(m['frames'] for m in movies.values()),source_crops=outputs,large_side_by_frame=comparisons)
    (O/'review/verification.json').write_text(json.dumps(report,indent=2))
    print(json.dumps(report))
