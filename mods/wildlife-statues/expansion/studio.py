"""Hearth and Hollow studio. Build on the signed distance and CBP tools in the first workshop."""
from pathlib import Path
from dataclasses import dataclass
from math import cos, sin, radians, pi
import sys, importlib, hashlib
import numpy as np

HERE = Path(__file__).resolve().parent
WORK = HERE.parent
sys.path.insert(0, str(WORK))
from sculptures.clay import Clay, connect
from sculptures.den import paw, canine
from build import encode_blueprint
OUT = WORK / "output" / "hearth"
CACHE = OUT / "meshes"
STONE, WHITE, INK, CARAMEL, BRASS, RUST, ICE, DUSK, AURORA, SUN, IRIS, PLUM, TEAL, EARTH, BARK, TURF, SILVER, ROSE, MINT, PEARL = range(1,21)
# Vanilla blocks only. 1 is always the player's original material.
MATERIALS = ["", "", "creativeblock-79","creativeblock-66","creativeblock-3","creativeblock-36",
             "creativeblock-34","creativeblock-48","creativeblock-21","creativelight-48","creativelight-36",
             "creativeblock-56","creativeblock-24","creativeblock-16","soil-medium-none","log-placed-oak-ud",
             "creativeblock-8","creativeblock-74","creativeblock-61","creativeblock-46","creativelight-79"]
RGB = [(0,0,0),(226,208,177),(232,229,220),(39,36,43),(143,92,55),(213,158,49),(202,95,36),
       (51,190,205),(54,62,135),(98,254,255),(255,206,73),(138,53,205),(96,55,137),(52,134,133),
       (122,84,57),(86,59,42),(106,139,64),(149,157,161),(193,48,115),(53,186,135),(255,254,231)]
SIZES = {"s":("Small",32),"m":("Medium",64),"l":("Large",96),"c":("Colossal",160)}
INDEX = {}

@dataclass
class Piece:
    category: str
    title: str
    key: str
    make: object
    sizes: str
    finish: bool
    view: tuple
    stone: str
    direct: bool
    def slug(self,tier):
        return "hh-" + self.key.replace("_","-") + "-" + SIZES[tier][0].lower()
    def name(self,tier):
        return self.title + " (" + SIZES[tier][0] + ")"
    def sample(self,tier):
        span=SIZES[tier][1]
        stamp=hashlib.sha256(f"{self.key} {tier} {span}".encode())
        for f in [HERE/"studio.py", HERE/(self.make.__module__+".py"),
                  WORK/"sculptures"/"clay.py",WORK/"sculptures"/"den.py",WORK/"sculptures"/"motifs.py"]:
            stamp.update(f.read_bytes())
        for f in getattr(self.make,'sources',[]):
            stamp.update((HERE/f).read_bytes())
        dest=CACHE/(self.slug(tier)+"-"+stamp.hexdigest()[:12]+".npz")
        if dest.is_file():
            with np.load(dest) as archive:
                return archive['vox']
        if self.direct:
            a=self.make(span)
        else:
            s=Clay()
            self.make(s)
            # On coarse grids a tip can miss its neighbour by one sample.
            # Search a narrower scale, keeping every stroke and face connectivity.
            for target in range(span,span-3,-1):
                try:
                    a=s.fire(target)
                    break
                except ValueError:
                    if target==span-2: raise
        if not self.finish:
            a=(a!=0).astype('u1')
        assert a.dtype==np.uint8 and a.max()<len(MATERIALS) and (a==1).any(), self.key
        assert max(a.shape)<=span and a[:,0,:].any()
        dest.parent.mkdir(exist_ok=True,parents=True)
        np.savez_compressed(dest,vox=a)
        return a

def collection(category,default_view=(-24,15)):
    def piece(title,sizes="smlc",view=None,*,finish=False,stone="limestone",direct=False,uses=()):
        def wrap(fn):
            key=fn.__name__
            assert key not in INDEX
            fn.sources=uses
            INDEX[key]=Piece(category,title,key,fn,sizes,finish,view or default_view,stone,direct)
            return fn
        return wrap
    return piece

def load():
    for m in ("hounds","cats","pasture","friends","spirits","havens","architecture","keepsakes","stories"):
        if (HERE/(m+".py")).exists():
            importlib.import_module(m)
    return INDEX

def arc(s,center,r,start,end,width,*,depth=1,segments=16,mat=1):
    """In the XY plane, counterclockwise from right."""
    rx,ry=(r,r) if np.isscalar(r) else r
    x,y,z=center
    s.path(*[(x+rx*cos(t),y+ry*sin(t),z,(width,width,width*depth))
             for t in np.linspace(radians(start),radians(end),segments+1)],mat=mat)

def jewel(s,p,r,mat=1):
    s.egg(p,(r,r,r*.52),tilt=45,n=9,mat=mat)

def star(s,p,r,mat=1):
    for ang in (0,90,180,270):
        b=s.at(p,tilt=ang,scale=r)
        b.path((0,0,0,(.36,.38,.27)),(0,1.12,0,.06),mat=mat,blend=.04)

def pads(s,p,scale=1,tilt=0,mat=1,cut=False):
    b=s.at(p,scale=scale,tilt=tilt)
    for d in (-1,1):
        b.egg((d*1.36,-1.8,0),(2.4,2.1,1.64),-d*26,mat=mat,cut=cut)
        b.egg((d*1.62,3.3,0),(1.38,2.07,1.2),-d*8,mat=mat,cut=cut)
        b.egg((d*4.54,1.34,0),(1.28,1.85,1.13),-d*25,mat=mat,cut=cut)
    b.egg((0,-.52,0),(2.36,2.18,1.77),mat=mat,cut=cut)

def whisker(b,x,y,z,scale=1):
    for d in (-1,1):
        for j in range(2):
            b.cut((x,y-j*.95,z*d),(.95*scale,.29*scale,.78*scale),tilt=10-j*13)
