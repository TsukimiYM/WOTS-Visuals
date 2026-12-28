"""Summarize AB/BA sample pairs, measuring the whole isolated Kongo camera, not gameplay."""
from pathlib import Path
import csv,json,statistics as st
from collections import defaultdict
P=Path(__file__).resolve().parents[1]/'review/proof'
def stats():
 groups=defaultdict(lambda:defaultdict(dict)); bad=0
 for r in csv.DictReader((P/'camera-gpu-paired.csv').open()):
  if r['status']!='ok':bad+=1;continue
  g=groups[(int(r['tile']),int(r['instances']),r['age'])];i=int(r['sample'])
  assert r['version'] not in g[i];g[i][r['version']]=float(r['ms'])
 scenes=[]
 for (t,n,age),pairs in sorted(groups.items(),key=lambda x:(-x[0][0],x[0][1],x[0][2])):
  assert len(pairs)==48 and all(p.keys()=={'A','B'} for p in pairs.values())
  pct=lambda p:(p['B']/p['A']-1)*100
  pr=[pct(pairs[i]) for i in range(48)]
  a,b=[st.median(p[side] for p in pairs.values()) for side in 'AB']
  quart=st.quantiles(pr,n=4,method='inclusive');scenes.append({'tier':'HQ' if t==512 else 'Low','events':n,'age_s':float(age),'pairs':len(pairs),'A_ms':round(a,4),'B_ms':round(b,4),'ratio_of_medians_pct':round((b/a-1)*100,2),'median_delta_pair_pct':round(st.median(pr),2),'pair_IQR_pct':[round(x,2) for x in [quart[0],quart[2]]],'AB_then_BA_order_median_pct':[round(st.median(pr[j::2]),2) for j in [0,1]],'first_last_block_median_pct':[round(st.median(pr[:24]),2),round(st.median(pr[24:]),2)]})
 assert len(scenes)==16 and bad==0
 out={'unit':'one full camera rendering interval on Kongo fixture; not game FPS','size':[1280,720],'hardware':'RTX 4060 Laptop GPU; Unity 5.6.6f2 D3D11','valid_timestamps':sum(2*x['pairs'] for x in scenes),'rejected_timestamps':bad,'method':'camera A and B alternated AB/BA; same render stage/camera, warm up 40 pairs per stratum then 48 measured pairs. A frozen 1_1, B 1_2c.','strata':scenes}
 (P/'gpu-paired.json').write_text(json.dumps(out,indent=2))
 for x in scenes:print(x['tier'],x['events'],x['age_s'],x['A_ms'],x['B_ms'],x['median_delta_pair_pct'],x['AB_then_BA_order_median_pct'])
if __name__=='__main__':stats()
