"""Generate projected-sea test data for N16G. No game process. No game assets in the ZIP."""
from pathlib import Path
import numpy as np
import subprocess, sys, os, hashlib

root = Path(__file__).resolve().parents[1]
out = root / 'obj/inputs'
out.mkdir(parents=True, exist_ok=True)


def settings():
    harness = (root / 'tests/OpticsHarness.cs').read_text(encoding='utf-8-sig')
    dump = """
    static void Export(){
        System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        var rng=new System.Random(0);
        using(var w=new System.IO.BinaryWriter(System.IO.File.Create("phase.bin")))
            for(int i=0;i<64*64*4;i++)w.Write((float)rng.NextDouble());
        var plug=new OceanPlugin();var ocean=new Ceto.Ocean();
        ocean.WindDirVector=new Vector3(.8f,0,.6f);
        ocean.Spectrum.GridSizes=new Vector4(1372,392,28,4);
        foreach(int look in new[]{0})
        foreach(int sea in new[]{1,2,3,4,5,6,7,8})foreach(int alt in new[]{1,2,8,9,10,19,28,45,60,100,250,300})foreach(int tod in new[]{0,1,2,3})foreach(bool cold in new[]{false,true}){
            if(look!=0 && alt!=1 && alt!=2 && alt!=8 && alt!=9 && alt!=19 && alt!=28 && alt!=60 && alt!=300)continue;
            if(look!=0 && (cold || tod!=0) && alt!=8 && alt!=28)continue;
            plug.ChooseLook(cold?1:0,sea,look,true);
            ThirdPersonCamera.instance.thisCamera.position=new Vector3(0,alt,0);
            plug.boundBattle.currentSeaState=sea;
            plug.boundBattle.environmentTime=tod==2?"Night":tod==3?"Dawn":"Day";
            plug.boundBattle.environmentWeather=tod==1?"Overcast":"Clear";
            ocean.Spectrum.foamAmount=new float[]{0,0,0,.5f,1.2f,2f,3f,3.8f,4.2f}[sea];
            ocean.Spectrum.waveSpeed=new float[]{0,.275f,.35f,.50f,.65f,.80f,.96f,1.16f,1.24f}[sea];ocean.OceanTime.Now=23;
            plug.firstSky=true;
            if(!plug.ApplyOptics(ocean,cold,tod==3?0:tod))throw new Exception("optics gate");
            using(var w=new System.IO.StreamWriter((look==0?"":LookCodes[look]+"_")+"params_"+sea+"_"+alt+"_"+tod+"_"+(cold?1:0)+".txt")){
                foreach(var kv in plug.top.f)w.WriteLine(kv.Key+" "+kv.Value.ToString("R"));
                foreach(var kv in plug.top.v){var v=kv.Value;w.WriteLine(kv.Key+" "+v.x.ToString("R")+" "+v.y.ToString("R")+" "+v.z.ToString("R")+" "+v.w.ToString("R"));}
            }
        }
    }
"""
    harness = harness.replace('static void Main(){', dump + 'static void Main(){Export();ThirdPersonCamera.instance=new ThirdPersonCamera();')
    (out / 'Params.cs').write_text(harness, encoding='utf-8')
    subprocess.run([os.environ['WINDIR'] + '/Microsoft.NET/Framework64/v4.0.30319/csc.exe', '/nologo', '/warnaserror+', 'Params.cs',
                    str(root / 'plugin/src/Optics.cs'), str(root / 'plugin/src/WaterLook.cs'), str(root / 'plugin/src/VisualFog.cs')],
                   cwd=out, check=True)
    subprocess.run([str(out / 'Params.exe')], cwd=out, check=True)


# Standalone replay of the 0.4.0 bundle. The two external foam inputs
# are identical in the release and candidate packages.
import shutil
baseline=root/'obj/base/WotsOcean'
(baseline/'assets').mkdir(parents=True,exist_ok=True)
bundle=root/'proof/reference/wots_ocean_wake.bundle'
assert hashlib.sha256(bundle.read_bytes()).hexdigest()=='07801ac1b22a0a95ca40931f8d1dba7d774772f2ac9ca75c9853057b476abcd0'
shutil.copyfile(bundle,baseline/bundle.name)
if "--history" in sys.argv:
    b43=root/'obj/base43/WotsOcean'
    (b43/'assets').mkdir(parents=True,exist_ok=True)
    b43src=root/'proof/reference/wots_ocean_043.bundle'
    assert hashlib.sha256(b43src.read_bytes()).hexdigest()=='a1e3697db1a1a6af2d5e37f9f0d029ae92a502e9b0e652c8daecf9151ac5ba8a'
    shutil.copyfile(b43src,b43/'wots_ocean_wake.bundle')
    for png in (root/'plugin/assets').glob('*.png'):shutil.copyfile(png,b43/'assets'/png.name)

for png in (root/'plugin/assets').glob('Wots_Foam*.png'):
    shutil.copyfile(png,baseline/'assets'/png.name)
