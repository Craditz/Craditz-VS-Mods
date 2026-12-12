"""Botanical studies. Flowers grow from leaf axils and overlapping whorls."""
from .catalogue import register
from .motifs import *

flowers={
    'rose':('Wild Rose',5,4,7,12),
    'sun':('Sunflower',17,2,2.8,6),
    'lily':('Tiger Lily',6,1,5.7,11),
    'poppy':('Poppy',4,2,9,8),
    'daisy':('Oxeye Daisy',13,1,2.85,4),
    'iris':('Bearded Iris',3,2,6.1,13),
    'chrys':('Chrysanthemum',13,5,3.2,11),
    'camellia':('Camellia',7,3,6.1,7),
    'waterlily':('Sacred Lotus',9,3,4.8,12),
    'aster':('Wood Aster',8,2,4,6),
}
def corolla(s,key):
    label,count,rows,w,h=flowers[key]
    s.egg((0,0,0),(6.5,6.5,4.36))
    for j in range(rows):
        q=1-.55*j/rows
        for i in range(count):
            t=s.at((0,0,1.88*j),tilt=360*(i+j*.45)/count,scale=q)
            z=h*(1+j/rows)
            curl= -6 if key=='iris' and j==0 or key=='lily' else z*.68
            t.path((0,2,0,2.58),(0,10,z*.3,(w,7,2.34)),(0,16,z*.69,(w*.78,4,2.12)),
                   (1,21,curl,(w*(.78 if key in ('poppy','rose','camellia') else .36),2.83,1.64)))
            if count<=10:
                t.path((0,8,z*.36+2,.63),(0,16,z*.7+2,1.06),cut=True)
    if key in ('lily','iris','poppy'):
        for i in range(6):
            t=s.at((0,0,2),tilt=i*60)
            t.path((0,0,0,1.73),(0,5,14,1.54))
            t.egg((0,5,14),(1.6,2,1.8))
    else:
        size=10 if key=='sun' else 5
        s.egg((0,0,3+rows),(size,size,4.55))
        for j in range(32 if key=='sun' else 8):
            a=j*2.39996
            r=(j+1)**.5*1.55
            s.egg((r*cos(a),r*sin(a),7.82+rows-2.22*(r/size)**2),1.18)

def plant(s,key):
    s.base(0,0,18,14,h=3.7)
    s.path((0,2,0,4.6),(-3,20,1,2.65),(1,36,-3,2.28),(0,49,0,2.75))
    for i,(x,y,z) in enumerate([(-1,4,0),(-1,4,0),(-2,15,1),(0,28,-2)]):
        leaf(s.at((x,y,z),tilt=(-1)**i*(36+i*7),roll=i*12-5,scale=1.51 if i!=3 else 1.21),16,4,1.9)
    corolla(s.at((0,49,0),roll=-29,tilt=12),key)

def dish(s,key):
    s.base(0,0,23,23,h=3)
    corolla(s.at((0,4,0),roll=-90),key)

def fungus(s,size=1):
    s.path((0,0,0,5.45),(-1,9,0,3.41),(2,20,0,3.84))
    s.egg((0,12,0),(6,1.6,6))
    s.egg((2,20,0),(15,4.73,15))
    s.egg((2,22,0),(13.22,8.91,13.22))
    for i in range(11):
        a=2.4*i
        r=3.2*(i+1)**.5
        s.egg((2+cos(a)*r,30.55-r*r*.031,sin(a)*r),(1.92,1.43,1.92))
    for i in range(14):
        b=s.at((2,16,0),yaw=i*360/14)
        b.egg((0,1,7),(1,1.44,6),roll=-15)
def ring(s,n):
    s.base(0,0,41 if n>3 else 34,41 if n>3 else 23,h=3.66)
    for i in range(n):
        a=i*2*pi/n
        p=(31*cos(a),4,31*sin(a)) if n>3 else ((-16,4,6),(2,4,-4),(19,4,5))[i]
        fungus(s.at(p,yaw=i*61,tilt=i%3*8-8,scale=(.8-.22*(i%3==2)) if n>3 else (.85,1.25,.56)[i]))
        for j in sides:
            leaf(s.at(p,yaw=i*51,tilt=j*45,scale=.67),cuts=False)

def acorn(s):
    s.base(0,0,26,21,h=3)
    for d in sides:
        t=s.at((d*9,16,0),tilt=-d*25,scale=1 if d==1 else .82)
        t.egg((0,0,0),(10,14,10))
        t.egg((0,9,0),(12,6,12))
        t.path((0,12,0,2.55),(0,16,0,1.93),(-3,19,0,1.33))
        for j in range(12):
            t.at((0,9,0),yaw=j*30).egg((0,0,11.3),(2.4,3.1,1.7),tilt=30)
        leaf(s.at((0,4,10),tilt=72*d,scale=1.62))

def cone(s):
    s.base(0,0,20,19,h=4)
    s.egg((0,26,0),(12,24,12))
    for j in range(8):
        for i in range(9):
            r=9+5*sin(j*.58)
            t=s.at((0,6+j*5.8,0),yaw=i*40+j*19)
            t.path((0,0,r-5,4.8),(0,5,r,(4.7,6,3)),(0,11,r+1,1.58))
