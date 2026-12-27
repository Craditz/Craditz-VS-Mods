"""Kitchen window cats, alley cats and kittens."""
from studio import *
cat=collection("Cats",(-29,16))

def kitty(s,coat=1,asleep=False,ruff=False,pattern="",fold=False):
    # Short bridge, prominent whisker pads, outlined almond eyes.
    muzzle=WHITE if pattern in ("tux","tabby","calico") else coat
    mask=INK if pattern=="seal" else coat
    s.egg((0,0,0),(8.84,8.47,10.31),n=2.15,mat=coat)
    s.egg((-4.73,-1.78,0),(5.2,5.5,8.31),mat=mask)
    s.egg((-6,-6.61,0),(4.2,1.92,4.35),mat=muzzle)
    if pattern in ("tux","calico"):
        s.path((-9.5,-3,0,(4,4.5,3.48)),(-8.34,2,0,(1.98,2.1,1.15)),mat=WHITE,paint=True)
    if pattern=="calico":
        s.egg((0,5.2,6),(12,7,6),paint=True,mat=RUST)
        s.egg((0,5.2,-6),(11,8,5.8),paint=True,mat=INK)
    if pattern=="tabby":
        for i in (-1,0,1):
            s.egg((-4,7.78,3*i),(7.56,4.65,1.05),tilt=16,mat=CARAMEL,paint=True)
    for d in (-1,1):
        if ruff:
            for j in range(3):
                s.path((0,1-j*2,7*d,4.3),(4,-1-j*3,10.55*d,(4,2.8,3)),
                       (8,-2-j*3,(13-j*.54)*d,.86),mat=coat)
        e=s.at((1.5,4,d*6.35),tilt=-7,roll=19*d)
        ear=mask
        if pattern=="calico": ear=INK if d<0 else RUST
        if fold:
            e.path((0,0,0,4.41),(0,3.21,d*1.8,(3.78,3.3,3.9)),(-4.28,1.2,d*3,1.84),mat=ear)
        else:
            e.path((0,0,0,(4.72,4.27,5.34)),(.42,4.17,0,(3.58,4.68,4.03)),
                   (1,10.23 if not ruff else 13,0,.87),mat=ear)
            e.cut((-2.47,4.8,-.41*d),(2.97,5.68,2.97),-10)
        eye=s.at((-7.29,.3,5.38*d),yaw=33*d,roll=d*15)
        eye.egg((1,2,0),(1.52,1,3.98),mat=mask)
        if asleep:
            eye.cut((-.19,-.37,0),(1.89,.63,3.32),roll=8*d)
        else:
            eye.cut((-.2,.1,0),(2.53,2.36,3.19))
            eye.egg((.56,-.25,0),(1.7,1.8,2.14),mat=ICE if pattern=="seal" else BRASS)
            eye.egg((-.86,-.27,d*.11),(.48,1.53,.65),mat=INK)
            if pattern=="": eye.cut((-1.42,-.24,d*.11),(.88,1.59,.49))
        s.egg((-8.41,-4.59,2.31*d),(3.06,2.48,3.54),mat=muzzle)
        for j in (0,1):
            s.cut((-10.5,-4.1-j*1.17,d*(4.29-j*.12)),(.78,.31,1.67),roll=d*(15-15*j))
    s.egg((-10.85,-2.85,0),(1.35,1.22,1.82),n=2.56,mat=ROSE if pattern=="calico" else INK)
    s.cut((-11.1,-5.83,0),(1.61,1.61,.47))

def foot(s,p,scale=1,tilt=0,coat=1):
    b=s.at(p,scale=scale,tilt=tilt)
    b.egg((0,0,0),(3.68,2.44,2.83),mat=coat,n=2.48)
    for d in (-1,1): b.cut((-3.43,.68,d*.97),(1.38,1.81,.32),tilt=10)

def yarn(s):
    s.egg((0,0,0),(7.4,7.4,7.4),mat=ROSE)
    for yaw,tilt in ((22,-35),(74,58)):
        for u in (-1.8,.26,2.26):
            arc(s.at((0,0,0),tilt=tilt,yaw=yaw),(0,0,u),7.08,0,360,.86,mat=ROSE)

def stripes(s,offset,level):
    for d in (-1,1):
        for i in range(5):
            x=offset-9+5*i
            s.egg((x,level+6,d*7.63),(1.23,9.3-(i%2)*2,6),tilt=i*4-8,paint=True,mat=CARAMEL)

