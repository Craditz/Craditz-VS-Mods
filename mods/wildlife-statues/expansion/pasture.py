"""Pack train and farmyard. Independent hoof, skull and tack components."""
from studio import *
farm=collection("Pasture",(-23,13))

def hoof(s,x,y,z,scale=1,split=True,mat=INK):
    h=s.at((x,y,z),scale=scale)
    h.egg((-.53,0,0),(3.14,2.08,2.61),tilt=8,n=3.68,mat=mat)
    if split: h.cut((-3,.11,0),(1.65,2.45,.46),tilt=-10)

def legs(s,span,h,z,thick=1,step=2,coat=1,foot=INK,split=True):
    a=span
    for d in (-1,1):
        p=z*d
        for front in (-1,1):
            x=a*front
            bend=3.76 if front==1 else -.47
            hip=x-front
            q=x+d*step*front
            s.egg((hip,h-2,p),(6.26*thick,9.86*thick,5.11*thick),tilt=-front*10,mat=coat)
            s.path((hip,h,p,4.7*thick),(x-bend*.62,h*.74,p,3.29*thick),
                   (q+bend,h*.47+3,p,2.68*thick),(q,6.5,p,1.99*thick),mat=coat)
            hoof(s,q,5.61,p,thick,split,foot)

def camelid(s,coat,trim,pose=0,blanket=True,wool=False,seated=False):
    h=17 if seated else 32
    base=1
    s.base(0,0,34,16,h=4,n=3.59,mat=base)
    s.egg((2,h,0),(25.3,12.47,11.84),n=2.48,mat=coat)
    if not seated: legs(s,16,h,6,1.02,2.9,coat,trim)
    else:
        for d in (-1,1):
            s.egg((14,10,7*d),(12,6.32,6.34),mat=coat)
            s.path((-12,21,6*d,5.48),(-17,9,6*d,4.26),(-24,7,6*d,3.1),mat=coat)
            hoof(s,-25,6.31,d*6,1.22,mat=trim)
    s.path((-13,h,0,10.6),(-19,h+14,0,(9,10,8.88)),(-21,h+30,0,(6.95,8.9,7.32)),mat=coat)
    if wool:
        for i in range(9):
            for d in (-1,1):
                s.egg((-17+i*4.84,h+3*(i%2),d*9.61),(6.41,10.3,5.12),mat=coat)
                s.egg((-20-4.13*cos(i*2.36),h+8+i*2.7,d*6.17),(5.56,6.8,4.37),mat=coat)
    s.path((23,h+1,0,4.5),(29,h+4,0,4.16),(32,h+9,0,1.66),mat=trim)
    # Ears curve inwards above a mop of hair. Halter falls below the eye.
    head=s.at((-22,h+35,0),yaw=-35+pose,tilt=-6)
    head.egg((0,0,0),(8.16,8.38,8.24),mat=coat)
    head.path((-4,-1,0,(5,5.64,6.43)),(-11.66,-3,0,(5,4.68,5.28)),mat=WHITE)
    head.egg((-14.36,-2.54,0),(2.46,2.38,3.37),mat=trim)
    head.egg((-10.47,-6,0),(5.46,2.43,4.6),mat=WHITE)
    for d in (-1,1):
        head.cut((-13,-5.04,3*d),(4.77,.47,2))
        head.cut((-16.1,-1.9,d*1.89),(1.06,.86,.79))
        head.path((1,4,4*d,3.8),(3,11,7*d,(2.66,4.1,2.98)),(1,16,8*d,(1.88,2.76,1.61)),
                  (-1,19,7*d,.77),mat=coat)
        head.cut((-.12,11,7*d),(2,5.8,1.68),tilt=5)
        head.cut((-5.38,1,6.11*d),(2.46,2.48,2.09))
        head.egg((-5.81,.82,6.27*d),(1.86,1.84,1.85),mat=INK)
        head.egg((-5.02,3.2,5.7*d),(2.64,.97,1.56),tilt=11,mat=coat)
        head.egg((-7,1.38,7.26*d),(.54,.59,.55),mat=WHITE)
    for j in range(-2,3):
        head.egg((-3.91,7.92+1.15*(j%2),j*2.58),(3.57,3.37,2.68),mat=coat)
    if not blanket: return
    s.egg((-20,h+20,0),(8.9,2.56,8.97),n=3,mat=TEAL)
    s.egg((-27.84,h+16.6,3.53),(2.38,3.81,2.88),mat=BRASS)
    s.egg((5,h+11,0),(13,3.8,12.3),n=5,mat=TEAL)
    for d in (-1,1):
        b=s.at((5,h+4,11.55*d),mirror=d<0)
        b.egg((0,0,0),(13.39,10.12,2.2),n=8,mat=trim)
        b.egg((0,-7,1.35),(13.14,1.02,1.42),n=8,mat=BRASS)
        b.egg((0,1.27,1.46),(12.32,6.6,1.21),n=7,mat=TEAL)
        for x in (-8,0,8):
            jewel(b,(x,.89,2.83),2.68,BRASS)
            b.egg((x,-10.2,0),(1.67,3.26,1.7),mat=ROSE)
        for x in (-4,4):
            b.egg((x,-10.4,0),(1.55,3.72,1.62),mat=BRASS)
    for roll in (-1,1):
        s.egg((4+5*roll,h+16,0),(5.16,5.16,11.95),n=2.76,mat=WHITE)
        for d in (-1,1):
            s.egg((4+5*roll,h+16,d*6.7),(5.4,5.4,1.04),n=2.78,mat=trim)

