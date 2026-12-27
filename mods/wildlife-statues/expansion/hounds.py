"""The dog walk. Local dog faces look left. Ears, muzzles and poses are breed-specific."""
from studio import *
dog=collection("Dogs",(-26,14))

def biscuit(s,mat=WHITE):
    s.path((0,0,-10,1.86),(0,0,10,1.86),mat=mat)
    for d in (-1,1):
        for side in (-1,1):
            s.egg((0,1.3*side,d*10),(2.45,1.93,2.35),mat=mat)

def doghead(s,breed,blink=False,coat=CARAMEL):
    short=breed in ("pug","bulldog","boxer")
    long=breed in ("whippet","sausage","borzoi","collie","pointer")
    stop=9 if short else 17 if long else 13
    r=5.7 if short else 3.2 if long else 4.5
    face=INK if short else WHITE if breed in ("collie","husky","corgi","bernese") else coat
    ear=INK if short or breed in ("beagle","husky","bernese","collie","pointer") else coat
    root=8.0 if long else 9.3
    s.egg((0,0,0),(9.2,root,root),n=2.4 if short else 2.1,mat=coat)
    # stop, lips and chin
    s.path((-5,-2.4,0,(5,5.5,6.3)),(-stop,-3.25,0,(3.4,3.2,r)),blend=1,mat=face)
    s.path((-4.5,-6,0,(4.8,3.2,6)),(-stop+.4,-6,0,(2.7,1.48,r*.8)),mat=face)
    if breed in ("collie","husky","corgi","beagle","bernese","pointer","boxer"):
        s.path((-9.3,-2,0,(5,5,4.1)),(-8,3,0,(2.6,3.6,1.9)),(-5,7,0,1),mat=WHITE,paint=True)
    for d in (-1,1):
        s.egg((-stop+1.4,-4.7,d*r*.45),(3.9,3.3 if short else 2.3,r*.71),mat=face)
        s.cut((-stop+2.5,-6.12,d*r*.84),(4.8,.42,1.6),tilt=-5,yaw=12*d)
        eye=s.at((-6.95,1.07,d*root*.633),yaw=d*32)
        eye.egg((.94,1.75,0),(1.9,1.2,3),roll=15*d,mat=CARAMEL if breed=="bernese" else coat)
        if blink:
            eye.cut((-.16,-.2,0),(2.2,.54,2.64),roll=-d*9)
        else:
            eye.cut((-.15,0,0),(2.12,1.97,2.4))
            eye.egg((.52,-.1,0),(1.5,1.57,1.53),mat=INK)
            if coat==INK: eye.egg((-.74,.38,d*.15),(.47,.57,.57),mat=WHITE)
        if short:
            s.egg((-6.5,-3.2,5.8*d),(3,4.7,3.75),tilt=2,mat=face)
            s.cut((-8,4.7,d*2.6),(1.7,.43,3.4),roll=-d*11)
        if breed in ("husky","corgi","spitz","shepherd","bulldog"):
            length={"corgi":11.5,"spitz":7,"bulldog":6}.get(breed,10.6)
            e=s.at((.7,5,d*5.58),tilt=-6,roll=(22 if breed=="corgi" else 11)*d)
            e.path((0,0,0,(4.4,4.5,5)),(1,length*.52,0,(3.6,4,4.74)),
                   (1.85,length,0,1.99 if breed=="corgi" else .92),mat=ear)
            e.cut((-2.1,length*.54,0),(2.7,length*.44,3.03),-13)
            s.path((1,-1,d*5,5.6),(6,-3,d*9,2.9),(8,-4,d*10,.67),mat=face)
        elif breed in ("pug","boxer","whippet","borzoi","collie"):
            e=s.at((2,4,d*6),tilt=30 if breed in ("whippet","borzoi") else 0)
            e.path((0,0,0,4.3),(4,2,d*2,(4.7,3,2.4)),(4,-3,d*4,1.68),mat=ear)
        else:
            low={"sausage":13,"beagle":10,"retriever":8,"spaniel":14,"poodle":10}.get(breed,7)
            e=s.at((2,4,d*6),tilt=9 if breed=="pointer" else -12)
            e.path((0,0,0,3.7),(.2,-1,d*3,(5.4,4.1,2.5)),(-1,-low,d*4,(4.75,4.35,2.18)),mat=ear)
            if breed in ("poodle","spaniel"):
                for a in range(4):
                    e.egg((-4+a*2.36,-low-1-(a%2)*1.6,4.7*d),(2.83,4.7,2.63),mat=ear)
            else:
                e.cut((-3.52,-low*.5,d*6.4),(1.45,low*.61,1.6),tilt=7)
    if breed=="poodle":
        s.egg((.8,6.2,0),(10,7.37,10.1),mat=coat)
        for a in range(9):
            t=a*pi*2/9
            s.egg((7.5*cos(t),7.2+(a%2),7.5*sin(t)),(3.3,3.05,3.4),mat=coat)
    s.egg((-stop-2.45,-2.53,0),(2.25,1.95,r*.68),n=2.6,mat=INK)