def windowsill(s,coat=1,look=-45,angle=0,pattern="",mane=False,fold=False,reach=0):
    footmat=WHITE if pattern in ("tux","calico") else INK if pattern=="seal" else coat
    tail=INK if pattern in ("tux","calico","seal") else coat
    s.base(.75,0,23,18.5,h=3.73,n=3.2)
    s.egg((6,15,0),(13.6,13.8,11),mat=coat)
    s.path((3,17,0,(11,11,10.6)),(-4,31,0,(9.52,11.61,9.05)),(-5,39,0,7.33),mat=coat)
    if pattern in ("tux","calico") or mane:
        s.egg((-9,30,0),(6.22,9.84,7.73),mat=WHITE)
        for i in range(-2,3):
            s.path((-11,31,i*2.67,3.03),(-13,22+abs(i)*1.95,i*2.66,1.39),mat=WHITE)
    for d in (-1,1):
        s.egg((3.84,12,d*7.34),(10.2,8.63,5),tilt=21,mat=coat)
        foot(s,(-.5,5.7,9.81*d),coat=footmat)
        if reach and d==1:
            s.path((-7,31,6,4.13),(-14,26,8,3.44),(-20,reach,7,2.66),mat=coat)
            foot(s,(-21,reach+1,7),tilt=-68 if reach>32 else -16,coat=footmat)
        else:
            s.path((-6,30,5*d,4.36),(-7.56,18,5*d,3.11),(-8.87,6,4.45*d,2.55),mat=coat)
            foot(s,(-10.3,5.64,4.51*d),coat=footmat)
    if pattern=="calico":
        s.egg((9,18,9),(7,8,7),mat=RUST,paint=True)
        s.egg((-5,29,7),(6,7,5),mat=INK,paint=True)
        s.egg((7,17,-7),(10.3,8,7),mat=INK,paint=True)
    if pattern=="tabby": stripes(s,2,16)
    kitty(s.at((-7,42,0),yaw=look,tilt=angle,roll=9 if fold else 0,scale=1.05),coat,
          pattern=pattern,ruff=mane,fold=fold)
    r=5 if mane else 2.86
    s.path((12,13,0,r),(18,8,4,r),(16,6.8,12,r),(5,6.26,16,r),(-8,6.2,15,r*.92),
           (-16,6.28,10,r*.82),(-16,6,3,r*.66),mat=tail)

@cat("Tuxedo Cat • Black Tie",view=(-37,12),finish=True,stone="whitemarble")
def tuxedo(s): windowsill(s,INK,-50,pattern="tux")

@cat("Calico • Lucky Paw",view=(-37,12),finish=True)
def calico(s): windowsill(s,WHITE,-49,-9,pattern="calico",reach=36)

@cat("Maine Coon • Winter Collar",view=(-25,13),stone="chalk")
def coon(s): windowsill(s,look=-30,mane=True)

@cat("Siamese • Moth Watch",view=(-13,13),finish=True)
def siamese(s): windowsill(s,WHITE,-26,-36,"seal")

@cat("Fold • Tea Time",view=(-36,14))
def folded(s): windowsill(s,look=-54,fold=True,reach=22)

def loafbody(s,coat,asleep=True,turn=-55,pattern="",curl=True):
    s.egg((4,13,0),(23.4,11.67,13.05),n=2.36,mat=coat)
    s.egg((14,12,6),(11,10,8.37),mat=coat)
    if pattern=="tabby": stripes(s,7,13)
    for d in (-1,1):
        s.egg((-10,9,d*7.36),(10.87,5.95,6.03),mat=coat)
        foot(s,(-18,6,d*5),coat=WHITE)
    kitty(s.at((-14,19,0),yaw=turn,tilt=7,scale=1.07),coat,asleep=asleep,pattern=pattern)
    if curl:
        s.path((18,13,0,4.2),(26,11,6,3.88),(23,8,13,3.54),(8,6,15,3.28),
               (-3,7,14,2.73),(-8,9,13,2.1),mat=coat)

@cat("Tabby • Freshly Baked Loaf",view=(-33,21),finish=True)
def loaf(s):
    s.base(0,0,32,20,h=4,n=3.3)
    loafbody(s,RUST,True,-46,"tabby")

