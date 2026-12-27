"""Pocket pets, pond birds and the aviary."""
from studio import *
friend=collection("Little companions",(-28,16))

def bill(s,kind,mat=BRASS):
    if kind in ("goose","duck"):
        s.path((-6,-1,0,(4,3.13,4.3)),(-13,-2,0,(4.7,2.22,5.26)),(-17,-2,0,(2.11,1.76,4.43)),mat=mat)
        for d in (-1,1): s.cut((-13,-2.74,d*4.61),(6.86,.39,1.54))
    elif kind=="parrot":
        s.path((-7,1,0,5.14),(-13,-1,0,(4.72,4.66,4.63)),(-15,-8,0,1.17),mat=mat)
        s.egg((-10,-5,0),(4.6,3.83,4.62),mat=INK)
    else:
        s.path((-5,-2,0,4.36),(-14,-3.35,0,.91),mat=mat)
    for d in (-1,1):
        s.cut((-4.87,1.13,d*7.74),(2.52,2.4,2.47))
        s.path((-3.58,.89,d*4.31,1.56),(-4.54,.92,d*7.51,1.91),mat=INK)
        s.egg((-5.2,1.64,d*8.96),(.53,.51,.61),mat=WHITE)

def bird(s,kind,coat=WHITE,tip=SILVER):
    long=kind in ("goose","duck")
    fowl=kind in ("hen","cock")
    neck=20 if kind=="goose" else 7 if kind=="duck" else 17
    h=15 if long else 24
    x=-18 if long else -11
    s.egg((2,h,0),(23 if long else 19,12.1 if long else 15,13.61),tilt=1 if long else -18,mat=coat)
    s.path((x+9,h+1,0,10.79),(x+1,h+8,0,7.21),(x-1,h+neck+2,0,6.52),mat=coat)
    if kind=="duck": s.egg((x,h+6,0),(8.54,1.7,8.17),mat=WHITE)
    b=s.at((x-2,h+neck+6,0),yaw=-22)
    b.egg((0,0,0),(9.17,9,8.94),mat=TEAL if kind=="duck" else coat)
    bill(b,kind,RUST if long else BRASS)
    if fowl:
        for j in range(4):
            b.egg((-4+j*3.73,8.5,0),(3,3.7+(j%2)*1.87,2.13),tilt=-18,mat=ROSE)
        for d in (-1,1): b.egg((-7,-7.98,d*2.4),(2.43,5.37,2.43),tilt=-4,mat=ROSE)
    for d in (-1,1):
        wing=s.at((0,h+1,9*d),tilt=9 if long else 0)
        wing.egg((3,0,0),(14.7,8.8,6.68),tilt=11,mat=tip)
        for i in range(5):
            wing.egg((11+i*1.36,3-i*2.56,(3.83-i*.21)*d),
                     (12.74-i,2.89,2.78),tilt=17+i*3,mat=tip if i<3 else coat)
        if not long:
            s.path((0,20,6*d,3.72),(2,11,6*d,2.09),(0,6,6*d,1.79),mat=BRASS)
            for j in (-1,0,1):
                s.path((1,6,6*d,1.81),(-7,4.47,6*d+j*3.43,1.17),mat=BRASS)
    if kind=="cock":
        for i in range(7):
            t=s.at((15,30,(i-3)*2.11),tilt=3*i-4)
            t.path((0,0,0,4.83),(6,13,0,4.51),(15,19,0,3.93),(22,18,0,3.48),
                   (27,11,0,2.63),(26,4-i,0,1.17),mat=TEAL if i%2 else INK)
    elif kind=="hen":
        for i in (-1,0,1): s.egg((20,26,i*4),(6.34,11.2,4.57),tilt=-29)
    else: s.path((17,h,0,7.77),(27,h+6,0,(5.76,3.84,8.37)),(32,h+10,0,1.18),mat=tip)

@friend("Drake • Mallard on the Pond",finish=True,view=(-31,16),stone="greenmarble")
def drake_pond(s):
    s.base(0,0,41,21,h=4)
    bird(s,"duck",CARAMEL,SILVER)
    for d in (-1,1):
        s.path((-27,4,d*10,1.41),(-11,4,d*15,1.62),(8,4,d*17,1.63),(25,4,d*13,1.14))

