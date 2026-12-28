"""Assemble the review films directly from Unity PNG sequences. No temporal interpolation or image filters."""
from pathlib import Path
import os, subprocess as sp, json, sys
from PIL import Image,ImageDraw,ImageFont
O=Path(__file__).resolve().parents[1];D=O/'delivery';W=O/'work'
D.mkdir(exist_ok=True)
def tool(s):
    local=Path(r'D:\Tools\yt-dlp')/(s+'.exe')
    return os.getenv(s.upper()) or (str(local) if local.exists() else s)
def font(sz,b=False,mono=False):
    return ImageFont.truetype('C:/Windows/Fonts/'+('consola.ttf' if mono else ('msyhbd.ttc' if b else 'msyh.ttc')),sz)
TITLE=font(22,True);LABEL=font(18,True);SMALL=font(16);CODE=font(20,mono=True)
BG='#101923';GOLD='#ffc181';TEXT='#f0f5f8';COOL='#9cc9d8';MUTED='#9daebe'
def source(folder,idx):
    with Image.open(W/folder/f'{idx:04d}.png') as im:return im.convert('RGB')
def header(w,h,title,clock,labels,sub):
    m=Image.new('RGB',(w,h),BG);d=ImageDraw.Draw(m)
    d.rectangle((18,16,22,38),fill=GOLD)
    d.text((36,11),title,font=TITLE,fill=TEXT)
    d.text((w-20,15),clock,anchor='rt',font=CODE,fill=GOLD)
    d.line((18,53,w-18,53),fill='#324351')
    for x,label,col in labels:d.text((x+16,63),label,font=LABEL,fill=col)
    d.text((16,h-29),sub,font=SMALL,fill=MUTED)
    return m
variants=['3c','3cc','3ccc']
order=['ccc']+variants
def caption(v):
    return '1-2ccc' if v=='ccc' else '1-'+v
def row(m,w,y,editions):
    d=ImageDraw.Draw(m)
    for j,v in enumerate(editions):
        d.text((j*(w+4)+16,y),caption(v),font=LABEL,fill=COOL if v=='ccc' else GOLD)
def build(mode,i):
    if mode<3:
        if mode==1:
            w,h=812,440
            pos=(26,48,838,488)
            title='金刚号    /    同一炮位的四种开火效果'
            sub='日间固定镜头    ·    60 fps    ·    左上为 1-2ccc'
            clock=f'1x    {i/60:05.2f} s'
        else:
            w,h=736,448
            pos=(32,40,768,488)
            title='主炮    /    火焰与烟头'
            t=i/240 if i<144 else .60+(i-144)/60
            rate='0.25x' if i<144 else '1x'
            clock=f'{rate}    {1000*t:06.1f} ms'
            sub='前 600 毫秒按四分之一速度播放，随后恢复原速。各栏机位、裁切和曝光相同。'
        m=header(2*w+4,2*h+172,title,clock,[],sub)
        for k in range(2):
            y=94+k*(h+40)
            row(m,w,y-31,order[k*2:k*2+2])
            for j in range(2):
                v=order[k*2+j]
                im=source(('ship' if mode==1 else 'side')+v+'0',i)
                m.paste(im.crop(pos),(j*(w+4),y))
    elif mode==3:
        k=i*4 if i<36 else i+108
        m=header(1820,936,'中小口径    /    原速斜视',f'1x    {i/60:05.2f} s',[],'上排中口径，下排小口径。各自按标称尺寸取景。')
        row(m,604,62,variants)
        for j,v in enumerate(variants):
            for tier in [1,2]:
                m.paste(source('high'+v+str(tier),k).crop((144,108,748,508)),(j*608,94+(tier-1)*404))
    else:
        m=header(1376,1070,'三档烟雾    /    从点火到消散',f'1x    {i/30:05.2f} s',[],'上中下依次为大、中、小口径。固定远景，各档散尽后保留空景。')
        row(m,456,62,variants)
        for j,v in enumerate(variants):
            for tier,end in enumerate([368,224,162]):
                m.paste(source('life'+v+str(tier),min(i,end)).crop((208,118,664,428)),(460*j,94+tier*314))
    return m
films=[('01_Kongo_1x.mp4',60,181),('02_Flame_to_smoke.mp4',60,235),('03_Medium_Small.mp4',60,93),('04_Full_life.mp4',30,369)]
def encode(mode):
    name,fps,n=films[mode-1]
    im=build(mode,0)
    p=sp.Popen([tool('ffmpeg'),'-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s',f'{im.width}x{im.height}','-r',str(fps),'-i','pipe:0','-an','-c:v','libx264','-threads','5','-preset','fast','-crf','12','-vf','scale=out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-movflags','+faststart',str(D/name)],stdin=sp.PIPE)
    for i in range(n):p.stdin.write((im if not i else build(mode,i)).tobytes())
    p.stdin.close();assert p.wait()==0
    print(name,n,flush=True)
def compare():
    w,h=446,284
    frames=[(23,'96 ms'),(41,'171 ms'),(64,'267 ms'),(89,'371 ms'),(168,'1.00 s'),(211,'1.72 s')]
    m=header(4*w+12,132+len(frames)*(h+3),'主炮    /    火焰细节与烟冠翻卷','CACHE  1-3',[],'固定侧视。每行四格使用相同裁切，左上角为点火后的时间。')
    row(m,w,62,order)
    for r,(i,label) in enumerate(frames):
        y=94+r*(h+3)
        for j,v in enumerate(order):
            im=source('side'+v+'0',i)
            box=(305,147,751,431) if i<=41 else (180,107,730,457) if i<=89 else (37,43,729,484)
            cut=im.crop(box)
            if cut.size!=(w,h):cut=cut.resize((w,h),Image.Resampling.LANCZOS)
            m.paste(cut,(j*(w+4),y))
        d=ImageDraw.Draw(m)
        d.rounded_rectangle((7,y+6,83,y+32),4,fill=BG)
        d.text((13,y+8),label,font=SMALL,fill=TEXT)
    m.save(D/'00_Fire_detail.png')
    # One unchanged-scale comparison to retain the actual 2c baseline.
    names=['2c']+variants
    m=header(4*w+12,132+3*(h+3),'从 1-2c 到 1-3    /    同机位细节','CACHE  1-3',[],'三行分别取点火后的 125、225 和 300 毫秒。')
    row(m,w,62,names)
    for r,i in enumerate([30,54,72]):
        for j,v in enumerate(names):
            im=source('side'+v+'0',i).crop((195,105,753,461)).resize((w,h),Image.Resampling.LANCZOS)
            m.paste(im,(j*(w+4),94+r*(h+3)))
    m.save(D/'05_From_1-2c.png')
if __name__=='__main__':
    for num in (list(map(int,sys.argv[1:])) or [0,1,2,3,4]):
        if not num:compare()
        else:encode(num)
