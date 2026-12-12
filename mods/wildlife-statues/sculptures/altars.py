"""Dedicatory altars. Distinct table, bust, colonnade and sanctuary plans."""
from .catalogue import register
from .motifs import *
from random import Random

ages=('Pristine','Ancient','Overgrown','Damaged','Ruined','Reclaimed')

def table(s,kind,age,small):
    s.base(0,0,31,24,h=5,n=2.4)
    for y,h,w,d in [(6,2,27,21),(17,10,24,18),(26,2,27,20),(29,2,30,23)]:
        s.slab((0,y,0),(w,h,d),2.45)
    if small:
        # Flat offering top. Recessed seal with a high-relief animal portrait.
        s.egg((0,16,17),(14.2,13,3))
        s.cut((0,16,21),(12,11.1,3.73))
        mask(s.at((0,15.4,17.7),scale=.77),kind)
    else:
        mask(s.at((0,15,17.88),scale=.78),kind)
        for d in sides:
            leaf(s.at((d*16,9,15),tilt=-28*d,yaw=-42*d,scale=.94))
    if age in (2,5):
        weave(s.at((0,6,0)),18.3,19,1.22,1.4,1.07)
        flower(s.at((-15,26,17),yaw=30,scale=.59),6,False)
    if age in (1,3,4,5):
        s.path((11,32,18,1.63),(15,26,15,1.41),(12,20,16,1.08),(16,14,15,.76),cut=True)
        s.cut((-19,31,17),(6,3.8,4.8),21)
        s.cut((21,6,17),(5,3,5))
    if age>=3:
        s.cut((24,29,7),(10,9,15),-30,n=3.4)
        s.cut((-13,3,20),(8,5,5))
    if age>=4:
        s.cut((-21,31,-6),(18,16,26),-23,n=3.35)
        s.path((-12,34,17,2.61),(-9,25,19,2.5),(-3,18,19,1.51),(-6,10,19,.85),cut=True)
        for i in range(4):
            s.egg((-26+i*4,4,9+i*3),(5,3.25,5),tilt=i*33,n=3.7)

def pier(s,height,kind,age,index):
    s.base(0,0,11.2,11.2,h=6,n=5)
    s.slab((0,8,0),(9.32,3.5,9.32),4)
    s.slab((0,height/2+4,0),(7.21,height/2-4,7.21),2.4)
    for i in range(8):
        b=s.at((0,0,0),yaw=i*45)
        b.path((0,9,7,1.38),(0,height-1,7,1.38))
    for y in range(19,height-4,18):
        s.slab((0,y,0),(8.68,1.08,8.68),2)
    if height>=60:
        for level,w,h in [(0,9.7,2.11),(3,11.26,1.6),(6,12.72,1.83)]:
            s.slab((0,height+level,0),(w,h,w),4)
        for d in sides:
            leaf(s.at((0,height-13,d*7),yaw=90-90*d),14,3.6,2.63)
    else:
        for j in range(3):
            s.cut((-6+j*6,height,2-j*2),(4.5,2+j,9),tilt=20-j*31,n=3.4)
    if age in (2,5):
        weave(s.at((0,7,0)),8,height-8,1.6 if height>40 else .87,index*.6,1.19)
    if age in (1,3,4,5):
        for y in range(21,height,27):
            s.path((0,y+5,8,1.12),(-4,y,7,1.4),(1,y-4,7,1.03),(-2,y-10,8,.87),cut=True)
            s.cut((7,y,-4),(3,4,5),tilt=38)

