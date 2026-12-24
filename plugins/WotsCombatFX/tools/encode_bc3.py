"""Convert only the supplied sRGB straight-alpha local art to GPU-ready BC3.
Python 3 + Pillow 13.0.0; no network, local camera renderer, or Unity import required.
Run from any directory. A deterministic binary manifest records exact layout/hashes."""
from pathlib import Path
from PIL import Image
import hashlib,io,json,struct,sys
def encode(folder, dest, tile):
    meta=json.loads((folder/'layout.json').read_text(encoding='utf-8'))
    assert (meta['columns'],meta['rows'],meta['frameSize'],meta['fps'])==(8,4,512,24)
    assert len(meta['sheets'])==(meta['frameCount']+31)//32
    pivot=meta['camera']['pivotUV_bottomLeft']; width=meta['camera']['widthAtOriginM']*.1
    dest.mkdir(exist_ok=True,parents=True)
    info=bytearray(struct.pack('<4s6i3f',b'NFX1',tile*8,tile*4,meta['frameCount'],24,8,4,width,*pivot))
    for n,row in enumerate(meta['sheets']):
        assert row['firstFrame']==32*n and row['used']==min(32,meta['frameCount']-32*n)
        with Image.open(folder/row['file']) as im:
            assert im.size==(4096,2048) and im.mode=='RGBA'
            if tile!=512: im=im.resize((tile*8,tile*4),Image.Resampling.BOX)
            # DDS byte rows are top-down; raw Unity Texture2D bytes start at bottom-left.
            # Flip the actual pixel data before BC3 encoding, not just the block-row order.
            im=im.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
            stream=io.BytesIO();im.save(stream,format='DDS',pixel_format='DXT5'); blob=stream.getvalue()
            assert blob[:4]==b'DDS ' and blob[84:88]==b'DXT5' and len(blob)==128+32*tile*tile
            name=f'{n:02}.bc3'; page=blob[128:]; (dest/name).write_bytes(page)
            info.extend(hashlib.sha256(page).digest())
    (dest/'layout.nfx').write_bytes(info)
