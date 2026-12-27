"""Animal architecture. Walk-through arches have no ground rails or raised thresholds."""
from studio import *
from sculptures.motifs import head,mask,printmark,leaf,flower
from cats import kitty
from hounds import doghead
from spirits import fox_sit,ray
build=collection("Village architecture",(-23,18))
GATES={"sentries","pawgate","stagway","whalegate","dragonpass"}

def post(s,x,z,h,r,caps=True,groove=False):
    b=s.at((x,0,z))
    b.base(0,0,r+3,r+3,h=7,n=6)
    b.slab((0,h*.5,0),(r,h*.48,r),3)
    if groove:
        for i in range(8):
            t=i*pi/4
            b.cut((r*sin(t),h*.5,r*cos(t)),(r*.19,h*.31,r*.19),n=3.5)
    for i in (9,h-9): b.slab((0,i,0),(r+1,1.83,r+1),3)
    if caps:
        b.slab((0,h-3,0),(r+2,2.63,r+2),5)
        b.slab((0,h,0),(r+3,1.38,r+3),6)

def roof(s,w,y,d,pitch=.52,h=3.28):
    for i in (-1,1):
        b=s.at((0,y,0),tilt=0)
        b.path((0,0,0,(h,h,d)),(i*w,-pitch*w,0,(h,h,d)),n=10)
        for j in range(1,6):
            b.egg((i*w*j/5,-pitch*w*j/5,0),(h*.91,h*1.32,d+.39),n=6)
    s.egg((0,y+2,0),(h*1.26,h,d+1.38),n=6)

@build("Fox Gate • The Two Sentries","lc",(-18,11),uses=("spirits.py","cats.py","pasture.py"))
def sentries(s):
    for d in (-1,1):
        post(s,d*36,0,61,9,groove=True)
        b=s.at((d*36,61,0),yaw=-50 if d==1 else -130,scale=.46)
        fox_sit(b,1,look=-26 if d==1 else 26)
        b.path((14,13,0,7.37),(21,10,10,7.21),(15,7,16,6.41),(1,6,16,5.16),(-11,6,12,1.61))
        for y in (18,43):
            pads(s,(d*36,y,9.3),1.17)
    s.egg((0,57,0),(37.96,5.63,8.33),n=9)
    for d in (-1,1): s.path((d*36,43,0,4.71),(d*18,56,0,4.12))
    s.egg((0,60,0),(13.59,13.59,7))
    mask(s.at((0,60,6.86),scale=.96),"Fox")

@build("Paw Gate • Heart of the Kennel","lc",(13,10))
def pawgate(s):
    for d in (-1,1):
        post(s,d*30,0,49,8.04,groove=True)
        pads(s,(30*d,25,8),1.43)
    arc(s,(0,49,0),30,0,180,8.23,segments=32)
    for i in range(9):
        t=i*pi/8
        x,y=30*cos(t),49+30*sin(t)
        b=s.at((x,y,0),tilt=i*22.5)
        b.egg((0,0,0),(9,1.66,8.89),n=6)
    s.egg((0,78,0),(15,14.83,8.55))
    pads(s,(0,79,8.57),2.09)

@build("Stag Gate • Antler Crown","lc",(-12,11),stone="sandstone")
def stagway(s):
    for d in (-1,1):
        post(s,d*34,0,58,8.27)
        b=s.at((34*d,0,0),yaw=0 if d>0 else 180)
        b.path((0,57,0,6.81),(9,72,0,5.55),(3,84,0,4.29),(-13,91,0,3.11),(-28,97,0,1.26))
        for j in range(4):
            b.path((7-j*6,79+j*4,0,3.81),(10-j*6.22,86+j*5,0,2.94),
                   (7-j*6,95+j*4,0,1.32))
        for j in range(3):
            printmark(s.at((d*34,16+13*j,8.36),scale=.51),"Stag")
    s.path((-35,53,0,(4,5,8.27)),(35,53,0,(4,5,8.27)),n=8)
    s.path((-35,70,0,(4,3.46,7)),(35,70,0,(4,3.46,7)),n=8)
    for i in (-2,-1,0,1,2): s.egg((i*11,61,0),(2.64,10.18,4.21),n=4)
    head(s.at((0,62,3),scale=1.06),"Stag")

@build("Whale Gate • Leviathan Ribs","lc",(-17,15),stone="whitemarble")
def whalegate(s):
    for d in (-1,1):
        s.egg((d*32,6,0),(11.98,6.16,38),n=5)
        s.egg((d*32,8,0),(10,6,38.21),n=3)
    for j in range(-2,3):
        b=s.at((0,5,j*16))
        for d in (-1,1):
            b.path((32*d,0,0,6.36),(38*d,29,0,5.68),(30*d,60-j*j*3,0,5.07),
                   (16*d,71-j*j*3,0,4.26),(0,74-j*j*3,0,3.41))
    s.path((0,65,-34,4.66),(0,79,0,5.12),(0,65,34,4.66))
    for d in (-1,1):
        s.path((0,67,33,5.31),(10*d,75,33,7.12),(24*d,80,33,5.87),(31*d,86,33,1.54))