@friend("Rooster • Rise and Shine",finish=True,view=(-23,14),stone="sandstone")
def rooster(s):
    s.base(0,0,27,17,h=4,n=2.82)
    bird(s,"cock",RUST,CARAMEL)

@friend("Hen • Under One Wing","mlc",(-29,16))
def hen(s):
    s.base(-4,0,37,23,h=4,n=2.65)
    bird(s,"hen")
    for i in range(3):
        b=s.at((-26+i*12,8.42,11+i*3),yaw=14*i-28)
        b.egg((0,0,0),(6.23,5.22,5.16))
        b.egg((-4,5.38,0),(4.82,4.68,4.72))
        b.path((-7,5,0,2),(-11,4,0,1))
        b.egg((-5,6,4.16),(1.07,1.16,1.09))

@friend("Goose • Follow the Leader","mlc",(-14,16))
def goslings(s):
    s.base(0,0,64,20,h=4,n=3.11)
    bird(s.at((-26,0,0)),"goose")
    for i in range(3):
        bird(s.at((14+i*18,3,5*(-1)**i),yaw=12*(-1)**i,scale=.31-i*.023),"duck")

def post(s):
    s.base(0,0,26,16,h=4)
    s.path((4,4,0,6.1),(-2,21,0,4.6),(0,34,0,3.97))
    s.path((-11,29,-9,3.43),(1,32,0,4.22),(13,35,11,3.83))
    s.path((0,21,0,4.18),(11,29,-4,2.71),(16,31,-3,1.57))

@friend("Macaw • Jewel on the Perch","mlc",(-24,10),finish=True)
def macaw(s):
    post(s)
    s.egg((0,47,0),(12.56,17.72,12.64),tilt=23,mat=RUST)
    q=s.at((-7,62,0),yaw=-34)
    q.egg((0,0,0),(10.67,10.7,10.19),mat=RUST)
    for d in (-1,1):
        q.egg((-4,0,7*d),(5.03,6.34,2.84),mat=WHITE)
        s.egg((0,35,5.7*d),(5,2.34,3.33),mat=INK)
        s.path((0,51,d*8,6.98),(10,41,d*8,6.57),(20,31,d*7,2.08),mat=BRASS)
        for j in range(3):
            s.path((6+j*4,45-j*2,d*11,3.13),(18+j*3,30-j*3,d*9,1.71),mat=TEAL if j else ICE)
        s.path((6,39,d*4,5.72),(21,25,d*3,4.63),(33,8,d*2,1.45),mat=DUSK)
    bill(q,"parrot",WHITE)

@friend("Cockatiel • Whistling Lesson",view=(-32,10))
def cockatiel(s):
    post(s)
    s.egg((0,47,0),(12.2,16.51,11.11),tilt=25)
    q=s.at((-6,61,0),yaw=-35,roll=11)
    q.egg((0,0,0),(9.76,10,9.24))
    bill(q,"chick")
    for i in range(4):
        q.path((i,7,0,2.67),(3+i*2,15,1,2.16),(7+i*2,20-i,0,.71))
    for d in (-1,1):
        s.egg((5,46,d*8),(6.77,14.91,5.3),tilt=29)
        s.path((7,38,d*3,4.96),(22,21,d*3,3.34),(30,14,d*2,1.13))

@friend("Lovebirds • Shared Swing","mlc",(-5,10),stone="whitemarble")
def lovebirds(s):
    s.base(0,0,34,16,h=4)
    arc(s,(0,38,0),33,0,360,2.76,segments=40)
    s.path((-25,16,0,3.5),(25,16,0,3.5))
    for d in (-1,1):
        t=s.at((d*11,14,0),yaw=-47 if d==1 else -133,mirror=d<0,scale=.83)
        t.egg((0,16,0),(12,15,11),tilt=-6)
        t.egg((1,32,0),(10,10,10))
        bill(t.at((1,32,0)),"chick")
        t.egg((4,15,9),(8,13,5),tilt=19)
        t.path((6,9,0,6.42),(12,-8,0,3.1),(15,-12,0,1.17))
    s.egg((0,72,0),(4,4.3,4.12))

