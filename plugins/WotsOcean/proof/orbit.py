"""Measure only the difference from an identical no-wake render."""
from pathlib import Path
from PIL import Image
import numpy as np
import subprocess as sp
import json
root=Path(__file__).resolve().parents[1]
frames=root/'obj/orbit-after'
def rgb(name):
    with Image.open(frames/name) as im:
        return np.asarray(im.convert('RGB'),dtype=np.int16)
area=[]
for n in range(144):
    p=f'{n:04d}'
    diff=np.abs(rgb(p+'.png')-rgb(p+'-base.png')).max(axis=2)
    area.append(int((diff>=12).sum()))
assert min(area)>100 and area[1:72]==area[143:72:-1]
# A 0.69-degree step. At frames 60/84 the turn is 41.4 degrees.
assert max(abs(area[i]-area[i-1])/area[i-1] for i in [60,61,84,85])<.08
report=dict(relative_degrees_per_step=.69,turn_frame=72,pixels_ge12=area,
            crossings={n:area[n-1:n+2] for n in [60,84]})
(root/'obj/orbit.json').write_text(json.dumps(report,indent=2))
print('PASS: 144 visible frames, symmetric return.',min(area),max(area),report['crossings'])
font="C\\:/Windows/Fonts/msyh.ttc"
def tag(s,x,y,size,c='e8f3f6'):
    return f"drawtext=fontfile='{font}':text='{s}':fontsize={size}:fontcolor=0x{c}:x='{x}':y={y}"
fx=['pad=960:672:0:56:color=0x0c1923',
    tag('船首航迹   /   相机相对转角',24,12,23),
    tag('Unity 离线渲染    ·    合成 V 形测试遮罩','w-tw-24',16,18,'aac4cf'),
    'drawbox=x=48:y=621:w=864:h=2:color=0x678595:t=fill',
    'drawbox=x=767:y=607:w=2:h=26:color=0xffb26a:t=fill',
    tag('0°',42,636,18),tag('41.4°',745,636,18,'ffb26a'),tag('49.68°',876,636,18),
    tag('●','48+12*min(n,144-n)-tw/2',608,23,'63f3cd')]
sp.run(['ffmpeg','-v','error','-y','-framerate','24','-i',str(frames/'%04d.png'),'-vf',','.join(fx),
        '-an','-c:v','libx264','-preset','fast','-crf','15','-pix_fmt','yuv420p','-movflags','+faststart',
        '-frames:v','144',str(root/'dist/WotsOcean-0.4.1-orbit.mp4')],check=True)
