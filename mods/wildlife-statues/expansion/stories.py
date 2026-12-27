"""Small narratives for the market square and the fireside."""
from studio import *
from spirits import fox_sit,fox_stand,vixen
from cats import kitty,foot
from hounds import doghead,stand
from friends import nose
from sculptures.motifs import flower,mask,leaf
def scene(title,view=(-24,17),sizes="mlc",**kw):
    return collection("Fireside stories")(title,sizes,view,
        uses=("spirits.py","hounds.py","cats.py","friends.py","pasture.py"),**kw)

@scene("Fennec • Lost in the Dunes",(-26,14),"smlc",finish=True,stone="sandstone")
def fennec(s):
    s.base(0,0,35,21,h=4,n=2.43)
    s.egg((0,4,0),(33,6,18))
    s.egg((-14,6,6),(24,3.31,10),tilt=5)
    s.egg((5,17,0),(18,11,12.15),mat=CARAMEL)
    for d in (-1,1):
        s.egg((10,15,d*7),(9.79,6.86,6.16),mat=CARAMEL)
        s.path((-4,18,d*7,5.21),(-14,11,7*d,3.42),(-21,10,7.5*d,3.21),mat=WHITE)
        paw(s,(-23,10,7.45*d),0,.98,WHITE)
    s.egg((-10,23,0),(10,12,10),mat=CARAMEL)
    b=s.at((-14,29,0),yaw=-48,tilt=0,roll=-8)
    vixen(b,CARAMEL,INK,INK,False)
    for d in (-1,1):
        e=b.at((2,5,d*5.8),tilt=-8,roll=29*d)
        e.path((0,0,0,(5.84,6.56,7.64)),(1,10,0,(4.86,10,8.81)),(2,24,0,1.36),mat=CARAMEL)
        e.cut((-2.67,9,0),(4.54,12.6,6.61))
        e.egg((.24,10,0),(2.13,9.49,4.65),mat=WHITE)
    s.path((17,18,0,6.32),(26,16,6,7.42),(26,13,14,6.82),(17,11,18,6.13),(7,10,16,4.97),mat=CARAMEL)
    s.path((11,10,17,5.36),(4,10,15,4.36),(-3,10,16,1.29),mat=INK)

@scene("Fox Family • Safe at Last",(-20,23),stone="whitemarble")
def family(s):
    s.base(-2,1,50,31,h=4,n=2.8)
    a=s.at((9,.87,-8),yaw=-23,scale=1.03)
    fox_sit(a,1,look=-30,chin=28,napping=True)
    a.path((14,17,0,7.24),(23,12,8,8.32),(19,10,19,7.56),(5,9,24,6.41),(-19,8,24,4.74),(-30,8,20,1.17))
    for i,scale in enumerate((.57,.51)):
        b=s.at((-26+21*i,2.22,2+9*i),yaw=-111+32*i,scale=scale)
        fox_sit(b,1,look=-41+34*i,chin=-22,napping=i==1)
        b.path((14,14,0,6.94),(23,10,5,7.11),(20,9,19,6.56),(8,9,22,2.41))

@scene("Fox • One Last Butterfly",(-18,14),stone="chalk")
def butterfly(s):
    s.base(-6,0,59,20,h=5,n=3.3)
    fox_stand(s.at((11,0,0)),1,-18,-5)
    s.path((32,30,0,5.74),(41,27,0,8.15),(52,28,3,8.64),(63,39,4,5.47),(64,49,6,1.08))
    s.path((-46,4,4,3.41),(-52,22,4,2.73),(-49,42,4,2.23),(-40,52,3,1.71))
    for i in (-1,1):
        b=s.at((-50,21+i*6.3,4),tilt=54*i,scale=1.34)
        leaf(b,14,4,2)
    flower(s.at((-40,52,3),scale=.92,roll=-35))
    b=s.at((-35,62,3),tilt=29,yaw=-31)
    b.egg((0,0,0),(2.22,8,2.11))
    for d in (-1,1):
        b.egg((d*6,3,1),(7.26,5.14,1.96),tilt=d*34)
        b.egg((d*5,-4,1),(5.76,3.62,1.96),tilt=-d*26)
        b.path((0,6,0,1.41),(3*d,11,0,.97))