@farm("Purple Llama • Amethyst Caravan",finish=True,view=(-24,11),stone="whitemarble")
def amethyst(s): camelid(s,IRIS,PLUM)

@farm("Alpaca • First Fleece",view=(-28,13),stone="chalk")
def fleece(s): camelid(s,WHITE,CARAMEL,pose=-18,blanket=False,wool=True)

@farm("Llama • Rest Stop",view=(-25,15),stone="sandstone")
def caravan_rest(s): camelid(s,1,1,pose=22,blanket=False,seated=True)

def bovine(s,kind,coat=1):
    ox=kind in ("longhorn","highland")
    shag=kind=="highland"
    calf=kind=="calf"
    h=26 if calf else 30
    s.base(0,0,37,21,h=4,n=3.1)
    s.egg((1,h,0),(27,14.19,14.57),n=2.32,mat=coat)
    legs(s,17,h,8,1.2 if not calf else 1,1.38,coat)
    s.path((-15,h,0,12),(-24,h+6,0,10.58),mat=coat)
    if kind=="dairy":
        for d in (-1,1):
            for i in range(4):
                s.egg((-14+i*11,h+(i%2)*14-7,d*11),(7.7,10.43,11.13),tilt=i*31,paint=True,mat=INK)
        s.egg((8,17,0),(9.3,7.2,7.33),mat=ROSE)
        for d in (-1,1):
            for x in (6,11): s.egg((x,11,3.13*d),(1.53,3.29,1.56),mat=ROSE)
    if shag:
        for i in range(13):
            for d in (-1,1):
                x=-20+3.53*i
                v=1-abs(x/39)**2
                s.path((x,h+7+(i%2),d*10.2*v,4.1),(x+1.7,h-3-(i%3),d*(14.07*v+1.3*(i%2)),3.86),
                       (x-2,h-12-2.64*(i%3),d*(14.04*v),1.05),mat=coat)
    s.path((23,h+5,0,3.77),(29,h-2,0,2.34),(31,13,3,1.64),mat=coat)
    s.egg((31,11,4),(3.3,5.21,3.23),tilt=11,mat=INK)
    b=s.at((-28,h+8,0),yaw=-58 if ox else -39,tilt=4 if calf else 14,scale=1.13 if calf else 1)
    b.egg((0,0,0),(10.67,10.51,11.86),mat=coat)
    b.path((-4,-1,0,8.4),(-10,-9,0,(5.86,6.4,7.24)),mat=coat)
    b.egg((-12,-9,0),(5.57,4.58,8.05),mat=CARAMEL if ox else ROSE)
    for d in (-1,1):
        b.cut((-16.6,-8,d*3.52),(1.74,1.47,1.66))
        b.cut((-8,.45,8.04*d),(2.72,2.42,2.68))
        b.egg((-7.64,.08,d*7.57),(1.51,1.72,1.76),mat=INK)
        b.egg((1,1,d*13),(4.74,2.26,7.54),roll=d*21,mat=coat)
        b.cut((-2.81,1.27,d*14),(2.75,1.62,5.36),roll=d*21)
        if ox:
            b.path((0,5,7*d,4.16),(-2,9,d*18,3.5),(-3,12,d*27,2.72),
                   (-2,18,d*32,2.14),(0,25,d*33,.92),mat=WHITE)
        elif not calf:
            b.path((1,6.63,7*d,3.25),(1,10.2,12*d,2.53),(1,15,14*d,1.21),mat=WHITE)
    if shag:
        for i in range(-4,5):
            b.path((-2,9,i*2.23,4.28),(-8,7,2.31*i,3.41),(-10.9,-1.83-(i%3),2.56*i,1.49),mat=coat)
    if not ox:
        s.egg((-21,h+4,0),(3.99,13.14,12.39),tilt=18,mat=TEAL)
        s.egg((-23,h-9,6.37),(4,4.35,4.09),n=3.8,mat=BRASS)
        s.egg((-23,h-13,6.37),(4.77,1.12,4.76),mat=BRASS)

