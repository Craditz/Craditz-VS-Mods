"""Buildable shelters with full-scale clearances, including the tallest variants.
+Z is the approach. y=0 sits on the prepared floor. No threshold or buried lip.
Coordinates in this workshop are measured in sixteenths of one game block.
"""
from studio import *
home=collection("Animal homes",(-22,13))
SIZES["b"]=("Compact",48)
# Every dwelling retains a guaranteed 16 x 16 clear tunnel and a low round vault.
THROUGH={"hollow_log","brick_run","badger_pass","otter_bridge"}
def is_den(p): return p.category=="Animal homes"

class Plot:
    def __init__(self,w,h,d):
        self.a=np.zeros((w,h,d),dtype='u1')
        self.x,self.y,self.z=np.ix_(np.arange(w,dtype='f')+.5-w/2,
                                    np.arange(h,dtype='f')+.5,
                                    np.arange(d,dtype='f')+.5-d/2)
        self.w=w
        self.h=h
        self.d=d
    def put(self,where,id=STONE): np.copyto(self.a,id,where=where)
    def ell(self,p,r,id=STONE,n=2):
        coord=(self.x,self.y,self.z)
        self.put(sum((np.abs(v-c)/rad)**n for v,c,rad in zip(coord,p,r))<=1,id)
    def box(self,p,r,id=STONE):
        self.put((abs(self.x-p[0])<=r[0])&(abs(self.y-p[1])<=r[1])&(abs(self.z-p[2])<=r[2]),id)
    def stick(self,p,q,r,t=None,id=STONE):
        t=t or r
        # Crop the temporary arrays to the construction joint.
        roi=[]
        for base,limit,l,u in zip((self.w/2,0,self.d/2),self.a.shape,p,q):
            m=max(r,t)+1
            roi.append(slice(max(0,int(base+min(l,u)-m)),min(limit,int(base+max(l,u)+m))))
        where=tuple(roi)
        pts=[v[(slice(None),)*i+(roi[i],)]-l for i,(v,l) in enumerate(zip((self.x,self.y,self.z),p))]
        diff=[u-l for l,u in zip(p,q)]
        f=np.clip(sum(d*v for d,v in zip(diff,pts))/sum(d*d for d in diff),0,1)
        test=sum((v-f*d)**2 for d,v in zip(diff,pts))<=(r+(t-r)*f)**2
        self.a[where][test]=id
    def trail(self,*points,id=STONE):
        for p,q in zip(points,points[1:]): self.stick(p[:3],q[:3],p[3],q[3],id)
    def portal(self,through=False):
        # Keep the entire first block empty, even if the writer has stale collision boxes.
        # The vault is only two additional voxels high.
        opening=(abs(self.x)<8)&((self.y<16)|((self.x/8)**2+((self.y-16)/2.22)**2<=1))
        self.put(opening if through else opening & (self.z>=16*((self.d//2-6)//16)-self.d/2),0)
    def pads(self,p,s=1,id=STONE):
        x,y,z=p
        for d in (-1,1):
            self.ell((x+d*1.55*s,y-1.71*s,z),(2.87*s,2.71*s,1.84*s),id)
            self.ell((x+d*1.94*s,y+3.06*s,z),(1.47*s,2.2*s,1.29*s),id)
            self.ell((x+d*5.17*s,y+1.46*s,z),(1.39*s,2.05*s,1.25*s),id)
    def finish(self,through=False):
        self.portal(through)
        # Preserve centerline across the sampling, serialization and test stages.
        used=np.flatnonzero(self.a.any(axis=(1,2)))
        side=min(used[0],self.a.shape[0]-1-used[-1])
        if side: self.a=self.a[side:-side]
        out=connect(self.a)
        if out.shape[0]!=self.a.shape[0]:
            margin=self.a.shape[0]-out.shape[0]
            if margin>=5: raise ValueError("shelter centerline lost")
            occupied=np.nonzero(self.a)
            coord=(self.a.shape[0]/2-min(occupied[0]))-out.shape[0]/2
            if abs(coord)>.01:
                out=np.pad(out,((max(0,int(-2*coord)),max(0,int(2*coord))),(0,0),(0,0)))
        # An odd count of blocks across puts the entrance in an empty block column.
        extra=(16-out.shape[0])%32
        assert extra%2==0
        if extra: out=np.pad(out,((extra//2,extra//2),(0,0),(0,0)))
        center,depth=out.shape[0]//2,out.shape[2]
        start=0 if through else (depth//2-6)//16*16
        out[center-8:center+8,:16,start:]=0
        # Carving the lintel must never leave an isolated fragment.
        assert np.count_nonzero(connect(out.copy()))==np.count_nonzero(out)
        audit(out,through)
        return out

def audit(out,through=False):
    w,h,d=out.shape
    assert w%2==0
    c=w//2
    assert c%16==8
    clear=out[c-8:c+8,:16,:]
    assert not clear[:,:,(d//2-6)//16*16:].any()
    if through: assert not clear.any()
    else: assert out[c,:4,:d//2].any(), "back wall missing"
    assert out[c,16:22,d//2:].any(), "no low header"
    assert out[c-4:c+4,9:,:].any(), "missing roof"
    assert not out[c-6:c+6,:8,d//2-6:d//2+6].any()
    assert out[:,0,:].any()

def bank(n,mode):
    w=n-16
    depth={64:48,96:64,160:96}[n]
    H=19+n*.13
    b=Plot(w,int(H+24),depth)
    x,y,z=b.x,b.y,b.z
    a=w*.5
    f=depth*.5
    # Two irregular humps. The front is steeper than the back and cut by a short porch.
    t=((x/a)**2+((z+1)/f)**2)
    top=(H*np.maximum(0,1-t)**.66+1.45*np.sin(x*.31+z*.09)+1.01*np.cos(z*.41-x*.081)
         +1.05*np.sin(x*.19-z*.39)+1.32*np.cos((x+z)*.22))
    thumb=(x/(a*.54)+.42)**2+((z+f*.31)/(f*.61))**2
    top=np.maximum(top,H*1.12*np.maximum(0,1-thumb)**.69+.87*np.cos(.43*z))
    soil=EARTH if mode in ("fox","root","twin") else STONE
    b.put((y<=top)&(t<=1.02),soil)
    if soil==EARTH:
        b.put((y<=top)&(t<=1.02)&(y>top-2.36-.94*np.sin(.4*x))&(y>4),TURF)
    # Embankment supporting the front arch.
    for d in ([1,-1] if mode=="twin" else [1]):
        b.ell((0,2,(f-12)*d),(17,18.6,10.64),soil,3)
        for i in range(9):
            angle=i*pi/8
            xx,yy=12.41*cos(angle),10.13+10.2*sin(angle)
            b.ell((xx,yy,(f-6+.87*cos(i*2.4))*d),(3.98,4.27+.5*(i%2),4.85),STONE,2.88)
        for side in (-1,1):
            b.ell((13*side,2,(f-6)*d),(5,4.45,5.36),STONE,3.11)
    for side in (-1,1):
        for i in range(5):
            b.ell((side*(.52+.09*i)*a,1+(i%3),(.65-.27*i)*f),
                  (5.1+n*.016,3.61+1.5*(i%3),5.78),STONE,2.53)
    if mode=="root":
        # Truncated old oak, a ring of exposed roots across the slope.
        b.ell((-a*.21,H*.87,-f*.24),(9.2,16,9.2),BARK,3.47)
        b.ell((-a*.21,H*.87+15,-f*.24),(6.4,5.2,6.41),0)
        for i in range(8):
            ang=(i+.15)*pi/4
            dx,dz=cos(ang),sin(ang)
            b.trail((-a*.2,H*.91,-f*.24,5.12),(-a*.17+dx*a*.37,H*.84,dz*f*.4,3.92),
                    (dx*.67*a,H*.49,dz*f*.68,2.58),(dx*.96*a,2,dz*f*.93,1.65),id=BARK)
        b.trail((-a*.24,H,0,4.76),(-13,H*.77,f*.4,3.43),(-20,10,f*.73,2.87),(-19,2,f*.9,1.55),id=BARK)
    if mode=="stone":
        for i in range(3):
            b.ell((-a*.21+i*1.5,H*(1.06+i*.12),-f*.3),(13-i*2,5-i,10-i),STONE,2.77)
    if mode in ("fox","twin"):
        for side in (-1,1):
            xx=side*a*.39
            b.ell((xx,H*.72,-4),(6,8,7.81),EARTH)
            for i in range(4):
                b.stick((xx+i-2,H*.79,-4),(xx+side*(i*2-2),H*(1.05+.057*(i%3)),-4+i),1.46,.79,id=TURF)
        if mode=="fox":
            b.ell((0,24.5,f-8.5),(10.8,8.78,5.86),STONE,4.56)
            b.pads((0,25.2,f-2.69),1.25,EARTH)
        else:
            for sgn in (-1,1):
                b.trail((sgn*17,0,f-5,2.73),(sgn*18,16,f-7,2.52),(sgn*13,23,f-8,2.31),(0,26,f-9,2.76),id=BARK)
            for j in range(7):
                b.ell((a*(j-3)*.16,1+H*(1-((j-3)*.14)**2),0),(5.39,4.24+(j%3)*2,5.44),STONE,3)
            b.box((0,22,f-8),(5,5,3),BARK)
            for sign in (-1,1):
                b.stick((0,24,f-5),(sign*4,20,f-5),1.32,1.32,WHITE)
    # One central room under the hill, with a second sleeping pocket on large lots.
    b.ell((0,0,-2),(a*.56,H*.59,f*.61),0,2.88)
    if n>=96: b.ell((a*.46,0,-f*.12),(a*.21,14,f*.41),0,2.82)
    return b.finish(mode=="twin")

@home("Fox Burrow • Pawstone Bank","mlc",(-14,12),finish=True,stone="granite",direct=True)
def fox_burrow(n): return bank(n,"fox")

@home("Fox Burrow • Old Oak Roots","mlc",(18,15),finish=True,stone="chert",direct=True)
def old_oak(n): return bank(n,"root")

@home("Badger Pass • Two Exits","mlc",(-17,14),finish=True,stone="granite",direct=True)
def badger_pass(n): return bank(n,"twin")

@home("Pika Den • High Cairn","mlc",(22,12),stone="sandstone",direct=True)
def cairn_den(n): return bank(n,"stone")

def house(n,mode):
    f=n//2
    w={64:48,96:80,160:112}[n]
    a=w*.5
    eaves=21+n//6
    gable=eaves+int(.59*a)
    b=Plot(w, min(n,gable+20),n)
    x,y,z=b.x,b.y,b.z
    end=f-6
    # Sawn boards with narrow shadow gaps and a continuous inner lining.
    line=gable-abs(x)*.69
    b.put((abs(x)<=a-5)&(abs(z)<=end)&(y<line),BARK)
    b.put((abs(x)<=a-8)&(abs(z)<=end-4)&(y<line-4),0)
    for yi in range(1,eaves,5):
        for sign in (-1,1):
            b.box((sign*(a-5),yi,0),(1,1,end-1),0)
            b.box((0,yi,sign*end),(a-6,1,1),0)
    for sign in (-1,1):
        for rear in (-1,1):
            b.box((sign*(a-6),eaves/2-1,rear*(end-1)),(2.1,eaves/2+1,2.81))
    # Shingles and raised caps along both verges.
    b.put((abs(z)<=f-1)&(y>=line-1)&(y<line+2.16+((z+f)%8)*.177),RUST)
    b.put((abs(z)>=f-4)&(y>=line-1.5)&(y<=line+5),STONE)
    b.box((0,gable+2,0),(2.1,2,f),INK)
    for sign in (-1,1): b.box((sign*(a-1.5),gable-a*.69+1,0),(1.6,3,f))
    b.box((0,gable*.27,end),(11.96,gable*.28,2.4))
    b.ell((0,15,end+1),(11.88,5.97,2.58),STONE,2.84)
    if mode=="dog":
        h=23+(n//96)*4
        b.box((0,h,end+1),(13,5.59,2.36),CARAMEL)
        b.box((0,h,end+3),(8,1.52,1.23),WHITE)
        for d in (-1,1):
            for k in (-1,1): b.ell((d*7.46,h+k*1.47,end+3),(2.25,1.88,1.82),WHITE)
        # Leaded windows with small openings, below crawl clearance.
        for d in (-1,1):
            for t in (-1,1):
                for h in (11,18):
                    b.box((d*(a-5),h,t*4),(6,2.74,2.88),0)
            b.box((d*(a-4),7.57,0),(2.94,1.41,9))
    if mode=="cat":
        for d in (-1,1):
            for k in range(13):
                b.box((d*(a*.57+k*.19),gable-a*.362+k,end-3),(6.5-k*.46,1.1,4))
            b.ell((d*8.16,20,end+2.97),(3.72,2.1,1.73),BRASS)
            b.ell((d*8.16,20,end+4.12),(.88,2,1.06),INK)
            for j in range(3):
                b.stick((12*d,9+j*2.73,end+1),((a-4)*d,7+j*4.56,end+1),.93,id=STONE)
        b.ell((0,19.7,end+3),(3.2,2.38,2),ROSE)
        # A little chimney above the ridge.
        b.box((a*.43,gable-1,-f*.34),(4,10.6,4))
        b.box((a*.43,gable+9,-f*.34),(5.6,2.64,5.6))
        b.box((a*.43,gable+10,-f*.34),(2.2,6,2.2),0)
    b.put((abs(x)<9)&(y<=15)&(z<end-3.1)&(z>-end+4),0)
    return b.finish()

@home("Kennel • The Bone Inn","mlc",(-31,16),finish=True,direct=True)
def bone_inn(n): return house(n,"dog")

@home("Cat Cottage • Whisker Windows","mlc",(-23,12),direct=True)
def cat_cottage(n): return house(n,"cat")

def tunnel(n,mode):
    w={48:48,64:48,96:80,160:80}[n]
    a=w*.5
    z0=n/2
    b=Plot(w,w,n)
    x,y,z=b.x,b.y,b.z
    if mode=="wood":
        r=a-2
        dist=np.sqrt(x*x+(y-(a*.63))**2)
        t=np.arctan2((y-a*.63),x)
        rad=r+1.12*np.sin(t*14+z*.03)+.59*np.sin(t*7-z*.27)
        b.put(dist<=rad,BARK)
        b.put((dist<=r-1.1)&(abs(z)>z0-2.4),CARAMEL)
        for j in range(10,int(r-1),4): b.put((abs(dist-j)<.55)&(abs(z)>z0-2.4),BARK)
        b.put((dist<=r-3.3)&(abs(z)<z0-7),0)
        b.put((abs(x)<a*.51)&(y<14)&(abs(z)<z0-7),0)
        for sign in (-1,1):
            b.ell((sign*.52*a,1,sign*z0*.52),(a*.36,4.31,5.61))
        if n>=64:
            b.trail((-.32*a,1.39*a,-.28*z0,5.6),(-.74*a,1.74*a,-.25*z0,4.48),
                    (-.79*a,1.84*a,-z0*.12,3.3),id=BARK)
            for j in range(3):
                top=a*(1.26-.069*j)
                b.stick((.61*a,top,z0*.41-5*j),(.87*a,top+2,z0*.41-5*j),2.73,id=WHITE)
                b.ell((.87*a,top+3,z0*.41-5*j),(3.12,2.1,4.37),RUST)
    else:
        deck=22 if mode=="stone" else 24
        b.box((0,deck/2,0),(a,deck/2,z0))
        b.put((abs(x)<a-4)&(abs(z)<z0-5)&(y<deck-4),0)
        for j in range(1,deck,5):
            b.put(((abs(x)>=a-1)|(abs(z)>z0-1))&(abs(y-j)<1),0)
            b.put((((z+(j%2)*5)%10)<1)&(abs(x)>a-1)&(y>j)&(y<j+5),0)
        if mode=="bridge":
            for d in (-1,1):
                for j in range(0,n,8):
                    b.box((d*(a-2),deck+3,j-z0+3),(1.61,5.4,1.8))
                b.box((d*(a-2),deck+8,0),(2.04,1.55,z0))
                for j in (-1,1): b.ell((d*(a-2),deck+10,j*(z0-3)),(2.04,3.18,2.68))
            for j in range(0,n,6): b.box((0,deck,j-z0+2.5),(a-3,1.2,2.5))
        else:
            for d in (-1,1):
                b.box((d*(a-1.5),deck,0),(1.54,3,z0))
                b.box((0,deck-1,d*(z0-1.37)),(a,2,1.41))
    return b.finish(True)

@home("Hollow Log • Wren and Bracket","bmlc",(-28,15),finish=True,direct=True,stone="granite")
def hollow_log(n): return tunnel(n,"wood")

@home("Rabbit Run • Under the Wall","bmlc",(-21,15),direct=True)
def brick_run(n): return tunnel(n,"stone")

@home("Otter Bridge • Low Crossing","bmlc",(-31,21),direct=True)
def otter_bridge(n): return tunnel(n,"bridge")

def cap(n,mode):
    r=n//2-8 if mode=="mushroom" else n//2
    wall=int(r*.61)
    h=int(20+r*.38)
    b=Plot(2*r,n,2*r)
    x,y,z=b.x,b.y,b.z
    rad=np.sqrt(x*x+z*z)
    if mode=="mushroom":
        b.put((rad<wall+np.cos(y*.19)*1.86)&(y<h+2),WHITE)
        b.put((rad<wall-5)&(y<h-2),0)
        dome=(rad/r)**2+((y-h)/(.61*r))**2
        b.put((dome<=1)&(y>=h-3),RUST)
        b.put((dome<=1)&(y>=h-3)&(y<h),STONE)
        b.put((dome<=.68)&(y>h+2),0)
        for i in range(9):
            t=2*pi*i/9
            ss=.72 if i%2 else .48
            b.ell((ss*r*cos(t),h+.59*r*(1-ss**2)**.5,ss*r*sin(t)),(.12*r,.086*r,.12*r),WHITE)
        b.ell((0,h+.56*r,0),(.16*r,.091*r,.16*r),WHITE)
    if mode=="silo":
        b.put((rad<wall)&(y<h+11))
        b.put((rad<wall-4)&(y<h+7),0)
        for j in range(3,h+8,6): b.put((rad>wall-1.6)&(abs(y-j)<1),0)
        b.put((rad<wall+3)&(y>=h+8)&(y<h+13))
        for i in range(10):
            t=2*pi*i/10
            b.ell((wall*cos(t),h+14,wall*sin(t)),(4,4,4),STONE,5)
        b.ell((0,h+11,0),(wall-1,6,wall-1))
        b.pads((0,22,wall-.34),1.16)
    b.box((0,9,wall-1),(10.99,9,4.25))
    b.ell((0,15,wall-1),(11.1,5.61,5.26),STONE,3.14)
    return b.finish()

@home("Mouse House • Fly Agaric","mlc",(-19,12),finish=True,direct=True)
def toadstool(n): return cap(n,"mushroom")

@home("Kitten Keep • Round Tower","mlc",(21,15),direct=True)
def kitten_keep(n): return cap(n,"silo")
