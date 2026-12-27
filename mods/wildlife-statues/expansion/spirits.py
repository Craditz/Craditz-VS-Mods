"""Original mythical animals and foxes for the hill above the village."""
from studio import *
from cats import kitty,foot
from pasture import horsehead,legs
from sculptures.motifs import flower
myth=collection("Hill spirits",(-23,13))

def vixen(s,coat=DUSK,eye=ICE,inner=INK,angel=False,asleep=False,wolf=False):
    f=Clay()
    canine(f,wolf=wolf,color=True,ears=7 if not wolf else -6,asleep=asleep)
    for lo,hi,a,axes,d,r,t,n,blend,mat,cut,paint in f.parts:
        # Keep the original ear and cheek detail at every orientation.
        b=s.at(tuple(a))
        b.axes=b.axes@axes
        m={1:coat,2:WHITE,3:inner}[mat]
        if mat==3 and abs(a[0])<11 and abs(a[1])<3: m=eye
        b.stroke((0,0,0),r,tuple(d),t,n,blend=blend,mat=m,cut=cut,paint=paint)
    if angel:
        star(s.at((-8.81,3.23,0),yaw=90,tilt=-17),(0,0,0),3.3,ICE)
        for d in (-1,1):
            s.path((2,7,d*7,1.98),(6,16,d*10,1.31),(10,22,d*12,.53),mat=ICE)
            s.path((-3,-1,8*d,1.52),(2,-1,10*d,1.14),(8,1,12*d,.55),mat=ICE)

def plume(s,light=True):
    # A sweep of northern sky. The two fins almost, but never quite, meet at the tip.
    s.path((0,0,0,5.63),(13,0,1,(8,7.94,7.24)),(23,6,0,(10,10.66,8.77)),
           (29,19,-1,(10.18,10.37,8.33)),(27,31,-1,(9.3,9.82,7.68)),
           (18,41,1,7.22),(11,49,3,4.92),(10,59,5,1.04),mat=DUSK)
    for d in (-1,1):
        s.path((11,-3,4*d,3.48),(22,2,7*d,4.21),(30,14,7*d,3.98),(29,26,6*d,3.83),
               (22,35,5*d,3.63),(14,40,4*d,2.38),(8,48,4*d,1.04),mat=TEAL)
        s.path((16,-1,6*d,2.03),(24,6,8*d,2.39),(29,16,8*d,2.24),(27,25,7*d,1.9),
               (20,32,6*d,1.2),(14,35,5*d,.72),mat=AURORA if light else ICE)
        s.path((28,15,0,5.4),(39,26,1*d,4.15),(41,38,2*d,2.5),(38,46,3*d,.74),mat=ICE)
    s.path((25,35,0,7.1),(18,41,1,7.51),(11,49,3,5.23),(10,58,5,2.34),(14,65,3,.86),mat=ICE)
    s.path((23,38,2,4.56),(18,43,4,4.74),(12,50,5,3.86),(11,57,6,2.04),(14,65,3,1.01),
           mat=AURORA if light else WHITE)
    s.path((23,39,-2,4.37),(26,49,-4,3.6),(23,59,-2,2.43),(24,65,0,.77),mat=MINT)
    for k in range(3):
        star(s,(32-k*2.45,16+k*6,8.86-k*.46),2.28 if k==1 else 1.68,WHITE)

