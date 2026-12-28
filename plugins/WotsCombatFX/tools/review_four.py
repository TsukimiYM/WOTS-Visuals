"""Decode every final preview with the requested D: ffmpeg. Keep ROI/difference evidence and all-frame contact sheets."""
from pathlib import Path
import sys,os,json,hashlib,subprocess,statistics,csv
from PIL import Image,ImageDraw,ImageFont,ImageOps,ImageChops
import numpy as np
r=Path(__file__).resolve().parents[1]; work=r/'obj/FourStore/cache1_3c/work'; dest=r/'delivery'; proof=dest/'proof';scratch=r/'obj/four-media';scratch.mkdir(parents=True,exist_ok=True)
ff=Path('D:/Tools/yt-dlp/ffmpeg.exe'); fp=ff.with_name('ffprobe.exe'); assert ff.exists()
tags=['2ccc','3c','3cc','3ccc'];tiers=['512','256']
fontpath=Path(os.environ.get('WINDIR',r'C:\Windows'))/'Fonts/segoeui.ttf'
def font(n):return ImageFont.truetype(str(fontpath),n) if fontpath.exists() else ImageFont.load_default()
labels=font(16)
def h(p):
 sh=hashlib.sha256()
 with p.open('rb') as f:
  for b in iter(lambda:f.read(1<<20),b''):sh.update(b)
 return sh.hexdigest()
def stamp(im,text,where=(5,5),fo=None):
 d=ImageDraw.Draw(im);x,y=where;ft=fo or labels;box=d.textbbox((x,y),text,font=ft);d.rectangle((box[0]-3,box[1]-2,box[2]+3,box[3]+2),fill=(16,19,27));d.text((x,y),text,font=ft,fill=(248,249,249))
def arr(p):
 with Image.open(p) as im:return np.asarray(im.convert('RGB'))
