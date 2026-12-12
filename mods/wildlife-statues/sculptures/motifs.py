"""Sculptors' patterns shared by the temples, waystones and spirit animals."""
from math import pi,sin,cos,radians
from .garden import arc,star
from .den import canine
from .legend import dragon_head
from .highland import deer_head
from .wood import rabbit
from .clay import Clay

sides=(-1,1)
kinds='Fox Wolf Stag Bear Hare Raven Dragon Grove Paw Kitsune'.split()

def leaf(s, length=14, width=4, depth=2, cuts=True):
    # The leaf points up along Y. Fold the tip back and vein the front.
    s.path((0,0,0,1.2),(0,length*.40,1,(width,length*.28,depth)),
           (0,length*.68,1.4,(width*.74,length*.23,depth*.78)),
           (0,length,0,.66))
    if cuts:
        s.path((0,.3,depth,.62),(0,length*.55,depth+1,.72),(0,length*.86,depth*.84,.37),cut=True)

def flower(s, count=8, inner=True, wide=2.8):
    for j in range(count):
        petal=s.at((0,0,0),tilt=360*j/count)
        petal.egg((0,5.5,0),(wide,5,1.9),roll=12)
        if inner:
            petal.cut((0,6,2),(wide*.47,3.1,1.08),roll=13)
    s.egg((0,0,1.7),(3.54,3.54,2.62))

def weave(s,r,h,turns=1,phase=0,heavy=1,leaves=True):
    pts=[]
    for i in range(1+int(turns*24)):
        u=i/(int(turns*24))
        a=phase+2*pi*turns*u
        p=(r*sin(a),u*h,r*cos(a))
        pts.append((*p,1.72*heavy))
        if leaves and i%4==2:
            leaf(s.at(p,yaw=-a*180/pi,tilt=(46 if i%8==2 else -52),scale=.79*heavy),cuts=False)
    s.path(*pts)

def printmark(s,kind='Wolf',incised=False):
    # Printed on XY. The underside of the palm is lobed.
    if kind=='Stag':
        for d in sides:
            s.egg((4.6*d,.5,0),(3.52,9.4,2.8),d*14,cut=incised)
            s.egg((6.6*d,-10.4,0),(1.65,2.05,2.24),cut=incised)
        return
    if kind=='Raven':
        for x,y in ((-9,7),(0,12),(9,7),(-3,-10)):
            s.path((0,-2,0,2.3),(x,y,0,1.14),cut=incised)
        return
    if kind=='Hare':
        for x,y,r in ((-5,3,2.65),(5,3,2.65),(-1,-7,2.1),(2,-11,2.1)):
            s.egg((x,y,0),(r,2*r,2.4),cut=incised)
        return
    bear=kind=='Bear'
    w=7.9 if bear else 6.35
    s.egg((0,-4.6,0),(w,4.16,3.14),n=2.55,cut=incised)
    for d in sides:
        s.egg((d*(w-2.4),-6,0),(3.22,3.16,2.53),cut=incised)
    s.egg((0,-2.52,0),(4.02,3.7,2.73),cut=incised)
    for i in (range(-2,3) if bear else (-1.5,-.5,.5,1.5)):
        x=i*(4.54 if bear else 5.44)
        y=7.16-i*i*(.77 if bear else 1.85)
        s.egg((x,y,0),(2.12 if bear else 2.4,3.28 if kind!='Lynx' else 2.72,2.71),i*12,cut=incised)
        if kind in ('Bear','Wolf','Fox'):
            s.egg((x*.94,y+4.66,0),(.94,1.23,1.68),i*7,cut=incised)