def fox_stand(s,coat=DUSK,headtilt=-16,headturn=-29,sky=False):
    s.path((-12,28,0,(10.5,11.64,9.87)),(4,27,0,(12,8.41,8)),(18,28,0,(10,10,9)),mat=coat)
    s.path((-12,27,0,9.79),(-18,37,0,9.13),(-20,42,0,7.58),mat=coat)
    s.path((-19,21,0,4.21),(-22,32,0,7.52),(-24,39,0,6.72),mat=WHITE)
    for d in (-1,1):
        x=d*4.13
        s.egg((-13,27,5.22*d),(7.4,10.14,5),tilt=9,mat=coat)
        s.path((-14,25,d*6,4.22),(-13,17,d*6,3.17),(-15+x,9,6*d,2.41),mat=coat)
        s.path((-13+x*.16,16,d*6,3.1),(-15+x,8,6*d,2.58),mat=INK)
        paw(s,(-16.56+x,7,6*d),0,.94,INK)
        s.egg((17,24,d*5.42),(7.2,10.64,5.74),tilt=-13,mat=coat)
        s.path((14,22,6*d,4.15),(23-x,14,6*d,3.18),(21-x,7,6*d,2.55),mat=coat)
        s.path((23-x,14,6*d,3.08),(21-x,7,6*d,2.59),mat=INK)
        paw(s,(19.42-x,7,6*d),0,.95,INK)
        for j in range(3):
            s.path((-20+j*3.51,34,d*6,3.96),(-17+j*3.57,27+j,9*d,3.45),
                   (-13+j*3.58,24+j,10*d,.78),mat=WHITE if j<2 else coat)
    vixen(s.at((-22,45,0),tilt=headtilt,yaw=headturn,scale=1.07),coat,ICE if sky else INK,angel=sky)

@myth("Aurora Fox • Sky Weaver",finish=True,view=(-18,11),stone="whitemarble")
def aurora(s):
    s.base(4,0,43,18,h=5,n=3.5)
    fox_stand(s,headtilt=-25,headturn=-31,sky=True)
    plume(s.at((22,30,0),tilt=-8,scale=.94))
    for x,y,z,k in [(-6,4,12,5.7),(30,5,-6,10.73),(34,4,0,7.21),(28,4,9,4.83)]:
        s.egg((x,y,z),(k*.55,k,k*.55),tilt=-19,n=2.1,mat=STONE)

@myth("Fox • Black Stockings",finish=True,view=(-25,13),stone="limestone")
def redbrush(s):
    s.base(3,0,42,17,h=5,n=3.43)
    fox_stand(s,RUST,headtilt=-4,headturn=-51)
    s.path((22,29,0,5.78),(31,25,1,7.41),(39,16,2,(9.6,9.32,8.72)),
           (50,12,2,(9.63,7.13,7.56)),(58,14,3,4.73),mat=RUST)
    s.path((49,12,2,7.24),(59,14,3,5.06),(67,19,4,1.36),mat=WHITE)

def fox_sit(s,coat,sky=False,eyes=INK,look=-44,chin=-9,napping=False):
    s.path((11,16,0,(14,11.4,11.69)),(2,24,0,11.84),(-7,38,0,9.44),mat=coat)
    s.path((-7,24,0,7.86),(-12,32,0,8.72),(-13,42,0,6.28),mat=WHITE)
    for d in (-1,1):
        s.egg((8,14,7*d),(12.46,9.35,6.37),tilt=18,mat=coat)
        paw(s,(-1,7,10*d),0,1.03,INK)
        s.path((-8,29,d*5.56,4.89),(-8,17,5*d,3.16),(-11,7,5*d,2.66),mat=coat)
        s.path((-8,18,5*d,3.07),(-11,7,5*d,2.75),mat=INK)
        paw(s,(-12.55,7,5*d),0,1.07,INK)
        for j in range(4):
            s.path((-10+j*2.9,35,6*d,4.26),(-8+j*3,29,8.49*d,3.41),
                   (-4+j*3,25+j*.48,10*d,.9),mat=WHITE if j<2 else coat)
    vixen(s.at((-11,44,0),yaw=look,tilt=chin,scale=1.15),coat,eyes,angel=sky,asleep=napping)

@myth("Fox • Rain at the Door",view=(-27,16),stone="sandstone")
def rainfox(s):
    s.base(0,1,33,24,h=5,n=2.8)
    fox_sit(s,1,look=-82,chin=6)
    s.path((17,17,0,6.13),(24,12,6,7.85),(18,11,16,7.7),(4,11,19,7.81),
           (-12,10,17,6.56),(-21,9,10,5.37),(-23,9,2,1.2))

