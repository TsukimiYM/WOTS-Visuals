// Cache1_3c. Reproject the two original 2c banks in a common moving frame.
#include <cmath>
#include <algorithm>
#include <cstdint>
#include <cstdio>
#include <vector>
using namespace std;
constexpr int N=96,D=144;
float sat(float x){return min(1.f,max(x,0.f));}
float sm(float a,float b,float x){float t=sat((x-a)/(b-a));return t*t*(3-2*t);}
float sq(float x){return x*x;}
float mix(float a,float b,float f){return a+(b-a)*f;}
float lattice[64*64*64];
float n(int x,int y,int z){return lattice[(x&63)+64*(y&63)+4096*(z&63)];}
float noise(float x,float y,float z){
 int i=int(floorf(x)),j=int(floorf(y)),k=int(floorf(z));
 float u=sm(0,1,x-i),v=sm(0,1,y-j),w=sm(0,1,z-k);
 return mix(mix(mix(n(i,j,k),n(i+1,j,k),u),mix(n(i,j+1,k),n(i+1,j+1,k),u),v),
            mix(mix(n(i,j,k+1),n(i+1,j,k+1),u),mix(n(i,j+1,k+1),n(i+1,j+1,k+1),u),v),w);
}
// Distance to a rolling cell and its nearest competing front.
float roll(float x,float y,float z,float &crack){
 int i=int(floorf(x)),j=int(floorf(y)),k=int(floorf(z));
 float a=8,b=8;
 for(int u=i-1;u<=i+1;u++)for(int v=j-1;v<=j+1;v++)for(int w=k-1;w<=k+1;w++){
   float d=sq(x-(u+.5f+.42f*n(u,v,w)))+sq(y-(v+.5f+.42f*n(u+20,w,v)))+sq(z-(w+.5f+.42f*n(v,w+37,u)));
   b=min(b,max(a,d));a=min(a,d);
 }
 crack=sqrtf(b)-sqrtf(a);return sqrtf(a);
}