def mask(s,kind):
    """Frontal low relief. Ears, cheek arcs and inset eyes use the same stone."""
    if kind=='Paw':
        printmark(s,'Lynx')
        return
    if kind=='Grove':
        flower(s,10)
        return
    if kind=='Raven':
        s.egg((0,0,0),(9,9,3))
        for d in sides:
            s.egg((d*4,2,2),(5,2,2),d*31)
            s.cut((d*4,.1,3),(2,2,2))
        s.path((0,2,2,3.4),(0,-3,5,3.5),(0,-11,3,.7))
        return
    if kind=='Stag':
        for d in sides:
            s.path((d*3,3,0,2),(d*11,7,0,1.6),(d*12,14,0,1))
            s.path((d*8,6,0,1.5),(d*7,12,0,1.1))
        s.egg((0,-1,0),(6.8,7.6,3.5))
    else:
        s.egg((0,0,0),(9.75,7.7,3.52))
    for d in sides:
        if kind=='Bear':
            s.egg((8*d,6,0),4.1)
            s.cut((8*d,7,3),2.55)
        elif kind=='Hare':
            s.egg((5*d,9,0),(3.12,9.7,2.5),-d*14)
            s.cut((5*d,11,2.3),(1.45,6.1,1.32),-d*14)
        elif kind=='Dragon':
            s.path((5*d,3,0,4),(11*d,9,0,2.5),(9*d,15,0,1))
            for i in range(3):
                s.path((6*d,4-i*3,0,2.72),(14*d,4-i*4,0,1))
        elif kind!='Stag':
            s.path((6*d,3,0,4.33),(10*d,12,0,1.2))
            s.cut((d*8,7,2.45),(1.54,4.3,1.75),-d*22)
            s.path((5*d,-1,0,4),(12*d,-4.8,0,1.04))
        s.cut((4*d,.4,3),(2.74,1.51,2.55),d*(9 if kind=='Bear' else 28))
        if kind=='Kitsune':
            s.egg((7*d,-3.4,2.4),(2.65,.82,1.1),d*32)
    w=5 if kind in ('Dragon','Bear','Wolf') else 3.4
    s.path((0,-2,1,3.45),(0,-7,2,(w,3.6,3.8)))
    s.egg((0,-7,5),(w*.71,1.92,1.36))
    s.cut((0,-8,6.12),(w*.62,.53,.72))
    if kind=='Kitsune':
        star(s,(0,4,3),.41)

def head(s,kind):
    if kind in ('Paw','Grove'):
        b=s.at((0,0,0),roll=90)
        b.slab((0,0,0),(13,3.6,13),2)
        mask(s.at((0,0,3)),kind)
    elif kind=='Raven':
        s.egg((0,0,0),(10,10,10))
        s.path((0,-2,6,5.5),(0,-3,15,(3.2,3.24,4)),(0,-6,23,.91))
        for d in sides:
            s.cut((d*7,1,7),2.61)
            s.egg((d*6.3,.6,6.5),1.51)
            s.egg((d*6.4,3.6,6.4),(2.23,1.21,5),yaw=d*31)
    elif kind=='Bear':
        s.egg((0,0,0),(12,10.65,10))
        for d in sides:
            s.egg((9*d,8,0),4.65)
            s.cut((9*d,9,3),2.79)
            s.cut((d*6.2,1.5,8.46),2.24)
            s.egg((d*5.95,1,8),1.25)
        s.egg((0,-3,9),(6.64,5.64,6))
        s.egg((0,-1.5,14),(3.6,2.22,2))
        s.cut((0,-5,14),(5.3,.84,1.56))
    elif kind=='Hare':
        rabbit(s.at((0,0,0),yaw=-90,scale=.84),-18)
    elif kind=='Stag':
        deer_head(s.at((0,0,0),yaw=-90,scale=.73),'mini')
    elif kind=='Dragon':
        dragon_head(s.at((0,0,0),yaw=-90,scale=.61))
    else:
        canine(s.at((0,0,0),yaw=-90),wolf=kind=='Wolf')
        if kind=='Kitsune':
            star(s,(0,4,8),.62)
        if kind=='Wolf':
            for d in sides:
                for j in range(3):
                    s.path((d*6,-3-j*4,0,5),(d*(14-j),-8-j*5,-2,1.3))

def image(s,kind):
    # Seated beast with paws, breast, scalloped haunch and a turning tail.
    if kind in ('Grove','Paw'):
        s.path((0,0,0,7),(0,25,0,4))
        for d in sides:
            s.path((0,5,0,5),(15*d,13,0,3),(19*d,24,0,1.14))
            leaf(s.at((11*d,12,0),tilt=d*24,scale=.68))
        head(s.at((0,27,0)),kind)
        return
    bird=kind=='Raven'
    s.egg((0,12,-2),(12.7,15,11))
    s.path((0,12,0,11),(0,24,1,9.41),(0,32,3,7))
    for d in sides:
        if bird:
            s.egg((10*d,16,-2),(5,16,9),roll=-30)
        else:
            s.egg((10*d,8,-4),(6,9,10))
        s.path((6*d,20,5,4.4),(5*d,3,9,3.2))
        s.egg((5*d,2,11),(4.71,3.14,6))
        for k in sides:
            s.cut((5*d+k*1.61,3.68,16),(.44,1.22,2.55))
    head(s.at((0,33,4)),kind)
    if kind in ('Kitsune','Fox','Wolf','Dragon'):
        for j in (range(-3,4) if kind=='Kitsune' else [2]):
            s.path((0,9,-8,4),(j*5,15,-11,5.37),(j*7.3,25,-11,5.66),
                   (j*8,37-abs(j)*3,-10,4.23),(j*9,52-abs(j)*6,-8,.86))
