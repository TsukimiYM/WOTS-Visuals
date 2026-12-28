"""Decode the delivered movies, compare to the intended cuts, and lay out each frame for inspection."""
from media import O,D,W,films,tool,build
from PIL import Image,ImageDraw,ImageFont
import subprocess as sp
import numpy as np
from pathlib import Path
import json,hashlib,sys
q=W/'qc';q.mkdir(exist_ok=True,parents=True)
def layout(mode,i):
    if mode==1:return 5,7,322,208
    if mode==2:return 4,7,368,232
    if mode==3:return 4,6,390,203
    return (5,9,302,188) if i<225 else (5,14,302,76)
def regions(im,mode,i):
    if mode==1:
        return [im.crop((j*816+42,k*480+112,j*816+540,k*480+418)) for k in range(2) for j in range(2)],2
    if mode==2:
        return [im.crop((j*740+4,k*488+96,j*740+704,k*488+534)) for k in range(2) for j in range(2)],2
    if mode==3:
        return [im.crop((j*608+48,k*404+120,j*608+552,k*404+480)) for k in range(2) for j in range(3)],3
    return [im.crop((j*460+38,k*314+108,j*460+418,k*314+392)) for k in range(3 if i<225 else 1) for j in range(3)],3
def check(mode):
    name,r,n=films[mode-1]
    file=D/name
    data=json.loads(sp.check_output([tool('ffprobe'),'-v','error','-show_streams','-of','json',str(file)]))
    assert len(data['streams'])==1
    s=data['streams'][0];w,h=s['width'],s['height']
    assert s['codec_type']=='video' and s['avg_frame_rate']==str(r)+'/1' and int(s['nb_frames'])==n
    p=sp.Popen([tool('ffmpeg'),'-v','error','-xerror','-i',str(file),'-pix_fmt','rgb24','-f','rawvideo','pipe:1'],stdout=sp.PIPE)
    rows=[];i=0;page=0;errors=[]
    while i<n:
        first=i
        cols,lines,cw,ch=layout(mode,i)
        sheet=Image.new('RGB',(cols*cw,min(lines,(n-i+cols-1)//cols)*ch),'#14222d')
        draw=ImageDraw.Draw(sheet)
        for k in range(lines*cols):
            if i>=n:break
            raw=p.stdout.read(w*h*3)
            assert len(raw)==w*h*3
            im=Image.frombytes('RGB',(w,h),raw)
            # Check every delivered frame against its timed source at quarter scale.
            ref=build(mode,i)
            small=(w//4,h//4)
            a,b=[np.asarray(x.resize(small,Image.Resampling.BOX),np.int16) for x in (im,ref)]
            diff=abs(a-b); errors.append(float(diff.mean()))
            x,y=k%cols*cw,k//cols*ch
            tiles,ncol=regions(im,mode,i)
            dx=(cw-4)//ncol;dy=(ch-4)//(len(tiles)//ncol)
            for j,t in enumerate(tiles):
                t.thumbnail((dx-1,dy-1),Image.Resampling.LANCZOS)
                sheet.paste(t,(x+j%ncol*dx+(dx-t.width)//2,y+j//ncol*dy+(dy-t.height)//2))
            draw.text((x+1,y+1),str(i),fill='white',stroke_width=1,stroke_fill='black')
            if i in [10,n//2,n-1]:im.save(q/f'full{mode}_{i}.png')
            i+=1
        page+=1
        sheet.save(q/f'{mode}_{page}.jpg',quality=94,subsampling=0)
        rows.append([first,i-1])
    assert not p.stdout.read(1) and p.wait()==0
    assert max(errors)<4
    return dict(width=w,height=h,fps=r,frames=n,sha256=hashlib.sha256(file.read_bytes()).hexdigest(),mean_RGB_error_1_4=round(float(np.mean(errors)),3),max_frame_RGB_error_1_4=round(max(errors),3),page_ranges=rows)
if __name__=='__main__':
    results={}
    for m in range(1,5):
        results[films[m-1][0]]=check(m)
        print(m,results[films[m-1][0]],flush=True)
    (O/'review/decoded.json').write_text(json.dumps(results,indent=2))
