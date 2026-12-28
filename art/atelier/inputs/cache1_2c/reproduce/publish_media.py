"""D:/Tools/yt-dlp ffmpeg: compare actual decoded FFV1 frames to the source RGB,
then expose browsable all-frame thumbnails/ROI crops. A = 1_1, B = sculpted 1_2c."""
import sys,subprocess as sp,json,hashlib,math,os
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import numpy as np
O=Path(__file__).resolve().parents[1];V=O/'review';P=V/'proof';D=O/'delivery';P.mkdir(parents=True,exist_ok=True)
FF='D:/Tools/yt-dlp/ffmpeg.exe';FP='D:/Tools/yt-dlp/ffprobe.exe';W,H=720,404;fps=24
def fm(sz):return ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',sz)
F1,F2=fm(18),fm(15)
def rd(tile,side,g,i,pilot=False):
 return Image.open(V/('pilotframes' if pilot else 'frames')/(str(tile)+side)/g/f'{i:04d}.png').convert('RGB')
def pair(t,g,i,pilot=False):
 out=Image.new('RGB',(2*W,H));out.paste(rd(t,'A',g,i,pilot));out.paste(rd(t,'B',g,i,pilot),(W,0));return out
def smallpilot():
 gd=P/'pilot';gd.mkdir(exist_ok=True)
 for t in (512,256):
  for name in (['artship0','artship1','artship2','artplate0_0','artplate0_1','artplate1_0','artplate2_0'] if t==512 else ['artplate0_0','artplate1_0','artplate2_0']):
   pg=Image.new('RGB',(824,3*116),'#101923');dr=ImageDraw.Draw(pg)
   for i in range(9):
    xx= i%3*274; yy=i//3*116;pg.paste(pair(t,name,i,True).resize((272,94)),(xx,yy+18));dr.text((xx+3,yy+2),f'{t} {name} #{i}',fill='#ebd9b8')
   pg.save(gd/f'{t}_{name}.jpg',quality=92)
def pstart(path,size,loss=False):
 w,h=size;opts=(['-c:v','ffv1','-level','3','-coder','1','-context','1','-g','12','-pix_fmt','bgr0','-threads','4'] if loss else ['-c:v','libx264','-preset','medium','-crf','19','-threads','4','-pix_fmt','yuv420p','-movflags','+faststart'])
 return sp.Popen([FF,'-v','error','-y','-f','rawvideo','-pixel_format','rgb24','-video_size',f'{w}x{h}','-framerate','24','-i','pipe:0','-an',*opts,str(path)],stdin=sp.PIPE)
def end(p):p.stdin.close();assert p.wait()==0
def sequence():
 out=[]
 for t in (512,256):
  ag=V/'frames'/f'{t}A';bg=V/'frames'/f'{t}B';ng=lambda q:sorted(i.name for i in q.iterdir() if i.is_dir())
  assert ng(ag)==ng(bg)
  for g in ng(ag):
   aa=sorted((ag/g).glob('*.png'));bb=sorted((bg/g).glob('*.png'))
   assert [x.name for x in aa]==[x.name for x in bb]
   n=len(aa);exp=57 if g.startswith('artship') else 32 if g.startswith('artplate') else 73 if g.startswith('worldorbit') else 121 if g=='worldlife' else 14 if g.startswith('ignite') else 301 if g=='life' else 85 if g=='orbit' else 55 if g in ('nearfar','contact') else 8 if g.startswith('anchors') else 2 if g.startswith('oracle') else 10
   assert n==exp,(t,g,n,exp)
   out.extend([[t,g,i] for i in range(n)])
 return out
def master(seq):
 s=pstart(V/'Cache1_2c_Comparison_Lossless.mkv',(2*W,H),True)
 for t,g,i in seq:s.stdin.write(pair(t,g,i).tobytes())
 end(s);(V/'index.json').write_text(json.dumps(seq,separators=(',',':')))
