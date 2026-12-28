"""Read captures, test controls and report continuity. No image processing in the render path."""
from pathlib import Path
from PIL import Image
import numpy as np
import json
root=Path(__file__).resolve().parents[1]/'obj'
def pixels(p):
    with Image.open(p) as im:
        assert im.size==(960,540)
        return np.array(im.convert('RGB'),dtype=np.int16)
report={}
exact=changed=0
for shot in range(10):
    samples=[];controls=[]
    for k in (0,12,53,112,143):
        file=f'{shot}_{k}.png'
        control=root/'checks-after'/file
        baseline=root/'checks-before'/file
        dry=pixels(control)
        if baseline.read_bytes()==control.read_bytes():
            exact+=1
        else:
            delta=np.abs(pixels(baseline)-dry)
            changed+=int(np.count_nonzero(delta))
            controls.append(dict(file=file,max_step=int(delta.max()),channels=int(np.count_nonzero(delta))))
            # Fail on any multi-level shift or more than one changed RGB
            # sample per megapixel across the suite. Report even a single LSB.
            assert delta.max()<=1 and changed*1000000<=50*960*540,(file,controls)
        diffs=[]
        for side in ('before','after'):
            x=pixels(root/('quick-'+side)/file)
            diff=np.max(np.abs(x-dry),axis=2)
            diffs.append([float(np.round(diff.mean(),3)),float(np.round(100*(diff>=12).mean(),3))])
        samples.append(diffs)
    if shot in [0,3]: assert samples[0][1][0]==0
    if shot in [2,5]: assert samples[-1][1][0]==0
    assert max(x[1][1] for x in samples)>.2
    data={'mean_abs_max_channel_delta_and_percent_ge12':samples}
    if shot>=3:
        data['peak_white_area_percent']=round(100*max(float((pixels(root/'quick-after'/f'{shot}_{k}.png').min(axis=2)>=245).mean()) for k in (0,12,53,112,143)),3)
    if shot<6:
        for side in ('before','after'):
            luma=[];mad=[];last=None
            for k in range(144):
                x=pixels(root/('movie-'+side)/f'{shot*144+k:04d}.jpg')
                assert x.std()>2
                y=x[:,:,1]
                luma.append(float(y.mean()))
                if last is not None:mad.append(float(np.abs(y-last).mean()))
                last=y
            assert min(mad)>0
            data[side]={'max_frame_mean_green_step':round(float(np.max(np.abs(np.diff(luma)))),4),
                'median_MAD':round(float(np.median(mad)),4),'peak_MAD':round(max(mad),4)}
    data['nonidentical_controls']=controls
    report[shot]=data
    print(shot,'before/after area at 12/24s',samples[1],'after temporal',data.get('after'))
(root/'metrics.json').write_text(json.dumps(report,indent=2))
print('Byte-identical control pairs:',exact,'of 50. Single-level channel differences:',changed)
print('PASS 50 control pairs, 100 event PNGs, 1728 movie frames; 2 clear starts and 2 exact fade-outs')
