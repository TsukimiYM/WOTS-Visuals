"""Game artwork only: rebuild the three accepted legacy flipbook families from transparent RGBA frames.
Adapted from the author's V9 and V10 atlas.py (same pixel operations and camera layout).
No game model, scene, physical simulation, or gameplay data are needed by this packer.
"""
import argparse, hashlib, io, json, math
import numpy as np
from pathlib import Path
from PIL import Image
root=Path(__file__).resolve().parents[2]
accepted=root/'assets'/'Flipbooks'
count={'Bomb':276,'Shell':216,'Heavy':288}
def camera(ev):
    x,y,d={'Bomb':(0,18.6,169),'Shell':(0,9.9,115),'Heavy':(5.6,20,161)}[ev]
    pitch,yaw=np.deg2rad([18.8,-9])
    a=-x*math.cos(yaw)
    b=-x*math.sin(yaw)*math.sin(pitch)-y*math.cos(pitch)
    depth=d-x*math.sin(yaw)*math.cos(pitch)+y*math.sin(pitch)
    size=depth*math.tan(math.radians(15))*2*1024/1026
    return dict(pivotUV_bottomLeft=[.5+a/size,.5+b/size],widthAtOriginM=size,
                yawDeg=-9,pitchDeg=18.8,verticalFovDegBeforeCrop=30,distanceToAimM=d,aimM=[x,y,0])
def pack(ev, matte, out, check, selected):
    src=matte/ev
    folder=(accepted if check else out)/ev
    if not check:
        folder.mkdir(exist_ok=True,parents=True)
    frames=count[ev]
    sheets=[]; metrics=[]
    tile=512;cols=8;rows=4
    for base in range(0,frames,32):
        if selected is not None and base//32!=selected:continue
        name=f'{ev}_{base//32:02}.png'
        sheet=np.zeros((tile*rows,tile*cols,4),'u1')
        for i in range(min(32,frames-base)):
            frame=np.fromfile(src/f'{base+i:04d}.rgba','u1').reshape(1024,1024,4)[::-1]
            # Box-filter premultiplied sRGB channels, then store straight colour.
            buf=frame[::2,::2].astype('f')+frame[1::2,::2]+frame[::2,1::2]+frame[1::2,1::2]
            a=buf[:,:,3]
            rgb=buf[:,:,:3]*255/np.maximum(a[:,:,None],1)
            a=np.rint(a*.25)
            # Extrude two pixels into the invisible edge before bilinear sampling.
            valid=a>0
            ys,xs=np.nonzero(valid)
            margin=min(ys.min(),xs.min(),511-ys.max(),511-xs.max()) if len(xs) else 512
            metrics.append((base+i,int(margin),int(a.max()),int(a.sum())))
            for _ in range(2):
                m=valid.copy()
                for axis,shift in [(0,-1),(0,1),(1,1),(1,-1)]:
                    grow=np.roll(valid,shift,axis)&~m
                    rgb[grow]=np.roll(rgb,shift,axis)[grow]
                    m|=grow
                valid=m
            j,k=divmod(i,cols)
            sub=sheet[j*512:(j+1)*512,k*512:(k+1)*512]
            sub[:,:,:3]=np.clip(rgb+.5,0,255).astype('u1');sub[:,:,3]=a.astype('u1')
        encoded=io.BytesIO()
        Image.fromarray(sheet).save(encoded,format='PNG',compress_level=4)
        if check:
            stored=folder/name
            if not np.array_equal(sheet,np.asarray(Image.open(stored))):
                raise ValueError('Pixel mismatch: '+name)
            same=hashlib.sha256(encoded.getvalue()).digest()==hashlib.sha256(stored.read_bytes()).digest()
            print(ev,name,'pixels MATCH; exact PNG bytes:',same,flush=True)
        else:
            dest=folder/name
            if dest.exists():raise FileExistsError(dest)
            dest.write_bytes(encoded.getvalue())
            assert np.array_equal(sheet,np.asarray(Image.open(dest)))
            print(ev,base,'margin',min(k[1] for k in metrics),'alphaSum',metrics[-1][-1],flush=True)
        sheets.append(dict(file=name,firstFrame=base,used=min(32,frames-base)))
    if selected is not None:return
    data=dict(id=ev,format='sRGB RGBA8 straight alpha',order='top-left, rows left to right',
              frameSize=512,columns=8,rows=4,frameCount=frames,firstCell=0,fps=24,
              sampleSeconds=[round(i/24,6) for i in range(frames)],loop=False,
              end='hide after last frame',camera=camera(ev),lighting='baked, daylight',
              sheets=sheets,minMarginPixels=min(k[1] for k in metrics))
    assert data['minMarginPixels']>=3 and max(k[2] for k in metrics)>240
    if check:
        if data!=json.loads((folder/'layout.json').read_text(encoding='utf-8')):
            raise ValueError('Layout mismatch: '+ev)
        print(ev,'layout MATCH',flush=True)
    else:
        with (folder/'layout.json').open('x',encoding='utf-8') as f:
            json.dump(data,f,indent=2)

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('event',choices=list(count))
    p.add_argument('--matte-root',type=Path,required=True,help='Folder containing the requested family of saved transparent RGBA frames')
    p.add_argument('--out',type=Path,default=root/'obj'/'legacy-flipbooks'/'Flipbooks')
    p.add_argument('--check',action='store_true',help='Compare with the tracked accepted artwork without writing')
    p.add_argument('--page',type=int,help='Check one zero-based atlas page (only valid in check mode)')
    arg=p.parse_args()
    if arg.page is not None and (not arg.check or not 0<=arg.page<(count[arg.event]+31)//32):
        p.error('--page requires --check and a valid page index')
    if not arg.check:
        out=arg.out.resolve()
        safe=(root/'obj'/'legacy-flipbooks').resolve()
        if out!=safe and safe not in out.parents:p.error('--out must stay under obj/legacy-flipbooks')
        if (out/arg.event).exists():p.error('Output family already exists; use another empty subfolder')
    pack(arg.event,arg.matte_root.resolve(),arg.out.resolve(),arg.check,arg.page)