def strip(im,caption,tag):
 out=Image.new('RGB',(1280,432),'#101824');u=im.resize((1280,360),Image.Resampling.LANCZOS);out.paste(u,(0,35));d=ImageDraw.Draw(out);
 d.rectangle((0,0,5,34),fill='#718bab');d.rectangle((640,0,645,34),fill='#f6a14f')
 d.text((11,3),'A   Cache1_1  |  固定三维基线',font=F1,fill='#d4e1ed');d.text((652,3),'B   Cache1_2c  |  火团轮廓与边缘',font=F1,fill='#ffd0a3');d.line((639,35,639,394),fill='#728091',width=1)
 d.text((12,399),caption,font=F2,fill='#f1e6ce');d.text((900,399),tag,font=F2,fill='#c7d3dd');return out
def preview(name,seq):
 p=pstart(D/name,(1280,432));total=0
 for t,g,inds,hold,caption,tag in seq:
  for i in inds:
   b=strip(pair(t,g,i),caption,tag(i) if callable(tag) else tag).tobytes()
   for k in range(hold):p.stdin.write(b);total+=1
 end(p);path=D/name;meta=json.loads(sp.check_output([FP,'-v','error','-count_frames','-show_entries','stream=codec_name,codec_type,width,height,nb_read_frames,duration','-of','json',str(path)]))
 assert [s['codec_type'] for s in meta['streams']]==['video'] and int(meta['streams'][0]['nb_read_frames'])==total and path.stat().st_size<20*2**20
 return {'file':name,'bytes':path.stat().st_size,'frames':total,'info':meta}
def previews():
 q=[]
 # Open with a readable broadside rather than a very wide establishing shot.
 for j,lens in enumerate(('舰艏斜看','近侧面','俯视')):
  q.append((512,f'artship{j}',range(57),1,'金刚号 · '+lens+' · 相同距离 / 尺度 / 事件','60 Hz 原素材 · 2.5 倍慢放'))
 q.append((512,'life',range(301),1,'金刚号 · 从亮芯到尾烟消失','完整原速 · 24 fps'))
 q.append((512,'worldlife',range(121),1,'金刚号 · 一处视觉挂点的烟火交接',lambda i:f'连续 4 ms 间隔 · {i*4} ms'))
 a=preview('01_Kongo_Cache1_1_vs_1_2c.mp4',q)
 q=[]
 for j,ms in enumerate((25,45,55,115,180,320)):
  q.append((512,'worldorbit'+str(j),range(73),2,'单一挂点、火焰年龄冻结 · 摄影机完整绕一圈',lambda i,m=ms:f'{m} ms   /   {i*5}°'))
 b=preview('02_Cache1_2c_Frozen_360_AB.mp4',q)
 q=[]
 for t in (512,256):
  for k,sz in enumerate(('大','中','小')):
   for j,bg in enumerate(('深色','浅色')):
    q.append((t,f'artplate{k}_{j}',range(32),1,('HQ' if t==512 else 'Low')+' · '+sz+' · '+bg+'背景 · 烟火分层','同视角，同一采样时刻'))
 for g,caption in [('nearfar','前后分离：远火与近烟'),('contact','相交：转至相反方向')]:
  q.append((512,g,range(55),1,caption,'按摄像机空间深度顺序绘制'))
 c=preview('03_Cache1_2c_Tiers_Edges_AB.mp4',q)
 (P/'videos.json').write_text(json.dumps([a,b,c],indent=1,ensure_ascii=False))
