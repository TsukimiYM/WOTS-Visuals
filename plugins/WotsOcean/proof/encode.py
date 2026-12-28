"""Juxtapose the two untouched Unity sequences. Titles stay outside the water."""
from pathlib import Path
import subprocess as sp
import os,sys
root=Path(__file__).resolve().parents[1]
os.chdir(root/'obj')
out=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else root/'dist'
out.mkdir(parents=True,exist_ok=True)
font="C\\:/Windows/Fonts/msyh.ttc"
bold="C\\:/Windows/Fonts/msyhbd.ttc"
def label(s,x,y,size,colour,heavy=False,gate=''):
    return f"drawtext=fontfile='{bold if heavy else font}':text='{s}':fontsize={size}:fontcolor={colour}:x={x}:y={y}{gate}"
scenes=[
    '飞机入水  /  浅角波纹     ·     太平洋     海况 2     斜视',
    '飞机入水  /  陡角涌沫     ·     北大西洋     海况 4     俯视',
    '飞机入水  /  碎沫消退     ·     太平洋     海况 7     低机位',
    '舰船沉没  /  气泡铺展     ·     太平洋     海况 4     斜视     ·     泡沫时间 ×3',
    '舰船沉没  /  波峰遮挡     ·     北大西洋     海况 7     阴天低机位',
    '舰船沉没  /  余沫消退     ·     太平洋     海况 2     高机位     ·     泡沫时间 ×77']
args=['ffmpeg','-v','error','-y']
for side in ('before','after'):
    assert all(Path(f'movie-{side}/{i:04d}.jpg').is_file() for i in range(864))
    args+=['-framerate','24','-i',f'movie-{side}/%04d.jpg']
fx=['[0:v][1:v]hstack=inputs=2','pad=1920:692:0:80:color=0x0c1923',
    'drawbox=x=0:y=77:w=960:h=3:color=0x8a9ba6:t=fill',
    'drawbox=x=960:y=77:w=960:h=3:color=0x55d6c4:t=fill',
    label('0.4.0',30,20,31,'0xb5c4cb',True), label('旧泡沫路径  ·  测试遮罩',162,23,25,'0xe1e9ec'),
    label('0.4.1',992,20,31,'0x68e5d2',True),label('修订版  ·  落水波纹与尾迹气泡',1124,23,25,'0xf4f9fa'),
    label('WotsOcean    /    Unity 5.6.6    ·    离线渲染', 'w-tw-32',642,21,'0xa3b8c2')]
for i,s in enumerate(scenes):
    gate=f":enable='between(n,{144*i},{144*i+143})'"
    fx.extend([label(f'0{i+1}   /   06',30,640,23,'0x68e5d2',True,gate), label(s,179,641,23,'0xe1e9ec',False,gate)])
cmd=args+['-filter_complex',','.join(fx),'-an','-c:v','libx264','-preset','fast','-crf','15','-pix_fmt','yuv420p','-movflags','+faststart','-frames:v','864',str(out/'WotsOcean-0.4.1-AB.mp4')]
sp.run(args+['-filter_complex',','.join(fx),'-frames:v','1','-y','title.png'],check=True)
if os.getenv('TITLE_ONLY'):sys.exit()
sp.run(cmd,check=True)
sp.run(['ffprobe','-v','error','-show_entries','stream=codec_name,width,height,nb_frames,duration,r_frame_rate',str(out/'WotsOcean-0.4.1-AB.mp4')],check=True)