settings()
h = hashlib.sha256()
for f in ['plugin/src/Optics.cs', 'plugin/src/WaterLook.cs', 'plugin/src/VisualFog.cs', 'tests/OpticsHarness.cs', 'proof/spectrum.py']:
    h.update((root / f).read_bytes())
(out / 'settings.sha256').write_text(h.hexdigest(), encoding='ascii')

# UNIFIED Ceto substitute spectra with unscaled amplitudes.
N = 64
wind = np.array([.8, .6])
L = [1372., 392., 28., 4.]
CV = {9: (4.5, .05, 0., .45, .51), 1: (2.9, .01, 0., .30, .275), 2: (7.4, .01, 0., .5, .35),
      3: (8.5, .05, .5, 1.2, .5), 4: (9.93, .08, 1.2, 1.2, .65), 5: (14.4, .12, 2., 1.2, .80),
      6: (18.5, .18, 3., 1.2, .96), 7: (22.5, .25, 3.8, 1.2, 1.16), 8: (26.05, .32, 4.2, 1.2, 1.24)}


def spectral(kx, kz, U):
    g = 9.818286; age = 1.; cm = .23; km = 370
    k = np.maximum(1e-8, np.hypot(kx, kz)); kp = g * (age / U) ** 2
    c = np.sqrt(g / k * (1 + (k / km) ** 2)); cp = np.sqrt(g / kp * (1 + (kp / km) ** 2))
    z0 = 3.7e-5 * U ** 2 / 9.81 * (U / cp) ** .9; us = .41 * U / np.log(10 / z0)
    sig = .08 * (1 + 4 / age ** 3); ls = np.exp(-1.25 * (kp / k) ** 2)
    gp = np.exp(-.5 * ((np.sqrt(k / kp) - 1) / sig) ** 2)
    bl = .5 * .006 * np.sqrt(age) * cp / c * ls * 1.7 ** gp * np.exp(-age / np.sqrt(10) * (np.sqrt(k / kp) - 1))
    am = .01 * (1 + (3 if us >= cm else 1) * np.log(us / cm))
    bh = .5 * am * cm / c * np.exp(-.25 * (k / km - 1) ** 2) * ls
    delta = np.tanh(np.log(2) / 4 + 4 * (c / cp) ** 2.5 + .13 * us / cm * (cm / c) ** 2.5)
    dot = (kx * wind[0] + kz * wind[1]) / k
    return np.maximum(0, 2 * (bl + bh) * (1 + delta * (2 * dot ** 2 - 1)) * np.sqrt(np.maximum(0, dot)) / (2 * np.pi * k ** 4))


def make(state, t, frame):
    U, cov, amt, chop, speed = CV[state]
    arrays = []
    phases = np.fromfile(out / 'phase.bin', '<f4').reshape(N, N, 4)
    modes = []
    for i, l in enumerate(L):
        dk = 2 * np.pi / l; u = np.fft.fftfreq(N) * N * dk; kx, kz = np.meshgrid(u, u)
        k = np.maximum(1e-6, np.hypot(kx, kz)); s = spectral(kx, kz, U)
        s[np.maximum(abs(kx), abs(kz)) < (np.pi / l if i == 0 else np.pi * N / L[i - 1])] = 0
        h0 = dk * np.sqrt(s) * np.exp(2j * np.pi * phases[:, :, i])
        modes.append((i, kx, kz, k, h0))
    for i, kx, kz, k, h0 in modes:
        h = h0 * np.exp(-1j * t * speed * np.sqrt(9.81 * k * (1 + (k / 370.) ** 2)))
        phys = lambda a: (2 * N * N * np.fft.ifft2(a).real)
        dx, dz = phys(1j * kx / k * h), phys(1j * kz / k * h)
        sx, sz = phys(1j * kx * h), phys(1j * kz * h)
        xx, zz, xz = [phys(-amt * w * h / k) for w in (kx * kx, kz * kz, kx * kz)]
        lam = chop * [2.3, 2.1, 1.6, .9][i]
        jac = cov + lam * (xx + zz) + lam ** 3 * xx * zz - lam ** 4 * xz ** 2
        arrays.append((phys(h), dx, dz, sx, sz, jac))

    def raw(name, ch):
        np.stack(ch, -1).astype("<f4").tofile(out / (f"{state}_{frame}_{name}.raw"))

    raw("slope", [arrays[0][3], arrays[0][4], arrays[1][3], arrays[1][4]])
    raw("fine", [arrays[2][3], arrays[2][4], arrays[3][3], arrays[3][4]])
    raw("foam", [a[5] for a in arrays])
    for i in range(3):
        h, dx, dz = arrays[i][:3]
        raw(["disp", "mid", "short"][i], [dx, h, dz, h * 0])
    if frame < 3:
        print(state, t, "Hsig (m)", round(4 * np.sqrt(sum(np.var(a[0]) for a in arrays)), 3),
              "J<0 per-band", np.round([(a[5] < 0).mean() for a in arrays], 3).tolist())


for state in ([2] if "--history" in sys.argv else [2,4,7]):
    for i in ([53] if "--history" in sys.argv else range(144)):
        make(state,23+i/24,i)