@scene("Fox • The Story Keeper",(-25,18),stone="sandstone")
def storyteller(s):
    s.base(0,0,42,29,h=4,n=3.47)
    a=s.at((5,3,-9),yaw=-51,scale=.91)
    fox_sit(a,1,look=-22,chin=23)
    a.path((18,11,0,6.42),(26,9,6,6.73),(28,13,16,6.33),(24,19,20,5.34),(19,22,20,1.67))
    for d in (-1,1):
        b=s.at((-9+13*d,8,11),tilt=d*13,roll=-9)
        b.egg((0,0,0),(14.1,3.7,14.96),n=7)
        b.egg((0,-2,0),(14.7,2,15.3),n=7)
        for j in range(-2,3):
            b.egg((0,3.69,j*4.2),(8.62-j*.58,.83,.71),n=3)
    s.egg((28,12,14),(4,8.41,4),n=4)
    s.path((28,20,14,2.44),(29,26,14,.77))

@scene("Puppies • Tug of War",(-10,13))
def tug(s):
    s.base(0,0,67,22,h=4,n=3.6)
    for d in (-1,1):
        b=s.at((37*d,1,0),yaw=0 if d>0 else 180,scale=.79)
        stand(b,"retriever" if d<0 else "beagle",23,24,yaw=-d*7,head=7,tilt=12,stride=3.77,tail="sickle",base=False)
    s.path((-14,19,0,2.41),(0,17,0,2.17),(14,19,0,2.41))
    for d in (-1,1):
        s.egg((13*d,19,0),(3.62,4.16,4.47))
        s.path((14*d,19,0,2.87),(18*d,16,4,1.98),(21*d,14,8,1.56))
    for i in range(6): s.egg((-8+i*3,17.7,0),(1.61,2.53,2.67),tilt=-15)

@scene("Dog and Cat • Unlikely Friends",(-12,14))
def peace(s):
    s.base(0,0,43,23,h=4,n=3.36)
    s.egg((-12,14,-3),(24.76,10.58,14.02))
    for d in (-1,1):
        s.path((3,16,-4+d*7,5.41),(14,8,-4+d*7,3.62),(27,7,-4+d*8,3.42))
        paw(s,(28,7,-4+d*8),178,1.22)
    doghead(s.at((2,23,-5),yaw=-109,tilt=5,scale=1.11),"spaniel")
    s.path((-27,17,-3,4.24),(-35,13,7,3.55),(-30,8,15,2.96),(-12,8,18,1.61))
    s.egg((19,13,8),(13.41,9.56,9))
    kitty(s.at((13,20,9),yaw=-56,scale=.83),asleep=True)
    s.path((28,16,9,3.41),(33,13,12,2.83),(26,7,16,2.32),(12,7,17,1.66))

@scene("Cat • The Little Astronomer",(-30,14),finish=True)
def stargazer(s):
    from cats import windowsill
    windowsill(s.at((6,0,-1)),SILVER,-32,-14,reach=25)
    # A broad, floppy stargazer's hat with a stitched trim.
    b=s.at((1,50,-1),tilt=-8,roll=-11)
    b.egg((0,1,0),(18.33,2.17,17.37),mat=DUSK)
    b.path((0,3,0,(12,4.42,12)),(2,14,0,7.23),(8,21,0,4.17),(16,23,1,2.11),(20,18,2,.74),mat=DUSK)
    b.egg((0,5,0),(11.99,2.15,11.99),mat=BRASS)
    star(b,(3,13,6.19),4.96,BRASS)
    # Brass telescope pointed up from a short stand.
    s.egg((-26,3,10),(15,3.37,11.86),n=3)
    for i in range(3):
        t=2*pi*i/3
        s.path((-26,25,10,2.48),(-26+10*cos(t),5,10+8*sin(t),1.59),mat=CARAMEL)
    s.path((-26,25,10,3.14),(-26,33,10,2.61),mat=BRASS)
    f=s.at((-25,34,10),tilt=-24,yaw=-12)
    f.path((7,0,0,3.42),(-16,0,0,5.38),n=5,mat=BRASS)
    for x in (-16,-8,6): f.egg((x,0,0),(1.61,6.14 if x<0 else 4.4,6.14 if x<0 else 4.4),n=4,mat=INK)
    f.egg((-18,0,0),(1.1,4.89,4.89),mat=ICE)