def inspect(seq):
 out=P/'sheets';keys=P/'keys';out.mkdir(exist_ok=True);keys.mkdir(exist_ok=True)
 path=V/'Cache1_2c_Comparison_Lossless.mkv'
 p=sp.Popen([FF,'-v','error','-xerror','-i',str(path),'-fps_mode','passthrough','-an','-f','rawvideo','-pix_fmt','rgb24','pipe:1'],stdout=sp.PIPE)
 bufsize=2*W*H*3;page=None;index=0;last=None;pages=[];tail=[];hlogs={};centers={};hold={};water={};metrics=[]
 for n,(t,g,i) in enumerate(seq):
  b=p.stdout.read(bufsize);assert len(b)==bufsize
  expected=pair(t,g,i);assert expected.tobytes()==b,(t,g,i)
  src=Image.frombytes('RGB',(W*2,H),b);a=src.crop((0,0,W,H));cand=src.crop((W,0,W*2,H))
  if g.startswith('artplate'):cat=('HQ' if t==512 else 'Low')+'_plate'
  elif g.startswith('artship'):cat='Kongo_three'
  elif g.startswith('worldorbit'):cat=g
  elif g.startswith('worldlife'):cat='transition'
  elif g=='life':cat='full_life'
  elif g.startswith('anchors'):cat=('HQ' if t==512 else 'Low')+'_anchors'
  elif g.startswith('ignite'):cat='onset'
  elif g in ('nearfar','contact','orbit'):cat=g
  else:cat='controls'
  if cat!=last or index>=36:
   if page is not None:page.save(out/pages[-1],quality=90)
   page=Image.new('RGB',(6*164,6*110),'#111923');draw=ImageDraw.Draw(page);index=0;last=cat;pages.append(f'{len(pages)+1:02}_{cat}.jpg')
  xx=index%6*164;yy=index//6*110;page.paste(cand.resize((162,91),Image.Resampling.LANCZOS),(xx,yy+16));draw.text((xx+2,yy+1),f'{t}/{g} {i}',fill='#e8d3ac');index+=1
  keep=(t==512 and ((g in ('artship0','artship2') and i in (3,7,12,18,26)) or (g in ('artplate0_0','artplate0_1') and i in (8,12,16,20,23)) or (g in ('worldorbit2','worldorbit3','worldorbit4') and i in (0,18,36,54,72)) or (g in ('nearfar','contact') and i in (0,28,54)) or (g=='worldlife' and i in (4,13,22,39,60,94)))) or (t==256 and g in ('artplate1_1','artplate2_0') and i in (8,13,18))
  if keep:src.save(keys/f'{t}_{g}_{i:04}.png',compress_level=6)
  ar=np.asarray(a,dtype=np.int16);br=np.asarray(cand,dtype=np.int16);delta=np.abs(ar-br)
  if t==512 and g=='life' and i>=30:tail.append(bool(np.array_equal(ar,br)))
  if t==512 and g.startswith('worldorbit'):
   if i==0:hold[g]=br
   elif i==72:centers[g]=float(np.abs(br-hold[g]).mean())
  if t==512 and g in ('water0','water1'):water[g+str(i)]=hashlib.sha256(br[295:337,305:385].tobytes()).hexdigest()
  if g.endswith('_0') and g.startswith('artplate'):
   rx=[]
   for im in (ar,br):
    bg=im[0,0];m=np.max(np.abs(im-bg),axis=2)>19;h=(im[:,:,0]-im[:,:,2]>38)&(im[:,:,0]>120)
    hi=(im[:,:,0]>194)&(im[:,:,1]>142)&(im[:,:,0]-im[:,:,2]>18);ys,xs=np.where(m)
    rx.append([int(m.sum()),int(h.sum()),int(hi.sum()),[int(xs.min()),int(xs.max()),int(ys.min()),int(ys.max())] if xs.size else []])
   metrics.append([t,g,i,rx])
 if page:page.save(out/pages[-1],quality=90)
 assert not p.stdout.read(1) and p.wait()==0
 data={'frames':len(seq),'equal_to_unity_rgb':True,'ffmpeg':FF,'baseline':'frozen local 1_1','candidate':'1_2c','late_1.25_s_identical':sum(tail),'late_total':len(tail),'frozen_view_seam_rgb_mae_of_255':centers,'sea_roi_xyxy':[305,295,385,337],'no_added_sea_surface_frames':sum(water['water0'+str(i)]==water['water1'+str(i)] for i in range(10)),'pages':pages,'artplates_metric_key':'threshold19 silhouette pixels / warm pixels / highlights / bbox; A then B','artplates':metrics}
 (P/'decoded.json').write_text(json.dumps(data,separators=(',',':')));assert len(tail)==271 and all(tail),('late smoke changed',len(tail)-sum(tail))
 assert data['no_added_sea_surface_frames']==10 and max(centers.values())<.15
 print('All',len(seq),'pairs roundtripped against true renderer RGB; late smoke',sum(tail),'of',len(tail))
if __name__=='__main__':
 if 'pilot' in sys.argv:smallpilot();sys.exit()
 seq=sequence()
 if 'master' in sys.argv or 'all' in sys.argv:master(seq)
 if 'previews' in sys.argv or 'all' in sys.argv:previews()
 if 'inspect' in sys.argv or 'all' in sys.argv:inspect(seq)
