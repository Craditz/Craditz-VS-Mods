"""Wildlife miniatures, from pollinators to a family of seals."""
from .motifs import *
from .catalogue import register
from .spirit import wings
from .den import paw
from .legend import membrane
from .wood import eye_pair
from .tide import fish_head

def bug(s,kind):
    s.base(0,0,27,22,h=3.5)
    s.egg((0,8,0),(18,6,15))
    s.egg((0,13,0),(11 if kind=='bee' else 6,8,17))
    s.egg((0,16,11),(8,7,7))
    for d in sides:
        s.egg((d*5,19,14),(4,4,3.36))
        s.cut((d*6,20,16),2.1)
        s.path((3*d,19,11,1.3),(7*d,26,14,1.13),(12*d,29,16,1.55))
        for j in range(3):
            z=8-j*7
            s.path((3*d,12,z,2),(11*d,13,z+4,1.81),(17*d,6,z+3,1.5))
        if kind=='bee':
            for j in range(4):s.egg((0,13,-13+j*5),(11.33-j*.21,8.44,1.87))
            s.egg((16*d,23,-3),(18,4,8),d*29,yaw=-d*18)
        if kind=='beetle':
            s.egg((6*d,15,-3),(6.5,9,14),-d*11)
            for j in range(3):
                s.cut((d*(6+j*2),23,-3),(1.36,2,11),-d*21)
            s.path((d*2,17,15,2.77),(d*7,20,24,2.22),(d*10,26,28,1.76),(d*7,29,28,.91))
        if kind in ('moth','butterfly','dragonfly'):
            t=s.at((0,13,2),tilt=d*(39 if kind!='dragonfly' else 13))
            if kind=='dragonfly':
                for j in sides:
                    t.egg((d*26,0,j*8),(27,2.1,6.54),yaw=d*j*8)
                    t.egg((d*30,2,j*9),(20,1.06,1.06),yaw=d*j*8)
                s.path((0,14,-9,4),(0,17,-43,2.78))
                for i in range(6):s.egg((0,15+i*.41,-16-i*5),(4.14-i*.14,4.3-i*.17,2))
            else:
                t.egg((d*20,0,8),(21,3.65,13),yaw=d*24)
                t.egg((d*16,0,-10),(16,3.61,12),yaw=-d*16)
                for j in (1,-1):
                    x,z=(27,12) if j==1 else (19,-11)
                    t.egg((d*x,3,z),(6.51,2,6.51))
                    t.cut((d*x,5,z),(4.33,2.33,4.33))
                    t.egg((d*x,4,z),(2.6,1.9,2.6))
                for i in range(4):
                    t.path((d*6,3,0,1.12),(d*23,3,-6+i*4,1))
                if kind=='moth':
                    t.path((d*19,0,-11,6.7),(d*30,0,-23,4.1),(d*32,2,-39,1.94))

def seal(s,baby=False):
    s.egg((1,11,0),(25,11,12))
    s.path((-12,11,0,12),(-19,21,0,9.56),(-19,27,0,8.61))
    s.path((9,11,0,10),(24,7,0,7),(32,5,0,4))
    h=s.at((-20,28,0),yaw=-47)
    h.egg((0,0,0),(10,9.32,9.87))
    for d in sides:
        h.egg((-8,-3,d*2.53),(6,4.3,4))
        for i in range(3):h.cut((-12,-2-i*1.33,d*5),.86)
        s.egg((36,4,d*5),(10,2.88,4.67),11,d*34)
        s.egg((-11,5,d*13),(13,3.43,5),-8,d*32)
    h.egg((-13,-.6,0),(2,2,2.6))
    eye_pair(h,(-6,1,7.48),1.27)
def beach(s,pair):
    s.base(0,0,47,29 if pair else 20,h=4)
    seal(s.at((0,4,-8 if pair else 0)))
    if pair:seal(s.at((-10,4,13),yaw=154,scale=.58),True)
def walrus(s):
    beach(s,False)
    h=s.at((-20,32,0),yaw=-47)
    for d in sides:
        h.egg((-10,-3,d*4),(7,5,5.4))
        h.path((-12,-6,5*d,3),(-16,-17,6*d,2.43),(-15,-25,7*d,1.03))
def crab(s):
    s.base(0,0,38,23,h=3.6)
    s.egg((0,14,0),(18,9,14))
    s.egg((0,16,-2),(20,7.2,13))
    for d in sides:
        s.path((d*5,18,9,2.33),(d*7,25,9,2))
        s.egg((d*7,26,9),3.67)
        s.cut((d*7,26,12),2.18)
        for i in range(4):
            z=5-i*4
            s.path((13*d,12,z,3.26),(d*(28-i),14,z*1.46,2.67),(d*32,4,z*1.54,1.95))
        s.path((d*12,15,5,4),(d*24,18,13,4.36),(d*25,30,15,5.43))
        s.egg((26*d,32,14),(9,8,6))
        s.path((d*30,32,14,4.76),(d*31,42,14,3.85),(d*24,49,14,1.4))
        s.path((d*23,32,14,4.16),(d*17,38,14,3.63),(d*19,44,14,1.32))
def octopus(s):
    s.base(0,0,41,41,h=4)
    s.egg((0,22,-3),(16,21,17))
    s.egg((0,13,1),(19,12,15))
    for i in range(8):
        t=s.at((0,0,0),yaw=i*45)
        t.path((0,15,8,8),(-4,10,20,6),(1,7,30,4.71),(9,9,32,4.1),
               (11,13,29,3.24),(8,15,26,2),(6,13,27,1.13))
        for j in range(4):
            t.egg((j*2,7+j,34),(1.34,1.52,1.36))
    for d in sides:
        s.egg((d*9,24,11),5.56)
        s.cut((d*9,24,16),(4,2.3,2.45))
        s.egg((d*9,24,14),2.6)