@scene("Jackalope • The Post Rider",(-24,13),stone="sandstone")
def post_rider(s):
    s.base(0,0,39,21,h=4,n=3.74)
    s.egg((8,19,0),(22,15,13))
    s.egg((-11,26,0),(12,15,11),tilt=19)
    s.egg((27,22,0),(7.44,6.16,7))
    for d in (-1,1):
        s.egg((14,15,d*8.14),(11.23,11.36,7.25))
        s.egg((5,7,10*d),(13,4.01,5.71))
        s.path((-16,25,d*6,5.62),(-18,7,7*d,3.71))
        paw(s,(-21,6.39,7*d))
        s.egg((9,24,d*13),(10.86,8.46,3.51),n=6)
        s.egg((9,28,d*15),(11.22,4.47,2.68),n=5)
        s.egg((9,24,d*17.38),(2,2.37,1.47))
        s.egg((1,32,d*8),(1.78,7.32,7.19),n=3)
    b=s.at((-18,40,0),yaw=-32,tilt=-8)
    nose(b,"rabbit",1)
    for d in (-1,1):
        b.path((-2,6,7*d,3.33),(-3,16,13*d,2.99),(4,25,16*d,2.32),(16,31,17*d,1.11))
        for i in range(3): b.path((-3+5*i,16+5*i,13*d+i*d,2.56),(-9+i*5,26+i*4,18*d,.97))

@scene("Otters • Hands Across the Stream",(-11,43),stone="whitemarble")
def tandem(s):
    s.base(0,0,44,28,h=5,n=2.63)
    for d in (-1,1):
        b=s.at((0,0,d*11.45),yaw=d*5)
        b.egg((0,12,0),(24.19,8.64,9.77))
        b.egg((-20,18,0),(10.31,9.87,9.44))
        b.egg((-24,24,0),(7.16,6.67,6.91))
        for z in (-1,1):
            b.egg((-15,20,z*7.63),(3,3.66,3.44))
            b.cut((-20,26,5.22*z),(1.77,2.11,2.1))
            b.egg((-20,25.7,5.11*z),(1.29,1.64,1.43))
            b.egg((-25,29,z*2.59),(3.42,2.93,3.46))
            b.egg((19,15,z*5),(8.32,4.73,3.66),tilt=22)
            b.path((-10,14,z*7,4.57),(-6,20,z*9,3.43),(-4,22,z*(12 if z==-d else 3),3.02))
        b.egg((-28,30,0),(2.07,2.23,2.63))
        b.path((17,11,0,5.87),(29,10,2*d,4.63),(39,8,4*d,3.1),(43,6,1*d,1.27))
    for i in range(3): s.egg((6+6*i,5,0),(5.23,1.3,4.61))

@scene("Winter Mail • Sled Dog",(-14,16),stone="whitemarble")
def sled(s):
    s.base(0,0,82,22,h=5,n=3.83)
    stand(s.at((-36,1,0),scale=1.11),"husky",26,30,1,-29,-6,13,5.8,4.17,"curl",base=False)
    for d in (-1,1):
        s.path((-46,37,d*8,3.14),(-33,25,d*12,2.19),(-14,24,12*d,1.91),(15,21,12*d,1.98))
        s.path((7,14,12*d,2.7),(12,8,12*d,2.64),(23,7,12*d,2.77),(69,7,12*d,2.77))
        s.path((17,9,12*d,2.76),(21,18,12*d,2.76),(60,18,12*d,2.76),(68,40,12*d,2.24))
        s.path((59,7,12*d,2.67),(57,18,12*d,2.61))
        s.path((18,19,12*d,2.25),(16,22,12*d,2.16),(62,22,12*d,2.26))
    s.egg((41,17,0),(26,2.13,14),n=7)
    s.path((68,40,-12,2.37),(68,40,12,2.37))
    for i,(x,y,z,k) in enumerate([(28,26,3,8.83),(49,30,-1,12.04),(29,39,2,6.43)]):
        s.egg((x,y,z),(k,k,k),n=7)
        s.egg((x,y,z),(k+.86,2.16,k+.86),n=7)
        s.egg((x,y,z),(2.17,k+.86,k+.86),n=7)
