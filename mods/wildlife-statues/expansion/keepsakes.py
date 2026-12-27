"""Hearth ornaments, grave markers and furnishings."""
from studio import *
from sculptures.motifs import mask,head,flower,printmark
from cats import kitty
from hounds import doghead
orn=collection("Hearth ornaments",(-19,17))

@orn("Paw • Heart in a Heart",view=(-13,10))
def heartprint(s):
    s.base(0,0,25,12,h=4,n=3.43)
    for d in (-1,1):
        s.path((0,6,0,5.32),(d*11,21,0,(11,13,6.96)),(d*14,32,0,(14,14,6)))
    pads(s,(0,25,5.8),2.92)

@orn("Cat • Yarn Basket",view=(-28,21),uses=("cats.py",))
def basket(s):
    s.slab((0,10,0),(25,10.02,22),2)
    s.cut((0,21,0),(20,16,17),n=3)
    for i in range(24):
        t=i*pi/12
        s.path((23*cos(t),1,20*sin(t),1.86),(25*cos(t),18,22*sin(t),2.17))
    for y in (5,11,17,20):
        arc(s.at((0,y,0),roll=90),(0,0,0),(24,21),0,360,2.36,segments=28)
    arc(s,(0,18,-2),24,0,180,2.11,segments=32)
    s.egg((0,14,-1),(18,9,15))
    kitty(s.at((-8,25,9),yaw=-72,tilt=8))
    for d in (-1,1):
        s.path((-9+6*d,20,12,3.1),(-9+6*d,21,19,3.22),(-9+6*d,17,22,2.87))
    s.path((9,19,0,4.64),(16,22,5,3.47),(19,29,8,3.18),(16,35,8,2.42),(12,35,8,1.4))

def memory(s,kind):
    s.base(0,0,32,16,h=6,n=4.37)
    s.egg((0,27,0),(25,26,7),n=3.56)
    s.egg((0,42,0),(23,20,6.78))
    arc(s,(0,37,5),20,0,360,2.15,segments=32)
    if kind=="cat": kitty(s.at((0,36,9),yaw=-90,scale=1.18),asleep=True)
    if kind=="dog": doghead(s.at((0,37,9),yaw=-90,scale=1.06),"retriever",blink=True)
    for d in (-1,1):
        flower(s.at((d*17,12,7),scale=.72),6)
        pads(s,(d*24,5,10.14),.62)
    s.egg((0,12,7),(10,3.1,1.24),n=5)
    for d in (-1,1): s.egg((d*4,12,8.6),(4.91,1.7,1.2),tilt=17*d)

@orn("Dog Memorial • Always Home",view=(-18,11),uses=("hounds.py",))
def remembrance(s): memory(s,"dog")

@orn("Cat Memorial • Sunny Windows",view=(17,11),uses=("cats.py",))
def windows(s): memory(s,"cat")

@orn("Fox Knocker • Ring of Welcome",view=(-17,11))
def knocker(s):
    s.egg((0,31,0),(24,31,4.21),n=2.9)
    arc(s,(0,24,12),17,0,360,3.13,segments=36)
    head(s.at((0,45,6),scale=1.2),"Fox")
    for d in (-1,1):
        s.egg((17*d,43,4),(2.4,2.4,2.34))
        s.egg((12*d,10,3.17),(2.37,2.28,1.92))
    s.egg((0,11,6),(7.41,6.58,5.56))
    pads(s,(0,11,11),.91)

@orn("Cat • The Clawfoot Bench","mlc",(-24,18),uses=("cats.py",))
def cat_bench(s):
    for d in (-1,1):
        b=s.at((35*d,0,0))
        for k in (-1,1):
            b.egg((0,11,13*k),(4.86,10.26,4.68),n=5)
            b.egg((0,3.47,13*k+1),(6,3.74,6.37))
            for i in (-1,0,1): b.egg((3.4*i,2.74,13*k+5),(2.13,2.76,3.57))
        b.egg((0,26,0),(3.56,8,18.33),n=5)
        b.egg((0,34,0),(5.23,3.23,19),n=5)
        kitty(b.at((0,36,14),yaw=-90,scale=.53))
    s.egg((0,19,0),(41,3.13,19),n=9)
    s.egg((0,34,-15),(39.54,17.11,3.53),n=7)
    for i in (-1,0,1): pads(s,(i*20,37,-11.4),1.4)
    s.egg((0,51,-15),(42,2.42,5.21),n=6)