def nose(s,kind,coat):
    mouse=kind in ("mouse","rat","gerbil","ferret")
    s.egg((0,0,0),(10.54,9.51,11.41),mat=coat)
    if mouse: s.path((-5,-1,0,7),(-14,-3,0,3.81),mat=coat)
    else:
        for d in (-1,1):
            s.egg((-5,-3,d*6),(7.4,6.66,6.57),mat=WHITE)
    for d in (-1,1):
        s.cut((-7.31,1.23,d*7.42),(2.83,2.88,2.58))
        s.path((-4.89,1.13,5.2*d,1.86),(-7.16,1.13,7.46*d,(2.16,2.32,2.08)),mat=INK)
        s.egg((-8.51,1.94,8.57*d),(.83,.86,.65),mat=WHITE)
        if kind=="rabbit":
            ear=s.at((1,6,d*5),tilt=-29+d*19,roll=13*d)
            ear.egg((0,12,0),(4.37,15.46,4.36),mat=coat)
            ear.cut((-3.46,13,0),(2.57,11.89,2.86))
        elif kind=="lop":
            s.path((1,5,d*5,4.76),(1,4,d*11,4.56),(1,-6,d*14,(5.98,7.01,2.98)),
                   (-1,-15,d*14,(5.19,5,2.7)),mat=coat)
        else:
            r=6.63 if mouse and kind!="ferret" else 4.26
            e=s.at((2,7,d*8),yaw=d*30)
            e.egg((0,0,0),(3.01,r,r),mat=coat)
            e.cut((-2.66,0,0),(2.17,r*.68,r*.68))
    s.egg((-17 if mouse else -11,-2,0),(2.14,1.72,2.19),mat=ROSE)

def nibble(s,kind,coat,prop):
    s.base(0,0,28,18,h=4,n=3.16)
    s.egg((6,18,0),(17.37,14.82,14.38),mat=coat)
    s.egg((-2,23,0),(13,15,12.2),mat=coat)
    s.egg((-6,19,0),(11.56,12.81,11.72),mat=WHITE)
    for d in (-1,1):
        s.egg((6,14,d*8),(12.6,10.13,7.4),tilt=21,mat=coat)
        s.egg((-2,6.81,d*10.32),(8.56,3.11,4.22),mat=WHITE)
        s.path((-8,23,d*8,4.22),(-12,16,d*7,3.16),(-17,18,d*4.45,3.22),mat=coat)
        s.egg((-17,18,d*4.46),(3.45,3.47,3.45),mat=WHITE)
    nose(s.at((-9,31,0),yaw=-16,tilt=7),kind,coat)
    p=s.at((-19,18,0),yaw=-9,tilt=-15)
    if prop=="carrot":
        p.path((0,-12,0,1.16),(0,1,0,5.18),(0,5,0,4.36),mat=RUST)
        for i in range(-1,2):
            p.egg((-5,8,i*2.33),(2.07,6.53,1.66),tilt=46+i*11,mat=TURF)
        s.egg((20,19,0),(6.56,6.49,6.47),mat=WHITE)
    elif prop=="seed":
        p.egg((0,0,0),(4.16,8,5.3),mat=INK)
        for d in (-1,1): p.egg((-3.14,0,2*d),(1.12,6.91,.93),mat=WHITE)
    elif prop=="berry":
        p.egg((0,0,0),(6.11,6.24,6.24),mat=ROSE)
        p.path((0,5,0,1.2),(-5,10,0,1.17),mat=TURF)
        s.path((18,15,0,2.67),(25,9,4,2.17),(22,6,13,2),(8,6,17,1.82),(-1,6,17,1.21),mat=ROSE)

@friend("Hamster • The Sunflower Seed",view=(-32,16),finish=True)
def hamster(s): nibble(s,"hamster",CARAMEL,"seed")

@friend("Field Mouse • Raspberry Thief",view=(-37,13))
def raspberry(s): nibble(s,"mouse",1,"berry")

@friend("Lop Rabbit • Carrot Supper",view=(-37,15),finish=True)
def lop(s): nibble(s,"lop",SILVER,"carrot")

@friend("Rabbit • Garden Raid",view=(-26,13))
def carrot(s): nibble(s,"rabbit",1,"carrot")

@friend("Fancy Rat • On the Cheese",view=(-34,17))
def rattie(s):
    s.base(0,0,35,25,h=4,n=3.59)
    s.egg((0,13,0),(26,10,17),n=7)
    for x in (-17,-6,9,15):
        s.cut((x,11+x%7,16),(3.86,3.46,3.47))
    s.cut((-25,15,2),(4.46,4.46,4.46))
    s.egg((5,31,0),(19.22,11.22,11.03))
    nose(s.at((-12,30,0),yaw=-24,tilt=5,scale=.84),"rat",1)
    for d in (-1,1): s.egg((-13,23,d*8),(5.64,2.78,3.46))
    s.path((18,33,0,2.7),(26,26,8,2.39),(25,12,17,2.34),(15,6,20,2.22),
           (1,6,21,2.02),(-4,6,17,1.84))