def shrine(kind,age,tier,n):
    s=Clay()
    seed=kinds.index(kind)
    if tier==0:
        # Spend most of the 32 voxel height on a full-width projecting cartouche.
        s.base(0,0,23,18,h=4,n=2.3)
        s.slab((0,17,0),(18,14,14),2.6)
        s.slab((0,30,0),(20,1.6,16),2.6)
        s.slab((0,33,0),(23,2,18),2.6)
        s.egg((0,16,11),(15,14,4.5))
        mask(s.at((0,15,16),scale=1.10 if kind not in ('Stag','Hare') else .91),kind)
        if kind=='Wolf':
            for d in sides:
                s.path((d*8,12,17,3.2),(d*12,5,17,1.7))
        if age in (1,3,4,5):
            s.path((9,36,14,2.1),(14,29,11,1.72),(12,23,12,1.53),(17,13,8,1),cut=True)
            s.cut((-14,35,14),(7,3.85,5),tilt=24)
            s.cut((-11,2,16),(5,3,4))
        if age>=3:
            s.cut((17,35,1),(12,9,18),tilt=-35,n=3.5)
        if age>=4:
            s.cut((-14,30,-7),(14,16,15),tilt=-19,n=3.8)
            s.egg((-16,5,10),(6,6,6),tilt=32,n=4)
        if age in (2,5):
            weave(s.at((0,5,0)),16,22,1.19,1.86,1.05)
            flower(s.at((-14,10,12),yaw=28,scale=.73),6,False)
    elif tier==1:
        table(s,kind,age,False)
        b=s.at((0,29,-10))
        b.slab((0,4,0),(17,4,11),3)
        b.path((0,6,0,(14,6,9)),(0,17,0,8))
        head(b.at((0,19,2),yaw=-12 if age<4 else 36,roll=24 if age>=4 else 0,scale=1.06),kind)
        if age in (2,5):
            weave(b,10,18,.88,1.1)
        if age>=3 and kind not in ('Hare','Stag'):
            b.cut((9,32,1),(8.53,9,11),tilt=-28)
    else:
        grand=tier==3
        span=73 if grand else 58
        # Three wide stairs lead up to the freestanding table.
        for i in range(4 if grand else 3):
            s.slab((0,1.55+3*i,-i*2),(span-2*i,1.6,48-4*i),7)
        floor=11 if grand else 8
        top=s.at((0,floor,0))
        table(top.at((0,0,11),scale=.85 if grand else .75),kind,age,False)
        style=seed%3
        h=88 if grand else 66
        for d in sides:
            x=d*(48 if grand else 39)
            broken=(age>=4 and d==1 or age==3 and d==-1)
            y=(19+seed%4*5 if d==1 else 38) if broken else h
            pier(top.at((x,0,-18)),y,kind,age,d)
            if grand:
                pier(top.at((x,0,19)),(21 if age>=4 else 41 if age==3 else 66),kind,age,d)
                if age<3:
                    g=top.at((x,74,19),yaw=d*18,scale=.58)
                    if seed%2:
                        image(g,kind)
                    else:
                        g.egg((0,6,0),8)
                        head(g.at((0,16,0)),kind)
            if broken:
                # A fallen drum on a bed of broken masonry.
                top.egg((x,4,4),(10,5.72,12),n=3.1)
                t=top.at((x,8,-2),tilt=d*6,yaw=35,roll=90)
                t.slab((0,4,0),(8,12,8),2.2)
                t.slab((0,12,0),(9.25,2,9.25),3)
            elif age>=3 or style==2:
                top.egg((x,h+10,-18),(7,5,7))
                head(top.at((x,h+17,-18),scale=.63),kind)
        if age<3 and style!=2:
            if style==0:
                # A stepped pediment with upturned eaves.
                for i in range(3):
                    top.slab((0,h+10+i*4,-18),(span-6+i*3,2.38,11+i),6)
                for d in sides:
                    top.path((0,h+34,-18,4.85),(d*38,h+20,-18,4.52),(d*(span-3),h+24,-18,3.62),(d*span,h+30,-18,1.76))
                top.egg((0,h+24,-18),(26,11,9))
                mask(top.at((0,h+24,-9),scale=.87),kind)
            else:
                r=48 if grand else 39
                arc(top,(0,h+6,-18),r,0,180,(7.4,7.4,9))
                for i in range(1,12):
                    a=i*pi/12
                    top.egg((r*cos(a),h+6+r*sin(a),-9),(4,2.42,2.54),15*i)
                star(top,(0,h+6+r,-8),1.6)
        # The large votive niche holds an idol. Fallen finials survive the collapse.
        top.base(0,-16,22,16,h=12,n=4)
        b=top.at((0,14,-16),yaw=-13 if age>=3 else 0)
        if age<4:
            image(b.at((0,0,0),scale=1.23 if grand else .98),kind)
        else:
            b.egg((0,2,0),(15,6,12),n=3.3)
            head(b.at((-3,10,3),yaw=22,tilt=52),kind)
            rng=Random(31+seed)
            for i in range(14):
                x=rng.choice(sides)*rng.uniform(19,42)
                z=rng.uniform(-12,28)
                top.egg((x,3,z),(rng.uniform(4,9),rng.uniform(4,7),rng.uniform(3,8)),i*67,n=4)
        if age in (2,5):
            for d in sides:
                t=top.at((d*22,0,7),tilt=-d*24)
                for j in range(4):
                    leaf(t.at((0,0,j*3),tilt=j*21-42),length=22-j*2,width=5,cuts=False)
                flower(top.at((d*22,9,18),scale=.76),7)
        if age in (1,3,4,5):
            for j in range(5):
                s.cut(((-1)**j*(13+j*10),2,47-2*j),(3+j,2.6,5.3),j*17,n=3.1)
        if age>=3:
            s.cut((-span+6,7,36),(21,12,19),-26,n=3.52)
            s.cut((span-4,6,-42),(19,16,17),28,n=3.2)
    return s.fire(n)

for kind in kinds:
    for idx,label in enumerate(ages):
        register('altars','Sanctuaries',kind.lower()+'altar'+str(idx),
                 kind+' Shrine - '+label,lambda t,n,k=kind,i=idx:shrine(k,i,t,n),
                 -18,17,(32,64,128,224))
