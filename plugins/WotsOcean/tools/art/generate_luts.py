"""War on the Sea / Amplify Color 32^3. Run with Python, NumPy and Pillow.
All input RGB coordinates are display code values. The PNG stores raw table
entries, so the texture itself must NOT be decoded as sRGB at sampling time.
"""
import hashlib
import json
import math
from pathlib import Path
import struct
from itertools import product

import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parent
N = 32
NAMES = ('Neutral_Check', 'Pacific_TFA', 'NorthAtlantic_Cold')
FILES = [f'Wots_Lut_{n}.png' for n in NAMES]
Y = np.array([.2126, .7152, .0722])
# Sixth-degree Bezier tone curves in display codes. Increasing control points
# keep a nonzero slope from the lifted toe through the compressed shoulder.
CURVES = {
    'Pacific_TFA': [
        [1, 35, 82, 151, 198, 234, 253],
        [2, 42, 89, 151, 197, 233, 251],
        [3, 51, 94, 150, 192, 228, 247]],
    'NorthAtlantic_Cold': [
        [1, 30, 69, 119, 172, 220, 246],
        [2, 38, 79, 131, 183, 227, 249],
        [3, 47, 89, 139, 191, 232, 253]]
}


def byte(x):
    return np.rint(np.clip(x, 0, 255)).astype(np.uint8)


def grade(x, name):
    r, g, b = np.moveaxis(x, -1, 0)
    lum = (x @ Y)[..., None]
    if name == 'Pacific_TFA':
        # A bounded chroma boost fades at gamut boundaries. Use smooth
        # opponent terms to pull turquoise away from cobalt without hue cuts.
        sea = (b-r)*(.65+.35*g)
        delta = .105*(x-lum)
        delta[...,0] -= .054*sea
        delta[...,1] += .095*sea*(g-.48*b+.08)
        delta[...,2] += .030*sea*(b-g)
        z = x + 4*x*(1-x)*delta
    else:
        # A steel-grey base with extra chroma compression toward yellow and
        # green. The cool end keeps enough chroma for blue specular detail.
        weight = .242 + .088*g + .028*r - .070*b
        z = x + weight[...,None]*(lum-x)
    assert z.min() >= -1e-12 and z.max() <= 1+1e-12
    table = np.asarray(CURVES[name], dtype=float).T
    return sum(math.comb(6,k)*z**k*(1-z)**(6-k)*v for k,v in enumerate(table))


def write_tables():
    # Work in [red,green,blue,output] order, independent of file layout.
    idx = np.indices((N,N,N)).transpose(1,2,3,0)
    for name,file in zip(NAMES,FILES):
        if name == NAMES[0]:
            # CreateDefaultLut uses (byte)((float)i / 31f * 255f).
            cube = (idx.astype(np.float32)/np.float32(31)*np.float32(255)).astype(np.uint8)
        else:
            cube = byte(grade(idx/31.,name))
        pixels = cube.transpose(1,2,0,3)[::-1].reshape(32,1024,3)
        Image.fromarray(pixels).save(OUT/file,compress_level=9)


def read_table(file):
    raw = (OUT/file).read_bytes()
    assert raw[:8]==b'\x89PNG\r\n\x1a\n'
    assert struct.unpack('>IIBBBBB',raw[16:29])==(1024,32,8,2,0,0,0)
    chunks = []
    pos = 8
    while pos < len(raw):
        length = int.from_bytes(raw[pos:pos+4],'big')
        chunks.append(raw[pos+4:pos+8].decode('ascii'))
        pos += length+12
    assert pos==len(raw) and set(chunks)=={'IHDR','IDAT','IEND'}
    with Image.open(OUT/file) as im:
        im.verify()
    with Image.open(OUT/file) as im:
        assert im.mode=='RGB' and im.width==im.height**2
        pixels = np.asarray(im)
    # Address every node directly, with Unity bottom-up G indexing.
    r,g,b=np.indices((32,32,32))
    cube = pixels[31-g,32*b+r].astype(np.int16)
    rec = dict(width=1024,height=32,format='RGB24',png_chunks=chunks,
               sha256=hashlib.sha256(raw).hexdigest(),
               png_corners_TL_TR_BL_BR=pixels[[0,0,31,31],[0,1023,0,1023]].tolist())
    return cube,rec


def sample(cube, rgb):
    # Bilinear in a slice, then linear between adjacent B slices.
    p = np.asarray(rgb,dtype=float)*(31./255.)
    lo = np.minimum(np.floor(p).astype(np.int32),30)
    f = p-lo
    result = np.zeros_like(p)
    for offset in product((0,1),repeat=3):
        weight = np.where(offset,f,1-f).prod(axis=-1)
        result += weight[...,None]*cube[tuple(np.moveaxis(lo+offset,-1,0))]
    return result


