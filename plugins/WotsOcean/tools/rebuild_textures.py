from pathlib import Path
import sys,shutil,subprocess,tempfile,hashlib
root=Path(__file__).resolve().parents[1]
tmp=root/'obj';tmp.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(dir=tmp) as d:
    out=Path(d)
    for name in ['generate_foam','generate_luts','generate_field','generate_curl']:
        f=name+'.py';shutil.copyfile(root/'tools/art'/f,out/f)
        subprocess.run([sys.executable,'-B',str(out/f)],check=True)
    inputs=list((root/'plugin/assets').glob('*.png'))+list((root/'shader/Assets/WotsOceanV2/Textures').glob('*.png'))
    if len(inputs)!=7:raise ValueError('Expected 7 textures')
    for ref in inputs:
        if (out/ref.name).read_bytes()!=ref.read_bytes():raise ValueError('Regenerated texture differs: '+ref.name)
        print(ref.name,hashlib.sha256(ref.read_bytes()).hexdigest())