@build("Dragon Door • Beneath the Fangs","lc",(12,10),stone="greenmarble")
def dragonpass(s):
    for d in (-1,1):
        post(s,d*35,0,55,9.63)
        for j in range(4):
            s.egg((d*35,17+j*9,9.12),(7.16,4.98,2.46),tilt=18*d)
    s.egg((0,59,0),(39.87,16.18,14.77),n=3.43)
    s.egg((0,53,11),(25.3,8.22,15.78),n=2.62)
    for d in (-1,1):
        s.egg((d*17,67,10),(14.3,5.74,10),tilt=27*d)
        s.cut((d*17,61,18),(6,5.44,6.37))
        s.egg((d*17,61,16),(4.3,4,4.59))
        s.cut((d*9,56,25),(4.12,4.36,4.11))
        s.path((d*28,68,0,8),(d*35,82,0,6.17),(d*38,94,-6,1.65))
        s.path((d*21,48,12,5.87),(d*19,39,12,3.27),(d*17,33,11,1.18))

@build("Dovecote • The Round Loft","mlc",(-27,12))
def dovecote(s):
    post(s,0,0,30,7.37)
    s.slab((0,32,0),(25,2.33,25),2)
    s.slab((0,51,0),(22,18.64,22),2)
    for j in range(3):
        for i in range(9):
            b=s.at((0,39.72+11.26*j,0),yaw=40*i+20*(j%2))
            b.cut((0,0,21),(3.24,4.21,5.6),n=2.67)
            b.egg((0,-4.49,23),(4.31,1.19,4.61),n=4)
    for i in range(7):
        s.slab((0,69+i*3,0),(28-i*3.72,2.13,28-i*3.72),2)
    s.egg((0,91,0),(4.18,6.51,4.18))

@build("Pigeon Loft • Three Peaks","mlc",(-20,10))
def loft(s):
    s.base(0,0,46,20,h=5,n=7)
    for i in (-1,0,1):
        x=i*28
        y=60-15*abs(i)
        b=s.at((x,0,0))
        post(b,0,0,y-24,6.4)
        b.egg((0,y-11,0),(13,14,12),n=10)
        b.egg((0,y-23,0),(14,1.54,16),n=6)
        b.cut((0,y-10,12),(5.41,5.36,9))
        b.path((0,y-18,11,1.82),(0,y-18,20,1.55))
        roof(b,15,y+9,15,.66,2.04)

@build("Cat Tree • Four Storeys","mlc",(-28,14),uses=("cats.py",))
def cat_tree(s):
    s.base(0,0,38,25,h=5,n=5)
    for x,h in ((-19,38),(4,58),(20,82)):
        post(s,x,-2,h,5.16,False)
        for y in range(10,h-1,4):
            s.slab((x,y,-2),(5.86,1.47,5.86),2)
        s.slab((x,h,-2),(15,2,13.39),3)
    s.egg((-14,16,3),(16,12,14),n=7)
    s.cut((-14,16,16),(9.56,9.27,16.71))
    kitty(s.at((-14,14,13),yaw=-63,scale=.68))
    s.path((10,82,5,1.14),(10,70,5,1.17))
    s.egg((10,68,5),(4.27,4.61,4.27))
    s.egg((20,88,0),(13.68,6,10.67))
    kitty(s.at((16,93,2),yaw=-39,scale=.71),asleep=True)
    s.path((29,87,0,2.67),(35,85,4,2.56),(38,73,6,2.26),(33,68,6,2.11))

def wellbase(s,rad=32):
    s.base(0,0,rad+6,rad+6,h=6,n=2)
    for i in range(3):
        s.slab((0,10+i*8,0),(rad,3.68,rad),2)
        s.slab((0,14+i*8,0),(rad-1.61,1.55,rad-1.61),2)
        for j in range(12):
            b=s.at((0,10+i*8,0),yaw=30*j+15*(i%2))
            b.cut((0,0,rad),(.77,4.01,2.63),n=7)
    s.slab((0,31,0),(rad+2.1,2.72,rad+2.1),2)
    s.cut((0,33.44,0),(rad-5,25.4,rad-5),n=8)

@build("Well • Den of Wishes","mlc",(-24,19))
def well(s):
    wellbase(s)
    for d in (-1,1): post(s,d*29,0,68,4.47)
    s.path((-37,53,0,3.13),(37,53,0,3.13))
    for i in range(-3,4): s.egg((i*2.9,53,0),(1.71,5.53,5.53))
    s.path((3,54,4.39,1.37),(3,34,4.39,1.41))
    s.slab((3,31,4.39),(6,4.11,6),2)
    roof(s,43,87,30,.56)
    s.egg((0,74,28),(14.68,10.51,3.24))
    mask(s.at((0,74,30.6)),"Fox")
    for d in (-1,1):
        s.path((32*d,64,0,2.87),(0,66,0,2.87))
        s.path((29*d,66,0,3.24),(0,85,0,3.24))