@farm("Cow • Cloverbell","mlc",(-23,12),finish=True)
def dairy(s): bovine(s,"dairy",WHITE)

@farm("Highland Cow • Shaggy Fringe",view=(-37,12),stone="sandstone")
def highland(s): bovine(s,"highland")

@farm("Longhorn • Open Range","mlc",(-44,14))
def longhorn(s): bovine(s,"longhorn")

@farm("Calf • First Steps",view=(-28,15),stone="chalk")
def calf(s): bovine(s,"calf")

def horsehead(s,donkey=False,coat=1):
    s.egg((0,0,0),(9.7,11,8.38),mat=coat)
    s.path((-5,1,0,(7.11,7.47,7)),(-13,-9,0,(5.77,6,5.39)),(-16,-12,0,5.2),mat=coat)
    s.egg((-16.13,-12.17,0),(6.24,5.17,6.15),tilt=23,mat=WHITE if donkey else INK)
    s.egg((-13,-14,0),(6.59,3.42,5.43),tilt=30,mat=coat)
    for d in (-1,1):
        s.cut((-19.68,-10.63,4.31*d),(1.64,1.36,1.56))
        s.cut((-16.1,-15.07,d*4.83),(4.2,.56,1.94),tilt=22)
        s.cut((-6.49,2.02,6.14*d),(2.55,2.37,2.47))
        s.egg((-6.01,1.82,5.92*d),(1.75,1.56,1.81),mat=INK)
        s.egg((-5.77,4.23,6.17*d),(3.15,1.2,1.76),tilt=18,mat=coat)
        e=s.at((1,7,4.63*d),tilt=-7 if not donkey else -18,roll=d*12)
        L=19 if donkey else 10.13
        e.path((0,0,0,3.2),(0,L*.59,0,(2.93,4.17,2.38)),(-.7,L,0,1.37),mat=coat)
        e.cut((-2.41,L*.54,0),(1.79,L*.42,1.35))
    s.path((3,7,0,4.04),(-4,9.13,0,3.71),(-9,5.13,1,1.56),mat=INK)
    s.egg((-11,-4,0),(5.54,9.66,1.96),tilt=-36,mat=WHITE,paint=True)

def horse(s,kind):
    pony=kind=="pony"
    donkey=kind=="donkey"
    h=29 if pony or donkey else 36
    a=17 if pony else 20
    s.base(0,0,42,19,h=4,n=3.56)
    s.path((-a,h,0,(14,15,12)),(1,h,0,(15,12.3,12.14)),(a,h,0,(13.1,14.4,13.03)))
    legs(s,a,h,7,1.26,4,split=False)
    if pony:
        for x in (-a,a):
            for d in (-1,1):
                s.egg((x+d*4*(1 if x>0 else -1),10,7*d),(4.6,4.71,4.67))
    if kind=="graze":
        s.path((-a,h+2,0,12.44),(-32,31,0,10.74),(-41,25,0,7.89))
        horsehead(s.at((-43,22,0),tilt=17,yaw=-23))
        for i in range(6):
            s.egg((-23-i*3.5,42-i*2,4),(5.1,9,3.41),tilt=13+i*1.7)
        s.egg((-57,4,2),(15,4.39,12.47))
        s.egg((-44,3,1),(15.42,3.52,8.9))
        for i in range(6):
            s.egg((-61+i*3.4,8,8),(1.51,5.97,1.5),tilt=18-i*7)
    else:
        s.path((-a,h,0,12.46),(-a-4,h+15,0,11.2),(-a-11,h+26,0,8.24))
        for i in range(8):
            s.path((-a+4-i*1.38,h+11+i*3.24,0,4.57),
                   (-a+8-i*1.41,h+7+i*3.15,6,3.73),
                   (-a+8-i*1.62,h+1+i*3.23,8,1.36))
        horsehead(s.at((-a-13,h+28,0),yaw=-25 if not pony else -43,tilt=-6),donkey)
    s.path((a+7,h+9,0,5.43),(a+15,h+4,1,4.77),(a+18,h-11,1,3.81),
           (a+22,10,3,2.24))
    for i in range(-1,2):
        s.path((a+17,h-(13 if donkey else 1),1+i*2,3.33),(a+21+i*2,13,2+i*3,3.54),
               (a+28+i*2,7+i*2,2+i*3,.95))