@myth("Aurora Fox • Midnight Vow","mlc",(-32,13),finish=True,stone="whitemarble")
def nightfall(s):
    s.base(4,0,39,20,h=5,n=3.4)
    fox_sit(s,DUSK,True,ICE,-44,-7,True)
    plume(s.at((18,16,-2),tilt=13,scale=.91))
    for d in (-1,1):
        b=s.at((-23,5,11*d),tilt=19*d)
        b.path((0,0,0,3.7),(0,8,0,(2.93,4.83,3.08)),(1,14,0,.66),n=4,mat=ICE)
        b.path((2,1,2,2.61),(5,10,2,.85),mat=WHITE)

def ray(s,h,r=2.8,mat=BRASS):
    s.path((0,0,0,r*.83),(0,h*.36,0,(r,r*1.36,r)),(0,h,0,.63),n=4,mat=mat)

@myth("Sun Jackal • The Gilded Watch","mlc",(-26,12),finish=True,stone="sandstone")
def solstice(s):
    s.base(0,0,35,22,h=5,n=3.48)
    fox_sit(s,INK,False,BRASS,-43,-23)
    s.path((16,16,0,6.7),(24,12,3,6.3),(30,14,10,4.44),(33,22,14,2.51),(30,28,15,1.41),mat=INK)
    s.path((33,21,14,2.8),(30,28,15,2.17),(27,30,15,.81),mat=SUN)
    # A standing sun gate and a scarab pectoral, with a night-dark coat.
    b=s.at((0,42,-13),yaw=6)
    arc(b,(0,0,0),27,0,360,2.97,mat=BRASS,segments=48)
    for i in range(-5,7):
        t=radians(30*i)
        q=b.at((-27*sin(t),27*cos(t),0),tilt=30*i)
        ray(q,15 if i%3==0 else 9,3.27,BRASS if i%3 else SUN)
    for d in (-1,1):
        s.path((17*d,4,-13,4.3),(16*d,20,-13,3.16),mat=BRASS)
        s.path((-15,35,d*5,2.3),(-12,29,d*10,2.63),(-4,31,d*11,2.52),
               (6,38,d*9,2.03),(8,42,-12,2.01),mat=BRASS)
    jewel(s,(-10,27,11),3.23,SUN)

@myth("Dune Jackal • Keeper of Keys","mlc",(-33,12),stone="sandstone")
def ankh(s):
    s.base(2,0,41,19,h=5,n=3.42)
    fox_stand(s,1,0,-32)
    s.path((22,28,0,4.8),(33,24,0,4.03),(40,16,1,3.36),(47,15,1,2.49),(53,23,2,1.23))
    b=s.at((-37,34,9),yaw=19,tilt=-11)
    arc(b,(0,0,0),6,0,360,1.79)
    b.path((0,-5,0,2.13),(0,-24,0,1.95))
    for y in (-23,-18): b.path((0,y,0,1.82),(5,y,0,1.76))
    for d in (-1,1): s.path((-22,36,d*6,2.15),(-13,31,10*d,2.13),(-9,40,7*d,2.11))