@cat("Cat • Bookshelf Guardian",view=(-22,18))
def books(s):
    for i,rot in enumerate((3,-11,7)):
        b=s.at((0,4+i*7.1,0),yaw=rot)
        b.egg((0,0,0),(32,3.63,20),n=12)
        b.cut((1,0,20),(29,1.71,1.7),n=9)
        b.egg((-29,0,0),(4.6,3.95,20.37),n=5)
        for d in (-1,1): b.egg((-29,0,d*13),(4.95,4.31,1.71),n=4)
    loafbody(s.at((0,17,0)),1,False,-21,curl=False)
    s.path((18,31,0,4.3),(24,31,8,4),(23,27,17,3.86),(19,20,23,3.2),
           (18,9,24,3),(14,6,23,2.8),(10,7.5,24,1.6))

@cat("Kitten • Ball of Yarn",view=(-32,23),finish=True)
def tangle(s):
    s.base(-4,0,42,21,h=3.6,n=3.5)
    s.path((17,19,0,(11.5,11,10)),(-4,13,0,(13.2,9.57,10.2)),mat=SILVER)
    for d in (-1,1):
        s.egg((16,12,d*7),(9.4,9,5.83),tilt=20,mat=SILVER)
        foot(s,(10,5.64,d*7.7),coat=WHITE)
        s.path((-6,14,d*7,4.38),(-13,9,d*8,3),(-20,7+d,8*d,2.68),mat=SILVER)
        foot(s,(-22,7+d,d*8),coat=WHITE)
    s.path((22,22,0,3.86),(31,30,-2,3.04),(31,42,-3,2.72),(26,45,-3,2.6),(22,42,-2,1.94),mat=SILVER)
    kitty(s.at((-13,19,0),yaw=-23,tilt=14,scale=1.19),SILVER,pattern="tux")
    yarn(s.at((-31,11.19,5)))
    s.path((-32,6,10,1.14),(-27,4,16,1.16),(-19,4,16,1.17),(-14,4,13,1.09),
           (-9,4,17,1.04),(-1,4,18,1.03),(6,4,16,.86),mat=ROSE)

@cat("Cat • Morning Stretch",view=(-18,14),stone="whitemarble")
def stretch(s):
    s.base(-3,0,40,15,h=4,n=3.65)
    s.path((14,27,0,(10,10,9.21)),(3,20,0,(10,8,8.25)),(-10,12,0,(10,8,8.67)),blend=1.3)
    for d in (-1,1):
        s.path((13,26,6*d,5),(19,16,d*6,3.6),(17,6,6*d,2.83))
        foot(s,(15,6,d*6))
        s.path((-10,12,d*6,4.36),(-20,7,d*8,3.05),(-30+d*2,6,d*9,2.61))
        foot(s,(-32+d*2,6,d*9),1.16)
    kitty(s.at((-20,14,0),tilt=-12,yaw=-19),asleep=True)
    s.path((19,30,0,3.52),(30,36,0,3.05),(34,48,-1,2.62),(30,54,-1,2.4),(25,53,0,1.88))

@cat("Cat • Midnight Arch",view=(-16,10),stone="greenmarble")
def fright(s):
    s.base(0,0,38,14,h=4,n=3.88)
    s.path((-18,24,0,(9,9,9)),(-10,32,0,10),(2,36,0,9.65),(14,32,0,9.36),(20,23,0,9))
    for i in range(7):
        s.egg((-13+5*i,41-((i-3.1)**2)*.72,0),(2.1,6.3,3.42),tilt=-28+i*6)
    for d in (-1,1):
        z=d*5.56
        s.path((-17,26,z,4.13),(-16,15,z,2.97),(-20+d*3,6,z,2.53))
        foot(s,(-21.6+d*3,6,z))
        s.path((20,26,z,5.46),(19,18,z,3.86),(25,13,z,2.67),(25+d*3,6,z,2.43))
        foot(s,(23.56+d*3,6,z))
    kitty(s.at((-26,23,0),yaw=-54,tilt=-14))
    s.path((22,26,0,5),(31,28,0,4.6),(37,39,0,4.7),(37,50,-1,5.14),
           (30,58,-2,4.6),(25,58,-3,2.2))