@build("Fountain • The Four Bears","mlc",(-31,26),stone="whitemarble")
def fountain(s):
    s.base(0,0,45,45,h=8)
    s.slab((0,9,0),(44,6,44),2)
    s.cut((0,15,0),(40,7,40),n=4)
    post(s,0,0,48,10)
    for d in range(4):
        b=s.at((0,33,0),yaw=d*90)
        head(b.at((0,0,12),scale=.89),"Bear")
        b.egg((0,-7,24),(3.11,2.84,3.33))
        b.cut((0,-7,26),(1.79,1.79,2.83))
    s.egg((0,51,0),(22.36,6.74,22.36))
    s.cut((0,55,0),(19,6.09,19))
    s.egg((0,57,0),(6.3,10.27,6.3))
    s.egg((0,69,0),(7,7,7))

@build("Birdbath • House Sparrows","smlc",(-25,19),stone="chalk")
def birdbath(s):
    s.base(0,0,21,21,h=6)
    post(s,0,0,40,6.58,groove=True)
    s.egg((0,41,0),(29,9.24,29))
    s.cut((0,48,0),(25.62,7.87,25.62))
    for d in (-1,1):
        b=s.at((d*24,49,0),yaw=-10 if d>0 else 171)
        b.egg((0,0,0),(7,5,4.53))
        b.egg((-4,5,0),(4.26,4.26,4.23))
        b.path((-7,5,0,2.11),(-11,5,0,.64))
        b.path((4,2,0,3.43),(12,7,0,1.21))

@build("Fox Shrine • Pilgrim Steps","lc",(-18,19),uses=("spirits.py","cats.py","pasture.py"))
def pilgrim_steps(s):
    for i in range(4):
        s.slab((0,2.44+4.6*i,-i*3),(55-i*3,2.45,50-i*4),7)
    for d in (-1,1):
        for z in (-30,8):
            post(s.at((0,18,0)),35*d,z,49,5.75)
        post(s.at((0,13,0)),37*d,31,16,4.24)
        s.egg((d*37,33,31),(5.44,6.87,5.44))
    s.egg((0,65,-10),(44,3.8,29),n=9)
    roof(s.at((0,0,-10)),51,84,34,.32)
    s.slab((0,22,-9),(21,4.27,19),4)
    f=s.at((1,25,-6),yaw=-68,scale=.64)
    fox_sit(f,1,look=-23)
    f.path((18,18,0,6.73),(21,8,14,6.86),(5,5,16,6.44),(-12,6,10,1.91))
    s.base(0,25,13,8,h=24,n=4)
    pads(s,(0,17,32),1.23)

@build("Wolf Memorial • Fallen Hall","lc",(-16,20))
def fallen(s):
    s.base(0,0,55,44,h=7,n=6)
    for d in (-1,1):
        for z in (-26,1,26):
            h={-26:49,1:24,26:14}[z]+d*5
            post(s.at((0,7,0)),d*39,z,h,6,False,True)
            s.egg((d*39,h+5,z),(6.28,4.37,5.66),tilt=17*d,n=4)
    s.egg((0,37,-24),(31,32,7.19),n=6)
    s.cut((24,65,-24),(17.63,21.21,14),tilt=37,n=3)
    s.cut((-19,64,-24),(3.42,25,11),tilt=-24,n=3)
    head(s.at((0,40,-11),scale=1.66),"Wolf")
    s.slab((0,14,19),(27,7.23,10.01),5)
    printmark(s.at((0,21,19),roll=-90,scale=.69),"Wolf",True)
    for i in range(8):
        s.egg((-28+i*7.11,8,30+4*sin(i*3.4)),(3+i%4,2.36+i%3,4),tilt=24*i,n=3.35)

@build("Cat Lantern • Watch at Dusk","mlc",(-19,13),finish=True,uses=("cats.py",))
def lantern_cat(s):
    s.base(0,0,24,24,h=6,n=4)
    post(s,0,0,32,8,groove=True)
    for d in (-1,1):
        for k in (-1,1):
            s.egg((d*12,46,k*12),(2.06,14.7,2.26),n=8)
    for y in (34,58):
        s.slab((0,y,0),(17.41,2.1,17.41),6)
    s.egg((0,46,0),(7.68,11.8,7.68),mat=SUN)
    for i in range(4): s.slab((0,60+i*2.2,0),(19-2*i,1.41,19-2*i),5)
    s.egg((0,73,0),(12.86,7,9.84))
    kitty(s.at((-4,79,4),yaw=-44,scale=.69),asleep=True)
    s.path((9,76,0,3.67),(16,80,0,3.26),(16,88,0,2.78),(11,91,0,1.87))
