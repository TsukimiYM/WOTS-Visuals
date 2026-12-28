from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw
import sculpt as s
O=s.O;fv=s.readfield_context();tile=fv['unpack']('muzzle_pyro_512.bc3',2048,2048)
def tri(c,p):
 n=c.shape[0];ix=np.clip((p+1)*.5*(n-1),0,n-1);xx,yy,zz=ix[...,0],ix[...,1],ix[...,2];ii,jj,kk=xx.astype(int),yy.astype(int),zz.astype(int)
 out=np.zeros((*xx.shape,4),'f')
 for i in [0,1]:
  for j in [0,1]:
   for k in [0,1]:
    wx=xx-ii if i else 1-(xx-ii);wy=yy-jj if j else 1-(yy-jj);wz=zz-kk if k else 1-(zz-kk)
    out+=c[np.minimum(kk+k,n-1),np.minimum(jj+j,n-1),np.minimum(ii+i,n-1)]*(wx*wy*wz)[...,None]
 return out
def pic(raw,angle):
 c=raw.astype('f')/255.;pix=180;yc,xc=np.meshgrid(np.linspace(1.12,-1.12,pix),np.linspace(-1.12,1.12,pix),indexing='ij')
 C=np.zeros((pix,pix,3));T=np.ones((pix,pix)); cs,sn=np.cos(angle),np.sin(angle)
 for z in np.linspace(-1.12,1.12,23):
  p=np.stack([xc*cs-z*sn,yc,xc*sn+z*cs],axis=-1)
  v=tri(c,p);d=v[...,3];t=v[...,0];mask=np.maximum(0,d-.05);op=1-np.exp(-mask*.30)
  col=np.stack([np.clip(.34+1.02*t,0,1), np.clip(.09+.87*t*t,0,1),np.clip(.035+.90*t**4,0,1)],axis=-1)
  C+=T[...,None]*op[...,None]*col;T*=1-op
 C+=T[...,None]*np.array((.065,.09,.125))
 return Image.fromarray(np.uint8(255*np.clip(C,0,1)))
im=Image.new('RGB',(180*6,202*3),(20,26,32));draw=ImageDraw.Draw(im)
for row,j in enumerate([3,10,17]):
 idx=32+j;v=fv['field'](tile[idx//8*256:(idx//8+1)*256,idx%8*256:(idx%8+1)*256],False)
 v2=np.memmap(O/'review/field/lobes.raw',dtype=np.uint8,shape=(32,50,48,48,4))[j,1:49]
 for ang in range(3):
  for side,K in enumerate([v,v2]):
   x=(ang*2+side)*180;y=row*202
   im.paste(pic(K,ang*1.53),(x,y+20))
   draw.text((x+3,y+4),f'{"1_1" if side==0 else "1_2c"} key{j} angle{round(ang*1.53*180/3.1416)}',fill=(228,222,196))
im.save(O/'review/proof/palette-pilot.jpg',quality=92)