def encode_grid(name,streams,cols,tw,th,fps):
 n=min(len(files) for label,files in streams);rows=(len(streams)+cols-1)//cols; W=cols*tw;H=rows*th;path=dest/name
 cmd=[str(ff),'-hide_banner','-loglevel','error','-nostdin','-y','-f','rawvideo','-pixel_format','rgb24','-video_size',f'{W}x{H}','-framerate',str(fps),'-i','pipe:0','-an','-c:v','libx264','-threads','4','-preset','veryfast','-crf','15','-pix_fmt','yuv420p','-movflags','+faststart',str(path)]
 proc=subprocess.Popen(cmd,stdin=subprocess.PIPE)
 for i in range(n):
  frame=Image.new('RGB',(W,H))
  for k,(tag,files) in enumerate(streams):
   with Image.open(files[i]) as im:frame.paste(im.convert('RGB').resize((tw,th),Image.Resampling.LANCZOS),(k%cols*tw,k//cols*th))
   stamp(frame,tag,(k%cols*tw+8,k//cols*th+8),font(16 if tw>400 else 12))
  proc.stdin.write(frame.tobytes())
 proc.stdin.close();assert proc.wait()==0
 decoded=scratch/path.stem;decoded.mkdir(exist_ok=True);subprocess.run([str(ff),'-hide_banner','-loglevel','error','-nostdin','-y','-i',str(path),'-map','0:v:0','-fps_mode','passthrough','-threads','3',str(decoded/'%04d.png')],check=True)
 seq=sorted(decoded.glob('*.png'));assert len(seq)==n
 info=json.loads(subprocess.check_output([str(fp),'-v','error','-select_streams','v:0','-show_entries','stream=width,height,nb_frames,r_frame_rate:format=duration','-of','json',str(path)]))
 return dict(file=name,sha256=h(path),decoded_frames=n,fps=fps,seconds=float(info['format']['duration']),geometry=[W,H],source_order=[x[0] for x in streams])
def frames(name):return sorted((work/name).glob('*.png'))
def contact(paths,target,cols=6,rows=5,sz=(215,132),mode='full'):
 target.mkdir(parents=True,exist_ok=True)
 for j in range(0,len(paths),cols*rows):
  part=paths[j:j+cols*rows];sheet=Image.new('RGB',(sz[0]*cols,(sz[1]+15)*((len(part)+cols-1)//cols)),(23,25,30));d=ImageDraw.Draw(sheet)
  for k,p in enumerate(part):
   with Image.open(p) as image:
    im=image.convert('RGB')
    if mode=='roi':
     w,h=im.size;im=im.crop((int(w*.20),int(h*.17),int(w*.80),int(h*.83)))
    thumb=ImageOps.contain(im,sz,Image.Resampling.LANCZOS);x=(k%cols)*sz[0];y=(k//cols)*(sz[1]+15);sheet.paste(thumb,(x+(sz[0]-thumb.width)//2,y));d.text((x+3,y+sz[1]),str(p.stem),fill=(224,231,239),font=font(11))
  sheet.save(target/('frames-%04d-%04d.jpg'%(j,j+len(part)-1)),quality=92,optimize=True)
videos=[]
videos.append(encode_grid('01_Kongo_four_styles_1x.mp4',[(s,frames('pack512-'+s+'-kongo')) for s in tags],2,648,406,30))
videos.append(encode_grid('02_Three_sizes_fire_to_smoke_1x.mp4',[(s+' | '+size,frames('pack512-'+s+'-side'+str(i))) for i,size in enumerate(['large','medium','small']) for s in tags],4,352,220,20))
videos.append(encode_grid('03_Frozen_orbits.mp4',[(s,frames('pack512-'+s+'-orbit')) for s in tags],2,540,338,12))
videos.append(encode_grid('04_Mixed_overlap_HQ_and_Low.mp4',[(q+' | mixed styles',frames('mixed'+t)) for q,t in [('HQ','512'),('Low','256')]],2,576,360,24))
videos.append(encode_grid('05_Artist_HQ_Low_same_frame.mp4',[(g+' | '+lab,frames(pref+g+'-kongo')) for g in tags for lab,pref in [('artist','ref-'),('HQ','pack512-'),('Low','pack256-')]],3,432,270,30))
for vid in videos:contact(sorted((scratch/Path(vid['file']).stem).glob('*.png')),proof/'sheets'/'decoded'/Path(vid['file']).stem,cols=5,rows=4,sz=(256,154))
(proof/'decoded-videos.json').write_text(json.dumps(videos,indent=2),encoding='utf8')
rows=[];worst={};summary=[]
for folder in sorted(work.glob('pack*-*')):
 b=folder.name.split('-');t=b[0][4:];g=b[1];seq='-'.join(b[2:]);donor=work/('ref-'+g+'-'+seq)
 out=sorted(folder.glob('*.png'));assert len(out)==len(list(donor.glob('*.png'))) and out,folder
 mvals=[];maxs=[];luma=[];fgvals=[]
 for p in out:
  x=arr(p);y=arr(donor/p.name);delta=np.max(np.abs(x.astype(np.int16)-y.astype(np.int16)),axis=2).astype(np.uint8);rgb=np.abs(x.astype(np.int16)-y.astype(np.int16));m=float(rgb.mean());mx=int(delta.max());q=float(np.percentile(delta,99.5))
  # nonbackground/difference union, with a local view of the worst pixel neighbourhood, never mask measurements for general score
  content=np.maximum(np.max(np.abs(x.astype(np.int16)-x[0,0]),axis=2),np.max(np.abs(y.astype(np.int16)-y[0,0]),axis=2))>12
  foreground=float(rgb[content].mean()) if np.any(content) else 0.
  mvals.append(m);maxs.append(mx);luma.append(q);fgvals.append(foreground);rows.append((t,g,seq,p.stem,round(m,6),mx,q,round(foreground,5)))
  if g+'-'+t not in worst or m>worst[g+'-'+t][0]:worst[g+'-'+t]=(m,seq,p,donor/p.name)
 summary.append(dict(quality=t,group=g,sequence=seq,frames=len(out),mean_pair_mae=round(statistics.mean(mvals),5),worst_frame_mae=round(max(mvals),5),max_pix=max(maxs),max_995=max(luma),worst_foreground_mae=round(max(fgvals),5)))
 if t=='512' or seq not in ('kongo','orbit'):contact(out,proof/'sheets'/'pairs'/(g+'-'+t+'-'+seq),cols=8,rows=6,sz=(164,93),mode='roi')
for lab,entry in worst.items():
 m,seq,p,ref=entry;x=Image.open(p).convert('RGB');y=Image.open(ref).convert('RGB');delta=ImageChops.difference(x,y).point(lambda n:min(255,n*5));sheet=Image.new('RGB',(x.width*3,x.height));sheet.paste(y,(0,0));sheet.paste(x,(x.width,0));sheet.paste(delta,(2*x.width,0));stamp(sheet,'Reference');stamp(sheet,lab+' | '+seq+' #'+p.stem,(x.width+4,4));stamp(sheet,'Difference x5',(2*x.width+4,4));folder=proof/'worst-pairs';folder.mkdir(exist_ok=True);sheet.save(folder/(lab+'.jpg'),quality=95)
with (proof/'all-frame-comparisons.csv').open('w',newline='',encoding='utf8') as f:
 writer=csv.writer(f);writer.writerow(('tier','variant','sequence','frame','mae_rgb_255','max_channel','p995_maxchannel','mean_fg_rgb_255'));writer.writerows(rows)
(proof/'frame-review-summary.json').write_text(json.dumps(dict(total_pairs=len(rows),stages=summary,videos=videos),indent=2),encoding='utf8')
print('Pairs',len(rows),'encoded frames',sum(v['decoded_frames'] for v in videos), 'max overall frame MAE',max(x['worst_frame_mae'] for x in summary),flush=True)