@cat("Cat • Along the Fence","mlc",(-23,13))
def prowl(s):
    for d in (-1,1):
        s.egg((24*d,10,0),(4.56,10,4.86),n=9)
        s.egg((24*d,3,0),(6,3,6),n=10)
    s.egg((0,18,0),(40,3.7,6),n=10)
    s.path((-14,37,0,(11,8.1,8)),(5,39,0,(11,7,7)),(16,40,0,9.14))
    for d in (-1,1):
        for x in (-14,16):
            p=x-7*d
            s.path((x,38,d*4.6,4),(x+d*2,30,d*4.1,3),(p,24,d*3,2.26))
            foot(s,(p-1.4,23.73,3*d))
    kitty(s.at((-24,38,0),yaw=-27,tilt=13))
    s.path((20,41,0,3.2),(32,47,0,2.8),(39,56,3,2.48),(45,56,4,2.18),(50,52,3,1.67))

@cat("Kittens • Hide and Seek","mlc",(-18,18))
def parcel(s):
    b=s.at((0,0,0),yaw=5)
    b.slab((0,12,0),(29,12,17.4),10)
    b.cut((0,24,0),(26,20,14.43),n=10)
    b.cut((0,1.32,0),(8.16,12,22),n=4)
    for d in (-1,1):
        b.egg((d*31,23,0),(6.7,1.3,17.3),tilt=-23*d,n=9)
        b.egg((0,22,d*20),(28.7,1.28,6),roll=-28*d,n=9)
    kitty(s.at((2,8,17),yaw=-72,scale=.79))
    for d in (-1,1):
        t=s.at((14*d,0,0))
        t.egg((0,19,0),(9.9,16,9.6))
        kitty(t.at((0,33+d*2,4),yaw=-76-d*32,roll=d*13,scale=.89))
        t.path((0,21,7,3.89),(-3,25,13,3.11),(-4,25,19,2.83))
        foot(t,(-4,25,20))

@cat("Cat • Sunbeam Dream",view=(-24,32))
def curled_cat(s):
    s.egg((0,5,0),(27,5.41,23),n=3)
    s.egg((0,5,0),(27.57,1.25,23.63),n=3)
    arc(s.at((0,15,0),roll=94),(0,0,0),(13.2,10.6),116,376,10.2,segments=24)
    kitty(s.at((-12,17,6),yaw=-115,tilt=16,roll=12),asleep=True)
    s.egg((8,16,4),(12.32,9.65,12.3))
    s.path((17,17,-3,5.23),(20,14,8,4.99),(13,13,16,4.65),(1,13,19,4.13),
           (-8,12,16,3.52),(-12,12,11,2.66))

@cat("Cat • The Great Fish Thief","mlc",(-56,15))
def thief(s):
    s.base(-2,0,32,17,h=4,n=3.65)
    s.path((-11,22,0,9.64),(4,21,0,(11,7.57,8.23)),(14,24,0,9.46))
    for d in (-1,1):
        for x in (-10,14):
            p=x+d*5.33
            s.path((x,23,d*6,4.54),(x+1,14,d*5.61,3.65),(p,6,d*5.56,2.46))
            foot(s,(p-1.38,6,d*5.56))
    s.path((17,27,0,3.24),(25,31,1,2.82),(29,44,3,2.41),(34,46,5,1.9))
    s.egg((-14,27,0),(8.66,9.8,8.23))
    h=s.at((-19,32,0),yaw=-26,tilt=4)
    kitty(h)
    f=h.at((-13.1,-6.54,0),yaw=90,tilt=-16)
    f.egg((0,0,0),(15.33,6.03,3.68))
    f.path((2,4,0,1.76),(6,9,0,1.27),(8,4,0,1.47))
    f.egg((-9.7,1,3.12),(1.59,1.63,1.27))
    f.cut((-6.2,.2,3.84),(1,4.13,1.33),tilt=-10)
    for d in (-1,1):
        f.path((11,0,0,2.83),(18,3.16*d,0,(3.52,2.87,2.07)),(23,7.5*d,0,1.11))

@cat("Kittens • Nose to Nose","mlc",(-8,16),stone="whitemarble")
def together(s):
    s.base(0,0,38,18,h=4,n=3)
    for d in (-1,1):
        k=s.at((d*16,1,0),yaw=0 if d>0 else 180,mirror=d<0,scale=.84)
        k.egg((3,17,0),(13,16,11))
        k.egg((-2,27,0),(10,13,10))
        kitty(k.at((-8,37,0),yaw=-16,tilt=d*5,scale=1.18),asleep=d<0)
        for z in (-6,6):
            k.path((-5,21,z,4.52),(-9,6,z,2.98))
            foot(k,(-10,5.24,z))
        k.path((8,12,0,3.87),(19,8,2,3.59),(23,13,6,3.1),(22,24,7,2.58),(19,26,7,1.61))