@friend("Ferret • Curious Stretch",view=(-36,12))
def ferret(s):
    s.base(0,0,37,19,h=4,n=3.47)
    s.path((15,12,0,10.21),(6,15,0,9.53),(-4,25,0,7.94),(-7,39,0,7.34))
    for d in (-1,1):
        s.egg((8,11,d*6.8),(8.74,6.99,5.83))
        s.egg((0,6,d*8.06),(6.37,2.82,3.53))
        s.path((-6,30,5.68*d,3.95),(-13,25,7*d,3.13),(-16,23,5*d,2.77))
    b=s.at((-10,43,0),yaw=-32,tilt=-15)
    nose(b,"ferret",1)
    s.path((19,15,0,5.07),(27,11,5,4.61),(28,9,12,4.16),(19,7,17,3.62),(9,7,18,2.49))

@friend("Tortoise • Dandelion Lunch",view=(-21,16))
def tortoise(s):
    s.base(0,0,41,25,h=4,n=3.43)
    s.egg((8,13,0),(24.12,16.84,18.67))
    s.egg((8,12,0),(25.01,4.67,19.41))
    s.egg((8,28,0),(10.11,4.96,7.77),n=3.26)
    for i in range(9):
        t=i*pi*2/9
        s.egg((8+15.2*cos(t),22.74,12.03*sin(t)),(7.01,5.07,6.48),yaw=t*180/pi,n=3.17)
    for d in (-1,1):
        for x in (-8,22):
            s.egg((x,9,13*d),(6.73,6.09,5.41))
            for j in (-1,0,1): s.egg((x-5,5.81,d*13+2.37*j),(3,1.83,1.37))
    s.path((-10,13,0,6.52),(-21,16,0,6.62))
    s.egg((-23,16,0),(8.37,7.69,7.41))
    for d in (-1,1):
        s.cut((-26,18,6*d),(2.34,1.99,2.36))
        s.egg((-26,18,5.76*d),(1.56,1.33,1.61))
    s.path((-31,4,4,1.73),(-34,12,1,1.09))
    for i in range(10):
        b=s.at((-34,12,1),yaw=36*i)
        b.egg((4,1,0),(4.1,1.51,1.82),tilt=14)
    s.egg((-34,14,1),(3.8,2.35,3.83))

@friend("Axolotl • Little Gill Frills",view=(-36,19),finish=True)
def axolotl(s):
    s.base(1,0,41,22,h=4,n=3.43)
    s.path((-13,12,0,(14,9,11)),(12,11,0,(12,7.03,8.2)),(29,9,-2,(10,5.09,4.46)),(38,9,-8,1.16),mat=WHITE)
    s.path((7,17,0,2.66),(21,15,0,(9,6.45,2.16)),(34,12,-4,2.41),(38,10,-8,1.01),mat=ROSE)
    h=s.at((-22,15,0),yaw=-33)
    h.egg((0,0,0),(12.39,9.15,15.17),n=2.31,mat=WHITE)
    for d in (-1,1):
        h.egg((-8,2,d*10.71),(2.67,2.83,2.39),mat=INK)
        h.egg((-9.86,3.31,d*11.82),(1,1,1),mat=WHITE)
        h.cut((-11,-1.54,d*5.22),(2.32,.63,6.21),roll=7*d)
        for j in range(3):
            e=h.at((3,0,10*d),roll=d*(29+j*34),tilt=-8,mirror=d<0)
            e.path((0,0,0,2.94),(2,12,0,2.19),(5,18,0,1.27),mat=ROSE)
            for u in range(4):
                e.path((.29+u,7+2.64*u,0,1.46),(-2+u,11+2.64*u,0,.94),mat=ROSE)
        for x in (-10,13):
            s.path((x,12,d*6,3.11),(x+2,7,d*12,2.33),(x-2,5,d*15,1.83),mat=WHITE)
            for j in range(3): s.path((x-2,5,d*15,1.41),(x-6,4.51,d*(13+j*2),1.05),mat=WHITE)