@myth("Sailing Cat • Crescent Skiff","mlc",(-12,13),finish=True,uses=("cats.py",))
def crescent(s):
    s.base(1,0,29,14,h=4,n=3,mat=STONE)
    # A crescent carved from a thick roundel.
    s.egg((0,34,0),(31,32,7.2),n=2.23,mat=BRASS)
    s.cut((-13,43,0),(32,30,15.5))
    s.egg((1,7,0),(16,5,10),mat=BRASS)
    s.egg((-3,17,4),(10,11.33,8.22),mat=DUSK)
    s.egg((-7,23,5),(8,10,7.4),mat=DUSK)
    kitty(s.at((-10,32,5),yaw=-37,tilt=-25),DUSK,pattern="tux")
    for d in (-1,1):
        s.path((-9,22,d*5+5,3.64),(-12,12,d*5+5,2.68),mat=DUSK)
        foot(s,(-13,11,d*5+5),coat=WHITE)
    s.path((3,18,6,4.73),(12,14,7,3.55),(20,21,6,3.11),(18,26,5,2.56),(14,27,5,2.01),mat=DUSK)
    s.path((15,58,0,2.2),(9,63,0,2.08),(0,65,0,1.99),(-7,64,0,1.8),(-15,62,0,1.59),(-20,54,0,1.38),mat=BRASS)
    star(s,(-20,51,0),6,SUN)
    for i in range(4):
        angle=radians(-32+i*22)
        star(s,(25*cos(angle),34+26*sin(angle),4.24),2.1 if i%2 else 2.87,WHITE)

def wings(b,mat=1,tip=1,spread=1):
    for d in (-1,1):
        s=b.at((0,0,0),mirror=d<0,scale=spread)
        s.path((0,0,5,5.3),(6,11,13,6.1),(15,20,17,5.02),(26,28,20,3.65),(38,36,20,1.23),mat=mat)
        for j in range(7):
            s.path((2+j*2,4+j*2.1,9+j,4.55),(14+2.7*j,5+3.1*j,12+j,3.26),
                   (23+2.62*j,1+5.51*j,14+j*.91,1.07),mat=tip if j%2==0 else mat)
        for j in range(4):
            s.egg((8+j*4,7+j*4,15+j*1.6),(8.87,2.81,3.93),tilt=14+j*4,mat=mat)


@myth("Winged Foal • Skydancer","mlc",(-21,12),stone="whitemarble",uses=("pasture.py",))
def skyfoal(s):
    s.base(0,0,35,16,h=4,n=3.14)
    s.path((-13,27,0,(12.75,12,11)),(0,27,0,(13.52,9.73,9.72)),(15,28,0,11.39))
    legs(s,15,27,6.51,1.12,3.01,split=False)
    s.path((-14,28,0,10.4),(-19,43,0,9.11),(-25,49,0,7.51))
    horsehead(s.at((-27,50,0),yaw=-26,tilt=-11))
    for i in range(6):
        s.egg((-14-i*1.27,37+i*2.71,4),(4.87,7.2,4.41),tilt=24)
    s.path((20,33,0,5.51),(28,29,0,5.86),(35,20,1,4.81),(41,16,2,3.26),(47,18,3,1.3))
    wings(s.at((-7,32,0),tilt=9))

@myth("Star Hare • The Glass Warren","mlc",(-26,13),finish=True,stone="greenmarble")
def geode(s):
    s.base(0,0,32,18,h=5,n=3.33)
    s.egg((6,21,0),(17.1,17,13),mat=WHITE)
    s.egg((-4,31,0),(11,15.46,11.48),tilt=22,mat=WHITE)
    s.egg((22,20,0),(8,7.19,7.22),mat=SILVER)
    b=s.at((-11,44,0),yaw=-39,tilt=-7)
    b.egg((0,0,0),(11.68,11.31,11.17),mat=WHITE)
    for d in (-1,1):
        s.egg((4,15,d*9),(12.3,11.08,7.11),tilt=29,mat=WHITE)
        s.egg((-4.43,7,9*d),(11,3.56,4.7),mat=SILVER)
        s.path((-9,30,d*7,4.53),(-14,20,6*d,3.63),(-17,20,d*4,3.67),mat=WHITE)
        b.egg((-8,-4,3.51*d),(6.63,4.96,5.33),mat=WHITE)
        b.cut((-7.61,1.14,d*7.63),(3.22,3.33,3.1))
        b.egg((-7.41,.92,d*7.51),(2.43,2.77,2.78),mat=PLUM)
        e=b.at((2,6,5*d),tilt=-24+d*11,roll=17*d)
        e.egg((0,13,0),(5.08,17,5.17),mat=WHITE)
        e.cut((-3.64,13,0),(3.35,13,3.72))
        e.egg((-1.96,14,0),(1.35,11,2.42),mat=IRIS)
    b.egg((-14,-3,0),(1.84,1.39,2.37),mat=PLUM)
    star(s,(-18.69,23,0),8,AURORA)
    for i in range(7):
        q=s.at((12+i*2.54,4,14-(i-2)**2*.51),tilt=16-i*10)
        ray(q,12+7.15*(i%3),4.78,IRIS if i%2 else ICE)