def collar(s,y=0,mat=TEAL):
    s.egg((0,y,0),(9.37,2.9,9.09),n=2.5,mat=mat)
    s.egg((-8.57,y-2.2,2.32),(1.23,2.48,2.17),yaw=-10,mat=BRASS)

def curled(s,mat=CARAMEL,tip=WHITE,fluff=3.8):
    s.path((-1,-2,0,fluff),(7,2,0,fluff),(8,8,1,fluff),(5,13,1,fluff),(0,14,2,fluff),
           (-6,12,3,fluff*.88),mat=mat)
    s.path((-4,13,2,fluff*.92),(-9,10,4,fluff*.65),(-11,7,5,1.4),mat=tip)

def stand(s,breed,height=23,span=29,coat=CARAMEL,yaw=-32,tilt=0,head=13,
          stride=0,ruff=0,tail="sickle",fetch=False,base=True):
    # Variable shoulder, elbow, hock and toe placement, with a continuous taper at the waist.
    a=span/2
    thin=breed in ("borzoi","whippet","pointer")
    chest=8.4 if thin else 10.4
    h=height
    if base: s.base(0,0,a+17,15.5,h=3.8,n=3.7)
    s.path((-a,h,0,(11,11,chest)),(-.4*a,h+1,0,(9,10.6,chest*.94)),
           (.57*a,h+2.5,0,(9,6.1 if thin else 8.37,chest*.77)),(a,h+1,0,(9.7,9.2,chest*.92)),blend=1,mat=coat)
    if breed in ("corgi","collie","bernese"):
        s.egg((-a-2,h-1,0),(11.8,11.1,chest*1.01),mat=WHITE,paint=True)
    if breed in ("beagle","shepherd","corgi","husky"):
        s.egg((2,h+9,0),(a*.96,9,chest+1),mat=RUST if breed=="corgi" else INK,paint=True)
    f=1 if not thin else .76
    for d in (-1,1):
        z=d*(chest*.59)
        rear=a-stride*d
        front=-a+stride*d
        s.path((-a,h+2,z,5.21*f),(-a+.9,h*.67+2,z,3.64*f),
               (front+1,9,z,2.35*f),(front,6,z,2.84*f),mat=coat)
        s.egg((a-1,h-.7,z),(6.99*f,9.28,4.9*f),tilt=-17,mat=coat)
        s.path((a,h,z,5*f),(a-2.7,h*.76,z,4.2*f),
               (rear+3.7,h*.43+4,z,2.92*f),(rear+1,6,z,2.32*f),mat=coat)
        for x in (front-1.5,rear-.47):
            paw(s,(x,5.88,z),0,.97*f,WHITE if breed in ("corgi","husky","bernese","collie") else coat)
        if breed=="poodle":
            for x in (front+1,rear+2): s.egg((x,11,z),(4.1,4,4.13),mat=coat)
    s.path((-a,h+2,0,(10.1,9.9,chest)),(-a-6,h+head,0,(8,9,8.25)),mat=coat)
    if ruff:
        for i in range(11):
            t=i*2*pi/11
            s.egg((-a-4+8.8*cos(t),h+6+(i%3)*1.44,8.25*sin(t)),(ruff,ruff*1.68,ruff),tilt=-12,
                  mat=WHITE if breed=="collie" else coat)
    else: collar(s.at((-a-4.0,h+head-6.2,0),tilt=6))
    skull=s.at((-a-8,h+head+3.2,0),yaw=yaw,tilt=tilt)
    doghead(skull,breed,coat=coat)
    if fetch: biscuit(skull.at((-16,-6.24,0),roll=11))
    t=s.at((a+5,h+4,0))
    if tail=="curl": curled(t,coat,WHITE,4.52 if breed=="husky" else 3.39)
    if tail=="flag":
        t.path((0,0,0,3.33),(10,4,0,3),(15,12,-2,2.2),(15,19,-3,1),mat=coat)
        t.egg((15,19,-3),(5.6,6,5.6),mat=coat)
    if tail=="rush":
        t.path((0,0,0,5.41),(10,-4,1,6),(16,-11,2,5.33),(24,-15,4,4.1),(30,-14,6,1.13),mat=coat)
    if tail=="low":
        t.path((0,0,0,3.3),(7,-4,1,2.4),(11,-16,1,1.8),(16,-22,4,1.31),(24,-21,5,.85),mat=coat)
    if tail=="sickle":
        t.path((0,0,0,3.8),(10,4,-2,2.89),(16,11,-5,2.33),(17,17,-6,1.15),mat=coat)
    if tail=="point":
        t.path((0,0,0,3.48),(15,1,0,2.56),(27,.3,0,1),mat=coat)
    if tail=="bob": t.egg((2,1,0),(5.3,5,5),mat=WHITE)

