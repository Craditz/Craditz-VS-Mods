"""Garden fittings in relief, freestanding stone and paired mirror images."""
from .catalogue import register
from .motifs import *
from .aviary import spread
from .spirit import antlers

def pole(s,order,wings=False):
    s.base(0,0,21,19,h=6,n=4)
    for i,k in enumerate(order):
        t=s.at((0,6+i*30,0))
        t.slab((0,15,0),(13.7,15.41,10.86),4)
        t.slab((0,2,0),(16,2,13),4)
        for d in sides:
            t.path((d*13,4,7,2.37),(d*13,30,7,2.37))
            leaf(t.at((d*13,6,0),yaw=-d*90),21,6,2.87,False)
        mask(t.at((0,14,11)),k)
    y=30*len(order)+6
    s.slab((0,y,0),(16,2,13),4)
    s.slab((0,y+3,0),(18,1.62,15),4)
    if wings:
        for d in sides:
            spread(s.at((0,y-28,0),scale=.45),d)
    s.egg((0,y+6,0),(10,6,9))
    head(s.at((0,y+14,0)),order[-1])

def bowl(s,kind):
    s.base(0,0,16,16,h=5)
    s.path((0,5,0,9),(0,18,0,6),(0,29,0,9))
    weave(s.at((0,5,0)),7,23,1.26,0,.93)
    s.egg((0,31,0),(26,9.45,26))
    s.slab((0,33,0),(26,2.18,26),2)
    s.cut((0,41,0),(23,12.6,23))
    for i in range(8):
        a=s.at((0,0,0),yaw=i*45)
        leaf(a.at((0,21,7),roll=62),18,4,2.1,False)
    if kind=='Grove':
        for i in range(12):
            t=s.at((0,31,0),yaw=i*30)
            t.path((0,0,19,4),(0,3,25,(5,4.33,4)),(0,10,27,1.36))
    elif kind=='Paw':
        printmark(s.at((0,29,0),roll=-90,scale=1.23),'Lynx')
    else:
        image(s.at((0,36,-21),yaw=-18,scale=.45),kind)

def fountain(s,kind):
    s.base(0,0,34,27,h=4)
    s.slab((0,9,0),(32,6,25),2)
    s.slab((0,15,0),(34,2,27),2)
    s.cut((0,18,0),(29,11,22),n=3.4)
    s.slab((0,30,-19),(20,26,7),5)
    s.egg((0,56,-19),(20,17,6))
    arc(s,(0,54,-13),18,0,180,2.53)
    for d in sides:
        s.path((17*d,9,-13,3.5),(17*d,56,-13,3.22))
        leaf(s.at((16*d,15,-11),tilt=d*16),26,5,2.55)
        leaf(s.at((16*d,15,-11),tilt=-d*23),19,5,2.41)
    if kind in ('Grove','Paw'):
        mask(s.at((0,50,-12),scale=1.31),kind)
    else:
        head(s.at((0,45,-9)),kind)
    s.path((0,34,-13,5.1),(0,34,3,4.52))
    s.cut((0,34,6),(2.72,2.72,9))
    for i in range(9):
        t=s.at((0,0,0),yaw=(i-4)*17)
        t.egg((0,11,25+5*abs(i-4)/4),(2.67,3,2.36),tilt=45,n=3.14)

def sentinel(s,kind,side):
    s.base(0,0,19,17,h=7,n=6)
    s.slab((0,16,0),(15,10,14),6)
    s.slab((0,26,0),(18,2,16),6)
    s.slab((0,29,0),(19,1.72,17),6)
    image(s.at((0,32,0),yaw=side*28),kind)
    for d in sides:
        leaf(s.at((d*4,10,14),tilt=-d*31),14,3,2)
    star(s,(0,17,14),1.12)

def bracket(s,kind):
    # Flat rear, projecting head, level cap for joining a wall course.
    s.slab((0,24,0),(18,24,5),6)
    s.path((0,5,0,6),(0,29,11,12),(0,43,19,8))
    head(s.at((0,23,18),roll=7,scale=.88),kind)
    s.slab((0,47,10),(21,3,20),6)
    for d in sides:
        s.path((d*14,4,2,3),(d*14,24,14,4),(d*14,43,19,5))
        leaf(s.at((d*15,8,9),yaw=-d*54,roll=26),26,6,2)