@myth("World Turtle • The Last Orchard","mlc",(-30,17),stone="greenmarble")
def orchard(s):
    s.base(0,0,43,32,h=4,n=2.47)
    s.egg((0,18,0),(33,13.74,25.19))
    s.egg((0,14,0),(35,4.12,27.41))
    for i in range(12):
        t=2*pi*i/12
        s.egg((23*cos(t),22.14,17.91*sin(t)),(8.54,6.82,7.83),yaw=36*i,n=3.28)
    for d in (-1,1):
        for x in (-20,19):
            s.egg((x,10,19*d),(8.59,7.22,7.24),tilt=19)
            for j in (-1,0,1): s.egg((x-6,6.5,19*d+3*j),(4.02,2.36,1.82))
    s.path((-22,14,0,8.43),(-36,18,0,7.47),(-41,25,0,8.31))
    s.egg((-44,26,0),(12.38,9.22,10.17))
    for d in (-1,1):
        s.cut((-49,28,8*d),(2.97,2.46,2.46))
        s.egg((-48.89,27.78,7.47*d),(2,1.57,1.68))
        s.cut((-53,23,4*d),(5.14,.56,6.61),tilt=3)
    s.path((24,14,0,5.47),(39,10,0,1.36))
    s.path((4,29,0,9.63),(-1,41,0,6.42),(4,55,0,4.63),(4,68,0,3.66))
    for i in range(7):
        t=i*pi*2/7
        x,z=cos(t)*20,sin(t)*16
        h=51+(i%3)*7
        s.path((0,43,0,5.41),(x*.71,h-7,z*.81,3.69),(x,h,z,2.46))
        s.egg((x,h,z),(14,8.39,13.33))
        s.egg((x+3,h+4,z+3),(9.64,8.34,9))
        s.path((4,32,0,4),(x,27.3,z,1.53))
    s.egg((4,70,0),(18.16,11.7,15))

def nightwing(s):
    s.base(0,0,23,21,h=4,n=2.43)
    s.path((0,4,0,7.4),(3,22,0,4.96),(-5,34,0,4.22))
    s.path((-12,26,0,3.63),(15,30,0,4.1))
    for d in (-1,1):
        s.path((3,30,5*d,2.87),(3,39,5*d,2.66))
    s.egg((0,44,0),(13.53,17.32,13.58),tilt=11)
    s.path((9,46,0,6.14),(14,31,-1,6.41),(25,14,-2,(3.36,2.64,5.43)))
    s.egg((-5,60,0),(13.3,12.33,12.1))
    for d in (-1,1):
        s.path((-7,66,7*d,4.68),(-4,72,11*d,2.86),(-1,77,13*d,.83))
        e=s.at((-15,61,6*d),yaw=25*d)
        e.egg((0,0,0),(3.42,6.42,6.02))
        e.cut((-2.28,0,0),(3.71,4.85,4.72))
        e.egg((-1.76,0,0),(2.53,3.35,3.34),mat=SUN)
        e.egg((-3.94,-.4,0),(1.28,2.21,1.67),mat=INK)
    s.path((-15,59,0,3.42),(-20,57,0,2.91),(-20,53,0,.86),mat=BRASS)

@myth("Owl • Lamplighter of the Woods","mlc",(-69,12),finish=True,stone="sandstone")
def watchowl(s):
    nightwing(s)
    wings(s.at((0,47,0),tilt=-19),spread=1.23)