@dog("Corgi • Short Strides",finish=True,view=(-29,14))
def corgi(s): stand(s,"corgi",18,31,RUST,-41,5,10,2,tail="bob")

@dog("Dachshund • Long Way Home",view=(-18,11),stone="sandstone")
def dachshund(s): stand(s,"sausage",17,43,yaw=-17,tilt=-10,head=11,stride=2.8)

@dog("Retriever • Bring It Back",finish=True,view=(-37,13))
def fetch(s): stand(s,"retriever",25,29,BRASS,-30,-5,13,2,tail="rush",fetch=True)

@dog("Standard Poodle • Parade Day",view=(-15,10),stone="whitemarble")
def poodle(s): stand(s,"poodle",31,25,head=19,stride=3,ruff=5.2,tail="flag")

@dog("Whippet • Wind on the Heath",view=(-16,11))
def whippet(s): stand(s,"whippet",33,33,yaw=-14,tilt=-9,head=14,stride=5.2,tail="low")

@dog("Sheltie • Sheepdog on Watch",view=(-24,12),stone="chalk")
def sheltie(s): stand(s,"collie",24,26,yaw=-49,head=15,ruff=4.46,tail="rush")

@dog("Pointer • In the Reeds","mlc",(-18,10),stone="sandstone")
def pointer(s):
    stand(s,"pointer",28,32,yaw=-8,head=8,tilt=-6,stride=6,tail="point")
    for a in range(5):
        b=s.at((24-a*2.4,3,11),tilt=16-8*a)
        b.path((0,0,0,1.12),(0,13+a*2,0,.75))
        b.egg((0,13+a*2,0),(1.8,4.2,1.68))

def sit(s,breed,coat=CARAMEL,angle=-33,up=0,lean=0,fluff=False,big=False,lift=False):
    s.base(0,0,26,17,h=4,n=3.23)
    s.path((8,15,0,(13,11,11.8)),(0,22,0,(12,12,10.5)),(-6,31,0,(11,12,11)),
           (-9,42,0,8.37),mat=coat)
    bib=WHITE if breed in ("husky","spitz","bernese","beagle") else coat
    s.egg((-11,29,0),(7.63,13.4,8.97),tilt=4,mat=bib)
    for d in (-1,1):
        s.egg((5,13,d*8.1),(11,8.95,6.44),tilt=12,mat=coat)
        paw(s,(-1.3,6.6,d*10.6),0,1.08,bib)
        if lift and d==1:
            s.path((-9,31,7,5),(-11,19,9,3.86),(-19,23,10,3.14),(-22,28,10,3),mat=coat)
            paw(s,(-23,28,10),-12,1.05,bib)
        else:
            s.path((-9,30,6.5*d,4.9),(-10,19,6.5*d,3.4),(-11,7,6.5*d,2.68),mat=coat)
            paw(s,(-13,6.28,6.5*d),0,1.13,bib)
    if fluff:
        for d in (-1,1):
            for j in range(5):
                s.path((-10+j*3.5,35,8*d,4.85),(-9+j*4,25+j*.74,10*d,3.65),
                       (-6+j*4,21+j*.86,11*d,.95),mat=bib)
    collar(s.at((-8.5,37.5,0),tilt=5))
    doghead(s.at((-10.33,45,0),yaw=angle,tilt=up,roll=lean,scale=1.23 if big else 1.1),breed,coat=coat)
    t=s.at((14,11,0))
    if breed=="pug": curled(t,coat,INK,2.13)
    else:
        r=5.78 if fluff else 3.31
        t.path((0,0,0,r),(7,-2,3,r),(10,-3,10,r),(4,-4,16,r*.88),(-5,-4,17,r*.4),mat=coat)