def way(s,kind):
    s.base(0,0,21,15,h=4,n=3)
    s.slab((0,24,0),(17,20,10),4)
    s.egg((0,43,0),(17,14,10),n=2.6)
    mask(s.at((0,35,10),scale=1.04),kind)
    for d in sides:
        leaf(s.at((d*4,5,10),tilt=-d*29),18,3.46,2.1)
    for j in range(4):
        s.cut((13,5+j*8,-5),(7.21,2,5.82),tilt=27)
    s.cut((-12,52,5),(5.4,5.2,5.3),tilt=35,n=3)

def skull(s,horns):
    s.base(0,0,28,18,h=4,n=2.5)
    s.egg((0,18,-3),(18,18,12))
    s.path((0,19,0,11),(0,9,11,(7,7,8)))
    for d in sides:
        s.egg((d*11,11,1),(7,8,7))
        s.cut((d*10,20,7),(7.13,7.02,8.9),d*21)
        s.cut((d*3,10,18),(2.51,4,4.76),d*15)
        for j in range(4):
            s.egg((d*(1.44+2.8*j),5.73,15-j*2),(1.55,3.66,2.17))
        if horns=='Ram':
            t=s.at((d*17,25,-5))
            arc(t,(d*9,-1,0),12,-85 if d==1 else 25,155 if d==1 else 263,lambda u:2.1+5.6*(u if d==1 else 1-u))
        if horns=='Bison':
            s.path((d*11,23,-7,7),(d*24,24,-7,5.4),(d*33,28,-4,4),(d*36,39,0,1.21))
    if horns=='Stag':
        antlers(s.at((0,22,-5),scale=1.72))
def pawcup(s):
    s.base(0,0,25,25,h=4)
    s.egg((0,7,3),(22,7,17))
    s.cut((0,14,4),(19,7,13))
    for i in (-1.5,-.5,.5,1.5):
        x=i*12
        z=-18+i*i*4
        s.egg((x,7,z),(6.17,8,9),yaw=i*17)
        s.cut((x,16,z),(4.17,5.2,6.33),yaw=i*17)
def claw(s):
    s.base(0,0,19,18,h=5,n=5)
    s.egg((0,21,-4),(13,19,11))
    for i in (-1.5,-.5,.5,1.5):
        s.path((i*5,21,0,5.26),(i*7,12,6,4.74),(i*8,6,13,1.27))
    s.slab((0,34,0),(18,3,17),6)
    s.slab((0,38,0),(20,2,19),6)
def add(slug,title,fn,az=-20,el=16,tiers=(0,64,112,192)):
    def sculpture(t,n):
        s=Clay()
        fn(s)
        return s.fire(n)
    register('relics','Totems and Garden Stone',slug,title,sculpture,az,el,tiers)
for k in kinds:
    slug=k.lower()
    add(slug+'pole',k+' Totem',lambda s,k=k:pole(s,[k]),-17,12,(32,64,112,176))
    add(slug+'bowl',k+' Birdbath',lambda s,k=k:bowl(s,k),-18,29)
    add(slug+'spring',k+' Fountain',lambda s,k=k:fountain(s,k),-24,22)
    add(slug+'way',k+' Waystone',lambda s,k=k:way(s,k),-16,12,(32,64,112,160))
    if k not in ('Paw','Grove'):
        for d in sides:
            add(slug+('west' if d<0 else 'east'),k+' Sentinel - '+('West' if d<0 else 'East'),
                lambda s,k=k,d=d:sentinel(s,k,d),-d*9,11)
    if k in ('Fox','Wolf','Bear','Dragon','Raven'):
        add(slug+'corbel',k+' Corbel',lambda s,k=k:bracket(s,k),-32,12)
for i,(title,order) in enumerate([
    ('Covenant of Claws','Paw Bear Wolf'),('Watchers of the Air','Fox Wolf Raven'),
    ('Roots and Branches','Grove Hare Stag'),('Nine Lives','Hare Raven Kitsune'),
    ('Ancient Pact','Stag Bear Dragon'),('Among the Pines','Raven Fox Bear'),
    ('Trail of the Moon','Paw Fox Hare'),('Bloom and Fang','Grove Paw Fox'),
    ('Call of the Wild','Wolf Bear Raven'),('Storm and Stream','Grove Raven Dragon')]):
    add('pact'+str(i),title+' Totem',lambda s,o=order.split(),v=i:pole(s,o,v%2==1),-14,10,(0,64,128,224))
for animal in ('Bison','Ram','Stag','Wolf'):
    add(animal.lower()+'bone',animal+' Skull',lambda s,k=animal:skull(s,k),-20,19)
add('pawcup','Paw Offering Bowl',pawcup,-13,42,(32,64,96,160))
add('clawfoot','Claw Foot Plinth',claw,-23,17,(32,64,96,160))