@myth("Pegasus Fox • Starling","mlc",(-25,13),stone="whitemarble")
def starling(s):
    s.base(4,0,40,18,h=5,n=3.41)
    fox_stand(s,1,-18,-18)
    wings(s.at((-3,33,0),tilt=14),spread=1.17)
    s.path((23,28,0,6.16),(31,21,2,8.55),(42,18,0,8.66),(51,23,0,6.57),(57,33,0,1.23))

def serpent(s,antlers=False):
    # Foaming waves peer through a rising loop of scales.
    s.base(0,0,48,23,h=5,n=2.63)
    for i in range(9):
        x=-34+i*8.48
        s.path((x,5,9,6.33),(x+3,10+(i%3)*2,11,4.62),(x+8,11+(i%3)*2,12,2.68),(x+9,9+(i%3)*2,12,1.09))
    s.path((-21,8,0,9),(-31,18,1,9),(-32,32,1,9.25),(-26,44,0,9.17),
           (-14,48,-2,8.34),(-2,44,-2,7.86),(7,32,0,7.32),(10,15,0,7.44),(18,8,0,6.44))
    s.path((20,6,0,6.39),(32,18,-1,5.72),(38,32,-3,4.31),(36,38,-4,1.82))
    for d in (-1,1):
        s.path((35,30,-2,4.1),(39+d*8,40,-2,3.62),(37+d*9,46,-2,1.23))
    for i in range(9):
        t=i*pi/9
        x=-13+20*cos(t)
        y=29+20*sin(t)
        ray(s.at((x+5*cos(t),y+5*sin(t),-1),tilt=-90+180*i/9),10+(i%2)*3.83,3.7)
    s.path((-31,22,2,8.88),(-39,32,9,7.66),(-46,46,10,7.52),(-44,61,9,7.81),(-37,71,7,8.49))
    b=s.at((-38,74,7),yaw=-36,tilt=-10)
    vixen(b.at((0,0,0),scale=1.24),1,1,1,wolf=True)
    for d in (-1,1):
        b.path((5,6,d*4,3.74),(12,14,d*6,3.58),(23,19,d*11,2.61),(27,26,d*13,1.09))
        b.path((13,14,7*d,2.74),(16,24,9*d,1.1))
        b.path((-14,-6,d*4,1.85),(-20,-10,d*8,1.83),(-22,-16,10*d,1.83),(-17,-20,10*d,1.24))

@myth("River Dragon • Tide Keeper","mlc",(-21,12),stone="greenmarble")
def tidekeeper(s): serpent(s)

@myth("Butterfly Cat • The Pollinator","mlc",(-73,11),uses=("cats.py",))
def pollen(s):
    s.base(1,0,33,21,h=4,n=3.17)
    s.egg((4,18,0),(14.8,15.26,11.8))
    s.egg((-5,30,0),(11,14.57,10.5))
    kitty(s.at((-11,40,0),yaw=-40,tilt=-12,scale=1.14),ruff=True)
    for d in (-1,1):
        s.path((-11,28,d*6,4.74),(-14,7,d*6,3.34))
        foot(s,(-15,6,d*6),1.11)
        b=s.at((1,30,d*6),yaw=54*d,mirror=d<0,tilt=6)
        for x,y,k,tilt in [(20,20,1,42),(20,-2,.78,-12)]:
            p=b.at((x,y,0),tilt=tilt,scale=k)
            p.egg((0,0,0),(28,12,3.28))
            p.cut((10,0,0),(6.72,5.19,8.17))
            p.egg((-6,.36,2.96),(12,1.27,1.32),tilt=19)
            p.egg((-6,-2.46,2.96),(12,1.16,1.39),tilt=-17)
    s.path((7,12,0,4.33),(20,7,0,3.53),(27,13,1,3.01),(25,18,1,1.91))
