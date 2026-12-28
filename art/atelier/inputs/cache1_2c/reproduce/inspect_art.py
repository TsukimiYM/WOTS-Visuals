"""Contact sheet from decoded master; never use separately rescaled A/B crops.
Reporting numbers below supplement, not substitute for, artist visual review."""
import json, math,hashlib,csv,collections
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import numpy as np
O=Path(__file__).resolve().parents[1];V=O/'review';P=V/'proof';D=O/'delivery'
def font(k):return ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',k)
def poster():
 w,h=1000,968;canvas=Image.new('RGB',(w,h),'#101a25');dr=ImageDraw.Draw(canvas)
 dr.text((22,12),'CACHE1   /   轮廓与边缘',font=font(26),fill='#f5ddbd');dr.text((23,50),'冻结相同事件，裁切完全一致；未单独放大、锐化或调色。',font=font(16),fill='#bac9d1')
 dr.text((204,79),'A　Cache1_1',font=font(18),fill='#c6d9e8');dr.text((637,79),'B　Cache1_2c',font=font(18),fill='#ffc589')
 keep=[(8,'50 ms · 起焰'),(12,'96 ms · 亮肩'),(16,'155 ms · 褶层'),(23,'340 ms · 暗边')]
 for j,(i,txt) in enumerate(keep):
  im=Image.open(P/'keys'/f'512_artplate0_1_{i:04}.png').convert('RGB')
  A,B=im.crop((0,0,720,404)),im.crop((720,0,1440,404));aa,bb=np.asarray(A,dtype='i2'),np.asarray(B,dtype='i2')
  ma=np.max(np.abs(aa-aa[0,0]),axis=-1)>19;mb=np.max(np.abs(bb-bb[0,0]),axis=-1)>19
  yy,xx=np.where(ma|mb);lo=np.array([np.quantile(xx,.002),np.quantile(yy,.002)]);hi=np.array([np.quantile(xx,.998),np.quantile(yy,.998)])
  cent=(lo+hi)/2;stride=max((hi[1]-lo[1])*1.19,(hi[0]-lo[0])*1.19/2.);box=(int(cent[0]-stride),int(cent[1]-.5*stride),int(cent[0]+stride),int(cent[1]+.5*stride))
  y=112+j*208;canvas.paste(A.crop(box).resize((404,202),Image.Resampling.LANCZOS),(131,y));canvas.paste(B.crop(box).resize((404,202),Image.Resampling.LANCZOS),(551,y))
  dr.text((14,y+83),txt.split(' · ')[0],font=font(18),fill='#faf3e2');dr.text((14,y+112),txt.split(' · ')[1],font=font(15),fill='#9faaac')
 dr.text((25,944),'Unity 5.6.6f2 / D3D11　·　HQ 单挂点　·　背景只用于读轮廓',font=font(13),fill='#9faeb7');canvas.save(D/'00_Cache1_2c_轮廓对照.png',optimize=True)
def oracle():
 def get(side,g,i):
  return np.asarray(Image.open(V/'frames'/('512'+side)/g/f'{i:04}.png').convert('RGB'),dtype=float)/255
 def score(side,rev):
  # Two backgrounds recover transmittance. The separated effects can then be
  # composed from their authentic premultiplied colors as a depth-order oracle.
  def layer(k):
   m=get(side,f'oracle{rev}_{k}',0);a=get(side,f'oracle{rev}_{k}',1);bg=get(side,f'oracle{rev}_0',1)
   trans=np.clip(np.mean((a-m)/np.maximum(bg,1/255),axis=2,keepdims=True),0,1);return m,trans
  hot,th=layer(1);cool,tc=layer(2);both=get(side,f'oracle{rev}_3',0)
  near,tn,far=(cool,tc,hot) if rev==0 else (hot,th,cool)
  ft=th if rev==0 else tc
  forward=near+tn*far;reverse=far+ft*near
  ov=((1-th[:,:,0])>.08)&((1-tc[:,:,0])>.08)&(np.max(abs(forward-reverse),axis=-1)>.025)
  return {'n':int(ov.sum()),'forward_mae255':float(255*np.abs(both-forward)[ov].mean()),'reversed_mae255':float(255*np.abs(both-reverse)[ov].mean())}
 out={s:[score(s,r) for r in (0,1)] for s in 'AB'};(P/'occlusion.json').write_text(json.dumps(out,indent=2));print('correct alpha order:',out)
def bench():
 f=P/'camera-gpu.csv'
 if not f.exists():return
 agg=collections.defaultdict(list);bad=collections.Counter()
 for row in csv.DictReader(f.open()):
  if row['status']!='ok':bad[row['status']]+=1;continue
  agg[(row['tile'],row['instances'],row['age'],row['version'])].append(float(row['ms']))
 out={'rejected':dict(bad),'scene':'720x404, near-side Kongo/static ocean: complete Camera.Render GPU interval, not game FPS; 2 ABBA blocks/side, warm up 7 per scene, 15 usable requested per block.','medians':[]}
 for t,n,a in sorted(set(k[:3] for k in agg),reverse=True):
  old,new=[agg[(t,n,a,v)] for v in 'AB']
  A=np.median(old);B=np.median(new)
  out['medians'].append({'tile':t,'n':n,'age':a,'samples':[len(old),len(new)],'A_ms':round(float(A),4),'B_ms':round(float(B),4),'delta_pct':round(float((B/A-1)*100),2),'A_iqr':[round(float(x),3) for x in np.percentile(old,(25,75))],'B_iqr':[round(float(x),3) for x in np.percentile(new,(25,75))]})
 (P/'gpu-median-exploratory.json').write_text(json.dumps(out,indent=2));print('timed scenes:',[(k['tile'],k['n'],k['age'],k['delta_pct']) for k in out['medians']])
if __name__=='__main__':
 import sys
 if 'bench' in sys.argv:bench()
 else:poster();oracle();bench()