def fern(s):
    s.base(0,0,23,17,h=4)
    for j in range(5):
        f=s.at((0,3,0),yaw=j*137,roll=17+j*5,scale=1-.057*j)
        pts=[]
        for i in range(15):
            y=i*4
            z=i*i*.19
            pts.append((0,y,z,2.32-i*.04))
            if i>1:
                for d in sides:
                    leaf(f.at((0,y,z),tilt=d*(82-i*3),roll=i*3,scale=1.18-i*.032),13,3.2,2.53,False)
        f.path(*pts)
def bonsai(s,pine=False):
    s.base(0,0,38,23,h=6,n=4)
    s.slab((0,8,0),(34,4,19),4)
    s.slab((0,12,0),(37,2,22),4)
    s.path((-9,13,0,9),(-14,23,0,7.51),(5,35,1,6.26),(0,48,0,5),
           (9,58,0,4.41),(5,70,0,2.9))
    for i in range(8):
        t=s.at((-9,13,0),yaw=i*45)
        t.path((0,10,0,4),(0,1,13,2.56),(3,0,18,1.26))
    for j,(x,y,z,u,v) in enumerate([(-34,41,1,1,33),(36,49,1,2,39),(-22,58,-6,0,47),(3,70,0,6,58),(6,45,15,1,34)]):
        s.path((u,v,0,4.56),((x+u)*.5,y-9,z*.53,3.56),(x,y,z,2.52))
        for i in range(7):
            a=i*2.4
            p=(x+9*cos(a),y+(i%3)*2,z+6*sin(a))
            if pine:
                s.path((*p,(9,4.11,8)),(p[0],p[1]+12,p[2],1.27))
            else:
                s.egg(p,(10,6,9))
def wreath(s):
    arc(s,(0,0,0),33,0,360,5.3)
    for i in range(16):
        for d in sides:
            leaf(s.at((0,0,0),tilt=i*22.5).at((0,33,2),tilt=86+d*38),15,4,2)
    for i in range(5):
        flower(s.at((0,0,0),tilt=i*72).at((0,33,5),scale=1.17),7)
def bells(s):
    s.base(0,0,28,16,h=4)
    for d in sides:
        t=s.at((d*4,3,0),scale=1 if d<0 else .75)
        t.path((0,0,0,3),(0,32,0,2.5),(d*7,54,0,2.36),(d*17,57,0,2.17),(d*23,49,0,2))
        for j in range(3):
            a=t.at((d*23,49,0),yaw=j*120)
            a.egg((0,-7,3),(4.5,9,4.15),roll=-21)
        for i in sides:leaf(t.at((0,0,0),tilt=i*25,scale=2.3),width=3)
def sunflower_vase(s):
    s.base(0,0,16,16,h=5)
    s.egg((0,15,0),(16,16,16))
    s.slab((0,29,0),(10,6,10),2)
    s.slab((0,35,0),(13,2,13),2)
    for i in range(5):
        t=s.at((0,33,0),yaw=137*i,roll=i*13)
        t.path((0,0,0,2.31),(0,34,0,1.91))
        leaf(t.at((0,8,0),tilt=41,scale=1.1))
        corolla(t.at((0,34,0),roll=-75,scale=.74),'sun')
class Botanical(Clay):
    def sample(self,spacing):
        # Drop single specks or two-cell pollen fragments before the connectivity test.
        import numpy as np
        a=super().sample(spacing)
        if max(a.shape)>130:return a
        def neighbours(mask):
            p=np.pad(mask.astype('uint8'),1)
            return sum(np.roll(p,k,i)[1:-1,1:-1,1:-1] for i in range(3) for k in (-1,1))
        strong=(a>0)&(neighbours(a>0)>=2)
        a[~strong & (neighbours(strong)==0)]=0
        return a

def fired(func,n):
    s=Botanical()
    func(s)
    return s.fire(n)

def add(slug,title,fn,el=17,small=0):
    register('petals','The Herbarium',slug,title,lambda t,n:fired(fn,n),-15,el,(small,0 if slug=='fern' else 64,112,176))
for key,(label,*_) in flowers.items():
    add('bloom'+key,label+' in Bloom',lambda s,k=key:plant(s,k),15,32 if key in ('daisy','aster','rose') else 0)
    add('pool'+key,label+' Rosette',lambda s,k=key:dish(s,k),44,32)
add('fairyring','Fairy Ring',lambda s:ring(s,9),38)
add('morels','Toadstool Family',lambda s:ring(s,3),17,32)
add('acorns','Oak Twins',acorn,18,32)
add('cone','Pine Cone',cone,15,32)
add('fern','Unfurling Fern',fern,24)
add('bonsai','Wind over the Maple',bonsai)
add('pinepot','Mountain Pine',lambda s:bonsai(s,True))
add('garland','Wildflower Wreath',wreath,12)
add('bells','Snowdrops',bells,12)
add('bouquet','Sunflowers in a Vase',sunflower_vase,25)