@farm("Draft Horse • First Light",view=(-22,11))
def draft(s): horse(s,"draft")

@farm("Mare • Sweetgrass","mlc",(-23,12),stone="sandstone")
def mare(s): horse(s,"graze")

@farm("Donkey • Morning Call",view=(-22,14))
def donkey(s): horse(s,"donkey")

@farm("Pony • Feathered Fetlocks",view=(-28,13))
def pony(s): horse(s,"pony")

def woolly(s,kind):
    goat=kind=="goat"
    ram=kind=="ram"
    s.base(0,0,29,16,h=4,n=3.7)
    s.egg((0,24,0),(23.6,12.51,11.67),n=2.31)
    legs(s,13,24,6.3,.92,2.73)
    if not goat:
        for i in range(10):
            t=2*pi*i/10
            for j in range(6):
                x=-17+j*6.66
                v=1-(x/30)**2
                s.egg((x,24+cos(t)*v*11.3,sin(t)*v*11.41),(5.75,4.89,5.32))
    s.path((-13,27,0,9.33),(-19,36,0,7.31))
    s.path((19,27,0,4.01),(25,33 if goat else 21,0,2.77))
    b=s.at((-22,38,0),yaw=-36,tilt=7)
    b.egg((0,0,0),(9.41,9.41,8.34))
    b.path((-4,-1,0,6.34),(-11,-6,0,(4.72,4.06,4.66)))
    b.egg((-12.43,-5,0),(3.62,2.89,4.63))
    if goat:
        b.path((-9,-8,0,3.28),(-10,-15,0,2.83),(-12,-20,0,1.15))
    for d in (-1,1):
        b.cut((-6,1,6*d),(2.47,2.15,2.23))
        b.egg((-5.83,.7,5.72*d),(1.62,1.33,1.61))
        b.cut((-15.2,-5,d*2.34),(1.21,.96,1.13))
        b.egg((0,1.67,d*10),(3.54,2.64,6.77),roll=-d*18)
        if ram:
            arc(b,(1,1,10*d),(11,11),-56,222,3.76)
            arc(b,(-2,-2,11*d),(7,7),212,346,2.65)
        if goat:
            b.path((1,6,4*d,3.92),(4,15,d*6,3.57),(10,22,d*7,2.48),(17,26,d*8,1.14))

@farm("Cashmere Goat • Chin Up",view=(-25,12),stone="chalk")
def nanny(s): woolly(s,"goat")

@farm("Ram • Ringed Horns",view=(-23,14))
def ram(s): woolly(s,"ram")

@farm("Ewe • Cloud of Wool",view=(-28,16),stone="whitemarble")
def ewe(s): woolly(s,"ewe")

def pig(s):
    s.egg((2,17,0),(22,14,13.3),n=2.3)
    for d in (-1,1):
        for x in (-12,15):
            s.path((x,15,d*7.64,5.43),(x+2*d,2,7.67*d,3.15))
            hoof(s,x+2*d,1,7.67*d,1.14)
    b=s.at((-18,17,0),yaw=-36)
    b.egg((0,0,0),(12,11.37,12))
    b.path((-6,-1,0,7.98),(-14,-2,0,(4,4.6,6.3)))
    b.egg((-16,-1,0),(2.74,4.54,6.84),n=2.4)
    for d in (-1,1):
        b.cut((-18,-1,d*2.56),(1.75,1.95,1.33))
        b.cut((-9,2,d*6.61),(2.5,2.19,2.35))
        b.egg((-8.77,1.7,d*6.45),(1.75,1.57,1.57))
        b.path((1,7,d*7,4.78),(1,12,d*10,4.07),(-3,16,d*13,1.05))
        b.cut((-2.2,11,d*10),(2.44,4.37,2.41),tilt=12)
    arc(s,(26.5,21,0),4.53,148,470,1.71)
    s.path((25,25,0,1.74),(23,22,0,1.45),(26,21,0,1.09))

@farm("Piglet • Curly Tail",view=(-31,13))
def piglet(s):
    s.base(0,0,36,16,h=4,n=3.69)
    pig(s.at((0,4,0)))

@farm("Sow and Piglets • Mud Bath","mlc",(-27,23),stone="sandstone")
def wallow(s):
    s.base(0,0,44,30,h=4,n=2.64)
    s.egg((0,4,0),(43,4.12,29))
    pig(s.at((6,5,-7),yaw=2))
    for i in (-1,1): pig(s.at((i*15,6,14),yaw=0 if i<0 else -119,scale=.51))