@dog("Husky • First Snow",finish=True,view=(-21,13),stone="whitemarble")
def husky(s): sit(s,"husky",SILVER,-15,-51,fluff=True)

@dog("Pug • Head Tilt",view=(-38,13))
def pug(s): sit(s,"pug",angle=-58,lean=-18,big=True)

@dog("Bernese • Shake a Paw",finish=True,view=(-34,15))
def bernese(s): sit(s,"bernese",INK,angle=-43,lean=12,fluff=True,big=True,lift=True)

@dog("Spaniel • Long Ears",view=(-32,12),stone="whitemarble")
def spaniel(s): sit(s,"spaniel",angle=-68,lean=12,big=True)

@dog("Spitz • Plume Tail",view=(-23,13))
def spitz(s): stand(s,"spitz",21,24,yaw=-38,head=12,ruff=5,tail="curl")

@dog("Beagle • Follow That Scent","mlc",(-27,18))
def beagle(s):
    s.base(-3,0,42,17,h=3.7,n=3.6)
    s.path((-10,22,0,(12,10,10)),(0,22,0,9),(16,25,0,10))
    for d in (-1,1):
        z=6*d
        s.path((-11,22,z,5.33),(-10,14,z,3.1),(-16+d*4,6,z,2.89))
        s.path((16,25,z,5.3),(13,19,z,4),(20+d*4,12,z,2.73),(18+d*4,6,z,2.51))
        for x in (-17+d*4,16+d*4): paw(s,(x,5.9,z))
    s.path((-11,23,0,9.5),(-20,21,0,8),(-25,17,0,7.83))
    collar(s.at((-21,20,0),tilt=94))
    doghead(s.at((-28,17,0),tilt=25,yaw=-17),"beagle")
    s.path((22,27,0,3.45),(29,34,0,2.54),(32,43,1,2),(31,50,2,1))
    for i in range(3): s.egg((-36+i*2,4,8+i%2*2),(2.2,1.64,2))

@dog("Puppy • Guarding the Bowl",view=(-35,21))
def dinner(s):
    s.base(-4,0,39,22,h=4,n=3.6)
    s.egg((5,12,0),(22,10,12))
    for d in (-1,1):
        s.egg((16,10,d*8),(10,6.6,7.3))
        s.path((-8,16,d*7,5.5),(-14,8,d*9,3.4),(-22,7,d*10,3.2))
        paw(s,(-23,6.22,d*10))
    s.path((21,13,0,3.82),(28,15,2,3.22),(31,23,3,1.5))
    doghead(s.at((-13,22,0),tilt=13,yaw=-21,scale=1.2),"retriever")
    s.slab((-31,6.7,1),(10,3.64,10),2)
    s.egg((-31,9.4,1),(9.2,3.4,9.2))
    s.cut((-31,12.3,1),(7.2,5.2,7.2))
    for i in range(5):
        s.egg((-31+3.38*cos(i*1.26),9.78,1+3.38*sin(i*1.26)),(2.3,2.57,2.4))

@dog("Terrier • Through the Hoop","mlc",(-38,10),stone="whitemarble")
def agility(s):
    s.base(0,0,34,23,h=4,n=3.6)
    arc(s.at((2,31,0),yaw=90),(0,0,0),25.4,0,360,3.17,segments=40)
    for d in (-1,1):
        s.path((0,4,18*d,4),(2,15,19*d,3.6))
    s.path((3,31,0,(12,9,9)),(-11,32,0,(10,10,9)),(-17,37,0,8))
    s.path((7,31,0,5.54),(17,34,0,3),(26,41,-1,1))
    for d in (-1,1):
        s.path((-12,29,6*d,4.6),(-14,23,6*d,3),(-24,21+d,6*d,2.5))
        paw(s,(-26,21+d,6*d),7)
        s.path((6,32,6*d,5.8),(14,29,6*d,4.4),(21,24+d,6*d,2.7))
        paw(s,(22,23+d,6*d),160)
    doghead(s.at((-22,39,0),tilt=-7,yaw=-15),"shepherd")
    # A trailing scarf meets the top rim and supports the mid-air jump.
    s.path((-14,39,-3,4.7),(-9,45,-4,3.4),(-1,49,-6,3.22),(4,55,-6,3.05),
           (12,53,-6,2.83),(16,54,-5,1.1))
    s.path((-9,45,-4,2.9),(-4,43,-8,2.1),(6,46,-8,1.29))
