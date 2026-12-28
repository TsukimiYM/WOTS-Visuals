from pathlib import Path
import csv,json,statistics as stat,math,collections
from PIL import Image,ImageDraw,ImageFont
r=Path(__file__).resolve().parents[1];d=r/'delivery/proof'
def rows(p):return list(csv.DictReader(p.open(encoding='utf-8-sig')))
def med(x):return stat.median(x)
def p95(x):return sorted(x)[math.ceil(.95*len(x))-1]
def series(rs,k):return [float(x[k]) for x in rs]
def group(rs,k):
 o=collections.defaultdict(list)
 for x in rs:o[x[k]].append(x)
 return o
def lines(path):return dict(i.split('=',1) for i in path.read_text(encoding='utf8').splitlines() if '=' in i)
summary={}
for tag in ['HQ','Low']:
 bench=group(rows(d/f'{tag}-benchA.csv')+rows(d/f'{tag}-benchB.csv'),'scene')
 ss={}
 for scene,records in bench.items():
  assert len(records)==40 and sum(v['order']=='AB' for v in records)==20
  a,b=series(records,'base_ms'),series(records,'candidate_ms')
  ss[scene]=dict(n=len(a),base=med(a),new=med(b),saving_pct=100*(1-med(b)/med(a)),p95_base=p95(a),p95_new=p95(b))
 v=rows(d/f'{tag}-visual.csv');assert len(v)>=270
 moving={}
 rounds=[rows(d/f'{tag}-moving-round{i}.csv') for i in (1,2) if (d/f'{tag}-moving-round{i}.csv').is_file()] or [rows(d/f'{tag}-moving.csv')]
 for scenario,records in group(sum(rounds,[]),'set').items():
  a,b=series(records,'base_gpu_ms'),series(records,'new_gpu_ms');moving[scenario]=dict(frames=len(a),base=med(a),new=med(b),p95_base=p95(a),p95_new=p95(b),uploads=sum(map(int,series(records,'uploads'))),live=sum(map(int,series(records,'dispatches'))))
  moving[scenario]['round_p95']=[[p95(series(g,'base_gpu_ms')),p95(series(g,'new_gpu_ms'))] for g in (group(z,'set')[scenario] for z in rounds)]
 summary[tag]=dict(steady=ss,moving=moving,visual=dict(frames=len(v),pairedPixels=int(sum(series(v,'pixels'))),rgbExact=sum(x['changedRGB']=='0' for x in v),rgbaExact=sum(x['changedRGB']=='0' and x['maxAlpha']=='0' for x in v),worstMeanRGB=max(series(v,'meanRGB')),peakRGB=max(series(v,'maxRGB')),peakAlpha=max(series(v,'maxAlpha')),worstIoU=min(series(v,'contourIoU')),coldRGBAExact=all(x['changedRGB']=='0' and x['maxAlpha']=='0' for x in v if x['sequence'] in ['cold-page','unseen-first'] and x['frame']=='0'),hotDraws=int(sum(series(v,'hotDraws'))),packedDraws=int(sum(series(v,'packedDraws'))),liveDispatches=int(sum(series(v,'liveDispatches')))),residency=lines(d/f'{tag}-residency.txt'),stress=lines(d/f'{tag}-stress.txt'))
(d/'results.json').write_text(json.dumps(summary,indent=2),encoding='utf8')
# Keep an inspectable sheet of same-pose real game-plugin output, not lab renders or AI images.
fontPath=Path('C:/Windows/Fonts/segoeui.ttf')
font=ImageFont.truetype(str(fontPath),20) if fontPath.exists() else ImageFont.load_default()
small=ImageFont.truetype(str(fontPath),15) if fontPath.exists() else font
picks=[('four-turn',0,'Four flashes / early ignition'),('phase511',2,'Unrecorded phase / luminous front'),('fixed',24,'Hot-to-smoke handoff / fixed view'),('four-turn',29,'Four overlapping volumes / turning camera'),('unseen-turn',29,'Four unseen seeds / turning camera'),('medium',15,'Medium / mature smoke'),('cold-page',0,'First frame without a resident page')]
for tag in ['HQ','Low']:
 sheet=Image.new('RGB',(950,len(picks)*230+44),'#10191e');canvas=ImageDraw.Draw(sheet)
 canvas.text((20,10),'4-3c baseline',font=font,fill='white');canvas.text((490,10),f'4-4 integrated plugin | {tag}',font=font,fill='white')
 for i,(case,idx,title) in enumerate(picks):
  y=44+i*230;canvas.text((20,y),title,font=small,fill='#a4c6d4')
  for j,ver in enumerate(['3c','4_4']):
   im=Image.open(d/f'frames/{tag}/{case}-{idx:03}-{ver}.png').convert('RGB')
   im.thumbnail((446,204),Image.Resampling.LANCZOS);sheet.paste(im,(20+j*470,y+22))
 sheet.save(d/f'compare-{tag}.jpg',quality=90,subsampling=0)
print(json.dumps(summary,ensure_ascii=True,indent=2))