def validate():
    report = dict(layout='x=32*b+r, y_png=31-g', grid_size=32, nodes=32768,
                  neutral_reference='AmplifyColorBase.CreateDefaultLut: (byte)((float)i/31f*255f)',
                  step_units='Output bytes per one 1/31 grid step. Tests run on decoded PNG data.',
                  tables={})
    cubes = []
    for i,file in enumerate(FILES):
        cube,s = read_table(file)
        report['tables'][file] = s
        cubes.append(cube)
        r,g,b = np.indices((32,32,32))
        idx = np.stack((r,g,b),-1)
        if i==0:
            # Independent integer oracle checked against all C# float casts.
            err = np.abs(cube-(idx*255//31))
            s['max_error_vs_default_lut_bytes'] = int(err.max())
            s['different_nodes'] = int(np.any(err,axis=-1).sum())
            s['max_error_vs_unquantized_codes'] = float(abs(cube-idx*255/31).max())
            assert err.max()==0
            assert s['png_corners_TL_TR_BL_BR']==[[0,255,0],[255,255,255],[0,0,0],[255,0,255]]
        else:
            delta = np.abs(grade(idx/31.,NAMES[i])-cube)
            s['max_quantization_error_codes']=float(delta.max())
            assert delta.max()<=.50000001
        s['axes']={}
        # Each partial derivative of the trilinear interpolant is a convex
        # blend of four parallel edge deltas. By multilinearity its Jacobian
        # determinant is bounded below by the smallest of 4^3 triple products.
        groups = []
        for axis,label in enumerate('RGB'):
            d=np.diff(cube,axis=axis)
            main=d[...,axis]
            dd=np.diff(d,axis=axis)
            s['axes'][label]=dict(edges=main.size,min_step=int(main.min()),
                max_step=int(main.max()),reversals=int((main<0).sum()),
                flat_steps=int((main==0).sum()),max_abs_second_difference=int(abs(dd).max()))
            assert main.min()>0 and main.max()<=14 and abs(dd).max()<=3
            steps=[]
            for corner in product((0,1),repeat=3):
                if corner[axis]==0:
                    steps.append(d[tuple(slice(j,j+31) for j in corner)])
            groups.append(np.asarray(steps,dtype=np.int32))
        dr,dg,db = groups
        margin = np.full((31,31,31),2**30,dtype=np.int32)
        for first in dr:
            for second in dg:
                area = np.cross(first,second)
                triple = np.einsum('...i,k...i->k...',area,db)
                margin = np.minimum(margin,triple.min(axis=0))
        s['cells_tested']=margin.size
        s['min_normalized_jacobian_determinant_bound']=float(margin.min()*(31/255)**3)
        s['cells_without_positive_determinant_bound']=int((margin<=0).sum())
        assert margin.min()>0
        ramp = np.repeat(np.arange(256)[:,None],3,1)
        val = sample(cube,ramp)
        grey = byte(val)
        s['grey_ramp_8bit'] = {str(k):grey[k].tolist() for k in (0,8,16,32,64,96,128,160,192,224,240,248,255)}
        s['grey_reversals'] = int((np.diff(grey.astype(int),axis=0)<0).sum())
        s['grey_max_adjacent_step'] = int(np.diff(grey.astype(int),axis=0).max())
        s['grey_min_float_step']=float(np.diff(val,axis=0).min())
        s['grey_distinct_rgb_triplets']=len(np.unique(grey,axis=0))
        s['grey_mid_slope'] = float((val[160]-val[96])@Y/64)
        s['grey_highlight_slope'] = float((val[255]-val[224])@Y/31)
        assert grey[0].max()<=4 and grey[-1].min()>=245
        assert s['grey_reversals']==0 and s['grey_min_float_step']>0 and s['grey_max_adjacent_step']<=2
        if i:
            assert s['grey_highlight_slope'] < s['grey_mid_slope']
        else:
            s['max_error_vs_ungraded_8bit_ramp'] = int(abs(grey-ramp).max())
        print(file, s['axes'], 'margin',margin.min(),'cells <= 0', (margin<=0).sum())
        print('greys',s['grey_ramp_8bit'])
    return cubes,report


# Conventional 24-patch display RGB approximations. Not a measured target.
PATCHES = [
    [115,82,68],[194,150,130],[98,122,157],[87,108,67],[133,128,177],[103,189,170],
    [214,126,44],[80,91,166],[193,90,99],[94,60,108],[157,188,64],[224,163,46],
    [56,61,150],[70,148,73],[175,54,60],[231,199,31],[187,86,149],[8,133,161],
    [243,243,242],[200,200,200],[160,160,160],[122,122,121],[85,85,85],[52,52,52]]
PROBES = {'mid_grey':[128]*3, 'hull':[34,45,60], 'cobalt':[13,71,121],
          'turquoise':[23,127,125], 'leaf':[78,136,70], 'brass':[201,183,104],
          'foam':[230,231,236], 'white':[255]*3}


def extra_checks(cubes,report):
    # Test 255 increments on fixed-chromaticity rays, including dark sea and
    # highlights. Count only luminance reversals, not intended hue shifts.
    colors = np.array(PATCHES+list(PROBES.values())+[[255,0,0],[0,255,0],[0,0,255],
                       [255,255,0],[0,255,255],[255,0,255]],dtype=float)
    rays = colors[:,None,:]/colors.max(axis=1)[:,None,None]*np.arange(256)[None,:,None]
    for file,cube in zip(FILES,cubes):
        rec = report['tables'][file]
        luma = sample(cube,rays)@Y
        rec['chromatic_rays'] = dict(count=len(colors),levels=256,
              min_float_luma_step=float(np.diff(luma,axis=1).min()),
              luma_reversals=int((np.diff(luma,axis=1)<-1e-9).sum()))
        assert rec['chromatic_rays']['luma_reversals']==0
        rec['probes'] = {name:byte(sample(cube,rgb)).tolist() for name,rgb in PROBES.items()}
    report['probe_inputs']=PROBES



if __name__=='__main__':
    write_tables()
    cubes,report=validate()
    extra_checks(cubes,report)