@orn("Paws • Stepping Stones","mlc",(-23,48))
def skipping(s):
    for i in range(6):
        d=(-1)**i
        x=i*19
        s.egg((x,3,d*4),(12.7,3.72,13.01),n=2.74)
        pads(s.at((x,6.03,d*4),roll=-90).at((0,0,0),tilt=-90+d*15),(0,0,0),1.54,cut=True)
        if i>0: s.path((x-19,2,-d*4,2.32),(x,2,d*4,2.41))

@orn("Hearth • Two Sleeping Hounds","mlc",(-20,17),uses=("hounds.py",))
def hearthstone(s):
    for d in (-1,1):
        s.egg((d*28,21,0),(10.28,21.18,12.17),n=7)
        s.egg((d*28,4,0),(12.41,4,14.39),n=7)
        pads(s,(d*28,21,12.04),1.39)
    s.egg((0,41,0),(40,6.14,13),n=7)
    s.egg((0,47,0),(43,3,15),n=7)
    arc(s,(0,23,0),(20,13),0,180,3.7,depth=3)
    for d in (-1,1):
        s.egg((d*22,55,0),(17.8,7.31,10))
        doghead(s.at((10*d,55,5),yaw=-68 if d>0 else -112,scale=.76),"retriever",blink=True)
        s.egg((27*d,54,9),(7.41,3.42,3.16))

@orn("Honey • The Bee Skep",view=(-26,16),stone="sandstone")
def honey(s):
    s.base(0,0,27,27,h=5)
    for j,r in enumerate((24,24,24,23,22,20,17,13,8)):
        s.egg((0,7+j*5,0),(r,3.06,r),n=4)
    s.cut((0,9,22),(5.75,4.23,6.24))
    for i in (0,1,2):
        b=s.at((0,0,0),yaw=-10-73*i)
        b.egg((0,28,23),(4.27,7.62,3.4),tilt=17)
        b.egg((-2,34,24),(3.71,3.76,3.12))
        for d in (-1,1): b.egg((6*d,31,24),(6.46,3.54,2.21),tilt=27*d)
        for y in (25,29):
            b.cut((0,y,26),(5,.67,1.39),tilt=17)

@orn("Feathers • Postal Owl",view=(-20,17))
def postowl(s):
    s.base(0,0,22,14,h=5,n=4)
    s.egg((0,22,0),(16,20.21,12.48))
    s.egg((0,40,0),(17.73,13.25,13.31))
    for d in (-1,1):
        s.egg((d*14,21,0),(6.7,14,8.33),tilt=d*11)
        s.egg((d*8,42,9),(8.56,8.38,4.72))
        s.cut((d*8,42,13),(5.56,5.57,4.62))
        s.egg((d*8,42,12),(3.4,3.45,3.51))
        s.path((d*9,48,0,5.34),(d*17,58,0,1.31))
    s.path((0,41,10,3.91),(0,35,15,1.39))
    s.egg((0,22,13),(16,9.84,2.39),n=9)
    s.path((-15,31,15,1.03),(0,19,15,1.16),(15,31,15,1.05))
    s.egg((0,20,16),(3.31,3.37,1.78))

@orn("Fish • The Curled Koi","mlc",(23,37),stone="whitemarble")
def koi(s):
    s.base(0,0,28,28,h=4)
    for d in (-1,1):
        b=s.at((0,5,0),yaw=d*90)
        b.path((-19,2,1,4.65),(-11,4,10,6.04),(1,6,15,7.15),(12,5,13,5.43),
               (19,3,5,3.61),(17,2,-5,1.41))
        for i in (-1,1):
            b.egg((-17,6,4+3*i),(1.81,2.16,1.83))
            b.egg((18+3*i,2,-7),(3.22,2.43,7.18),yaw=i*27)
            b.egg((-1,2,15+6*i),(7.36,1.87,3.8),yaw=i*24)
        b.egg((4,11,15),(8.71,4.22,2.27),tilt=-5)