def pairfish(s):
    s.base(0,0,39,17,h=4)
    for d in sides:
        f=s.at((0,20+d*10,0),yaw=90-90*d,tilt=9)
        f.egg((0,0,0),(22,10,8))
        f.egg((-14,0,0),(11,9,7))
        f.path((13,0,0,6),(22,0,0,4))
        for j in sides:
            f.path((20,0,0,3),(31,9*j,0,(4,5,2)))
            f.cut((-18,2,5*j),2.51)
            f.egg((-18,2,4*j),1.58)
            f.egg((2,7*j,0),(11,5,2.44))
def panda(s,raccoon=False):
    s.base(0,0,39,24,h=4.2)
    s.egg((-5,19,0),(19,17,15))
    s.egg((-10,29,0),(14,19,12))
    h=s.at((-14,44,0),yaw=24)
    h.egg((0,0,0),(14,12,11))
    h.egg((0,-4,9),(6,5,7))
    h.egg((0,-2,15),(2.62,2,2.11))
    for d in sides:
        h.egg((d*9,9,0),(5.2,6.56,3.66),tilt=-d*30)
        h.cut((d*9,10,2),(3.33,4.42,2.88))
        h.egg((d*7,0,8),(5.47,4,2.77),-d*32)
        h.cut((d*6,0,10),2.9)
        h.egg((d*6,0,9),1.83)
        s.egg((1,12,d*12),(12,10,7))
        s.egg((-9,6,d*13),(9.4,3.87,5.1))
        s.path((-13,29,d*9,6),(-23,22,d*10,4.73),(-27,25,6*d,4))
    s.egg((-27,25,0),(6,7,6))
    s.egg((-27,29,0),(7.36,3.72,7.36))
    s.path((-27,30,0,2),(-26,35,0,1.37))
    s.path((7,12,0,8),(21,11,0,7.23),(30,18,0,8),(30,34,-4,7),(19,45,-5,3.2))
    for j in range(5):s.egg((31-j*j*.51,18+j*5,-1-j),(8.87-j*.44,3.6,8.8-j*.45),tilt=j*13)
def bat(s):
    s.base(0,0,22,18,h=4)
    s.egg((0,16,0),(10,16,9))
    head(s.at((0,28,2),scale=.74),'Fox')
    for d in sides:
        t=s.at((0,0,0),yaw=90-90*d)
        t.path((4,24,0,5),(22,39,-4,4),(38,44,0,3),(56,16,0,1.51))
        for i in range(4):
            t.path((24,39,0,3),(15+11*i,24+i,0,(9,8,2.53)),(10+14*i,9+i*2,0,1.61))
def birdpair(s):
    s.base(0,0,31,15,h=4)
    s.path((-28,6,0,4),(-19,11,0,5),(21,9,0,4),(29,7,0,2.6))
    for d in sides:
        t=s.at((13*d,19,0),yaw=90-90*d)
        t.egg((0,0,0),(10,12,9),32)
        t.egg((-5,10,0),8.15)
        t.path((-9,9,0,3.14),(-16,7,0,1.11))
        for j in sides:
            t.cut((-8,12,6.91*j),2.2)
            t.egg((-8,12,6.3*j),1.38)
            t.egg((1,1,j*7),(7,12,4.2),48)
            t.path((4,0,j*2,4.3),(20,-5,j*3,1.8))
def moonmoth(s):
    s.at((0,0,0),roll=90).slab((0,0,0),(36,2.52,36),2)
    arc(s,(0,0,3),34,0,360,2.23)
    s.egg((0,-2,3),(3,15,3))
    for d in sides:
        s.egg((d*14,8,3),(16,8,3),d*32)
        s.egg((d*12,-6,3),(11,8,3.19),-d*41)
        s.path((d*12,-8,4,5.42),(d*18,-19,4,2.33),(d*11,-26,4,1.24))
        for y in (10,-9):
            s.cut((d*15,y,6),(4.4,4.42,2.66))
            s.egg((d*15,y,5),2.43)
        s.path((0,11,3,1.44),(d*6,20,3,1.52),(d*12,21,3,1.87))
    star(s,(0,24,3),1.32)
    for i in range(3):s.egg((0,-17-i*5,3),2-i*.32)

def add(k,title,fn,az=-23,el=16,mini=32):
    def fire(t,n):
        s=Clay()
        fn(s)
        return s.fire(n)
    register('wilds','Field Notes',k,title,fire,az,el,(mini,64,112,192))

for k in ('bee','beetle','moth','butterfly','dragonfly'):
    add('field'+k,k.title()+' at Rest',lambda s,v=k:bug(s,v),-26,42,0)
add('seal','Basking Seal',lambda s:beach(s,False),-36)
add('pups','Mother Seal and Pup',lambda s:beach(s,True),-24,24,0)
add('walrus','Tusked Walrus',walrus,-37)
add('crab','Fiddler on the Shore',crab,-12,21)
add('octo','Eight Arms',octopus,-17,31)
add('twinfish','Passing in the Stream',pairfish,-19,10)
add('bandit','Acorn Bandit',panda,9,19)
add('bat','Bat at Dusk',bat,-12,12,0)
add('birds','Two on a Bough',birdpair,-9,15)
add('mothmoon','Luna Moth Relief',moonmoth,-8,9)