struct Color {float heat,ash,lit,alpha;};
struct Bank {
 vector<unsigned char> data;
 bool load(const char *path){
  FILE *fp=fopen(path,"rb");if(!fp)return false;
  data.resize(48*48*50*32*4);
  bool ok=fread(data.data(),1,data.size(),fp)==data.size()&&fgetc(fp)==EOF;fclose(fp);return ok;
 }
 Color read(float x,float y,float z,float time)const{
  if(max(abs(x),max(abs(y),abs(z)))>=1)return {};
  float xx=23.5f*(x+1),yy=23.5f*(y+1),zz=23.5f*(z+1);
  int i=min(46,int(xx)),j=min(46,int(yy)),k=min(46,int(zz)),key=min(30,int(time));
  float u=xx-i,v=yy-j,w=zz-k,s=time-key;
  Color c={};
  for(int dk=0;dk<=1;dk++)for(int dz=0;dz<=1;dz++)for(int dy=0;dy<=1;dy++){
   int idx=4*(i+48*(j+dy+48*(k+dz+1+(key+dk)*50)));
   const unsigned char *a=data.data()+idx;
   float q=(dk?s:1-s)*(dz?w:1-w)*(dy?v:1-v)/255.f;
   c.heat+=mix(a[0],a[4],u)*q;c.ash+=mix(a[1],a[5],u)*q;
   c.lit+=mix(a[2],a[6],u)*q;c.alpha+=mix(a[3],a[7],u)*q;
  }
  return c;
 }
} core,lobes;
int edition=0;
struct Petal {float lateral,up,reach,scale,turn,lag;};
// Rest positions, shoulder heights, scale, orientation and delays from 2c's MuzzleFlashRig.
constexpr Petal petals[]={
 {-.20,-.016,.22,.66,.42,0},{.22,.035,.30,.74,-1.25,.02},{.03,-.045,.46,.96,2.05,.04},
 {-.26,.066,.64,1.06,-2.35,.07},{.18,-.033,.80,1.08,1.15,.10}
};
unsigned char by(float v){return (unsigned char)(sat(v)*255+.5f);}
float frameAt(float age){
 float a=sat(age);
 float hold=(.228f+.034f*sm(.51f,.77f,a))*sm(.11f,.72f,a);
 return min(30.999f,31*(powf(a,.72f)-hold*(1-sm(.75f,1,a))));
}
uint32_t sample(float x,float y,float z,float t){
 float r=sqrtf(x*x+y*y),guard=sm(0,.155f,z)*sm(3,2.88f,z)*sm(.995f,.925f,max(abs(x),abs(y)));
 if(guard<=0 || r>1.035f || r>.29f+1.1f*z)return 0;
 // Two scales of folds follow the moving shoulder. Flow around the lip turns
 // back along the outside, while the interior keeps travelling down +Z.
 // Keep the forward edge within the bank, even for the high shoulder.
 if(edition>0){
  float brim=sm(2.17f,3.f,z);
  z+=brim*(edition==1?.29f:.173f);
 }else{
  // Keep the leading fold clear of the last slab. The cooler rim
  // curls back farther than the centre, including on the far side.
  float dx=x-.115f,dy=y+.084f+.052f*sinf(4.2f*t);
  float edge=sm(.096f,.72f,sqrtf(dx*dx+dy*dy));
  z+=sm(2.015f,3.f,z)*sm(.235f,.72f,t)*(.179f+.20f*edge+.046f*sinf(7.f*x+3.8f*y+1.7f*t));
 }
 float a=noise(2.7f*x,2.7f*y,2.55f*z-1.57f*t);
 float b=noise(2.8f*y+13,2.8f*z-1.84f*t,2.8f*x);
 float c=noise(3*x+6,3*y-4,3*z-2.1f*t);
 float dr=r-(edition==1?.47f:edition==2?.565f:.51f)-.09f*a,dz=z-2.18f-.17f*b-.12f*t;
 float curl=((edition==1?1.35f:edition==2?.73f:.95f)+2.45f*t)*expf(-5.8f*(sq(dr)+sq(dz)))+.19f*c;
 float ring=dr*cosf(curl)-dz*sinf(curl)-dr;
 float axial=dr*sinf(curl)+dz*cosf(curl)-dz;
 float X=x+.135f*a+ring*x/(r+.052f),Y=y+.13f*b+ring*y/(r+.052f),Z=z+.115f*c+axial-.76f*t;
 float f=noise(5*X+4,5*Y,4.5f*Z);
 float g=noise(7*Y,7*Z,7*X+12);
 float h=noise(11*X+g*.51f,11*Y+f*.54f,10*Z+b*.3f);
 float j=noise(20*Z+.67f*h,21*X+.55f*f,21*Y+.52f*g);
 float k=noise(31*X+.7f*h,31*Y+.65f*j,29*Z);
 float vein=f+.61f*g+.46f*h+.22f*j+.11f*k;
 float lip=sm(.40f,.015f,abs(vein-.11f));
 float wx=x+.098f*a+.057f*g+.023f*j,wy=y+.115f*b+.064f*f+.021f*h,wz=z+.124f*c+.059f*h+.026f*j;
 float crack,cell=roll(X*4.8f+.18f*h,Y*4.8f+.17f*g,Z*4.8f+.14f*j,crack);
 float rib=sm(.245f,.018f,crack),bead=sm(.88f,.26f,cell);
 float warp=.105f*f+.061f*g+.045f*h+.027f*j+.017f*k+.081f*(bead-.48f)-.036f*rib;
 // A fast core grows through a shorter, wide back shoulder. Leave space between the
 // rear shoulder and the larger rolling brow. Preserve 2c's oblique recesses.
 float peak=-1,runner=-1,sum=0,hot=0,shade=0,smoke=0,inside=0;
 auto add=[&](Color cs,float boundary,float gate){
  float shape=boundary+.29f*(cs.alpha-.48f)+warp;
  float d=shape-.54f*(1-gate);
  runner=max(runner,min(peak,d));peak=max(peak,d);
  float w=sm(-.14f,.21f,d)*(.11f+cs.alpha);
  sum+=w;hot+=cs.heat*w;shade+=cs.lit*w;smoke+=cs.ash*w;inside+=cs.alpha*w;
 };
 float rad=.121f+.276f*sm(.0f,1.34f,wz);
 float tube=(rad-sqrtf(sq(wx)+sq(wy)))-.62f*max(0.f,wz-1.69f);
 Color spine=core.read(wx/.53f,wy/.54f,(wz-1.39f)/1.47f,frameAt(t));
 add(spine,tube,.99f);
 for(auto p:petals){
  float u=sat((t-p.lag)/(1-.30f*p.lag));
  float gate=sm(-.075f,.082f,t-p.lag);
  float arc=sm(.11f,.7f,u);
  float reach=.138f+2.71f*p.reach+.106f*arc+.053f*sinf(4*t+6*p.reach);
  float side=p.lateral*(.78f+.29f*arc);
  float up=1.79f*(p.up+abs(p.lateral)*.085f+.046f*t);
  float size=p.scale*(.70f+.086f*sinf(5*p.reach+4*u))*(.85f+.15f*gate);
  up+=.097f*sinf(6.3f*p.reach+.59f-2.45f*t)-.15f*cosf(p.turn)*p.reach;
  // Alternate shoulder, opening and roll. No per-frame random numbers.
  if(edition==1){
   float crest=sm(.40f,.75f,p.reach);
   up+=.295f*crest-.102f+.078f*sinf(p.turn+2.1f*t);
   side=-.90f*side+.085f*cosf(p.reach*9+1.7f*t);
   reach+=.105f*sinf(p.reach*9+.38f)*sm(.18f,.58f,p.reach);
   size*=.968f+.094f*sinf(8.3f*p.reach+.25f);
   p.turn+=1.31f-.68f*arc;
  }
  if(edition==2){
   float crest=sm(.28f,.68f,p.reach);
   up+=.176f-.26f*crest+.118f*cosf(8*p.reach+2.2f*t);
   side+=.158f*sinf(7.1f*p.reach+1.2f*t);
   reach+=.117f*sinf(p.reach*6.6f+2.6f)*sm(.30f,.70f,p.reach);
   size*=.972f+.089f*cosf(7.4f*p.reach+2.15f);
   p.turn-=1.13f-.52f*arc;
  }
  float dx=(wx-side)/size,dy=(wy-up)/(.918f*size);
  float dz=(wz-reach)/(.97f*size);
  dy+=.13f*dz*sinf(5*p.turn)+.085f*dx;
  float dist=sqrtf(dx*dx+dy*dy+dz*dz);if(dist>1.43f)continue;
  float angle=p.turn+.32f*arc*copysignf(1,p.turn);
  Color v=lobes.read(.83f*(dx*cosf(angle)-dy*sinf(angle)),.83f*(dx*sinf(angle)+dy*cosf(angle)),.83f*dz,frameAt(u));
  add(v,(.915f-dist)*size,gate);
 }
 if(peak<-.16f)return 0;
 float crease=sm(.079f,.006f,peak-runner)*sm(.30f,.055f,peak);
 float body=peak-.046f*crease+.016f*lip;
 // Loose thin edges stay tethered to the smaller rear petals.
 body-=.11f*sm(.27f,.48f,r)*sm(.85f,.15f,z);
 body-=.054f*sm(.20f,.48f,-y)*sm(1.62f,.96f,z);
 sum=max(.0001f,sum);hot/=sum;shade/=sum;inside/=sum;smoke/=sum;
 float axis=sm(.18f,.025f,r)*sm(1.9f,.75f,z);
 float temp=.303f+.432f*hot+.166f*sm(-.04f,.22f,body)+.173f*lip+.141f*a+.218f*vein+.12f*j+.075f*k
          -.244f*crease+.156f*(bead-.5f)-.162f*rib+.075f*h+.17f*axis;
 temp-=(.123f+.101f*t)*sm(.14f,-.04f,body);
 // The cool boundary travels from the tube through the saddle, leaving
 // bright ribbons at the rolling edge for longer than at the root.
 float front=-.035f+2.55f*sm(.097f,.98f,t);
 float swept=sm(front+.25f,front-.39f,wz+.31f*a+.25f*g+.131f*j);
 float bite=sm(.24f,.84f,t)*(.056f+.155f*(1-temp)+.043f*crease);
 float fire=sm(-.052f,.044f,body-bite)*(.65f+.37f*inside+.19f*lip+.184f*h)*(1-.99f*swept)*guard;
 float ash=sm(-.085f,.015f,body+.042f*c)*(.18f+.33f*smoke-.40f*vein+.29f*crease+.21f*rib)*(1-.82f*swept)*guard;
 float light=.19f+.37f*shade+.18f*y+.15f*h+.19f*lip+.10f*b;
 if(fire+ash<.001f)return 0;
 return uint32_t(by(temp-.14f*swept)) | uint32_t(by(ash))<<8 | uint32_t(by(light))<<16 | uint32_t(by(fire))<<24;
}
int main(int argc,char **argv){
 if(argc!=2||argv[1][1]!=0||argv[1][0]<'0'||argv[1][0]>'2')return 4;
 edition=argv[1][0]-'0';
 if(!core.load("work/axial.raw")||!lobes.load("work/lobes.raw")){fprintf(stderr,"Run fields2c.py first.\n");return 3;}
 uint32_t rng=edition==1?191029:edition==2?839453:431169;
 for(float &a:lattice){rng=rng*1664525u+1013904223u;a=float(rng>>8)/8388608.f-1.f;}
 vector<uint32_t> bank(N*N*D*32);
 #pragma omp parallel for schedule(dynamic) num_threads(8)
 for(int iz=0;iz<32*D;iz++){
   int key=iz/D,z=iz%D;
   for(int y=0;y<N;y++)for(int x=0;x<N;x++){
    int at=((z+D*(key/4))*2*N+y+N*((key/2)%2))*2*N+x+N*(key%2);
    bank[at]=sample(2.f*x/(N-1)-1,2.f*y/(N-1)-1,3.f*z/(D-1),sq(key/31.f));
   }
 }
 const char *files[]={"art/roll.rgba","../cache1_3cc/art/roll.rgba","../cache1_3ccc/art/roll.rgba"};
 auto out=fopen(files[edition],"wb");if(!out)return 1;
 return fwrite(bank.data(),4,bank.size(),out)==bank.size()&&fclose(out)==0?0:2;
}
