"""Gate, wall relief, lunar shrine, lantern and pond ornament."""
from math import pi, cos, sin
from .wood import rabbit, eye_pair
from .den import canine, paw

WORKS = ['gate', 'nocturne', 'luna', 'lantern', 'lotus']


def arc(s, c, radius, start, end, r, steps=48, **kwargs):
    points=[]
    for i in range(steps+1):
        t=i/steps
        angle = pi/180*(start+(end-start)*t)
        points.append((c[0]+radius*cos(angle), c[1]+radius*sin(angle), c[2], r(t) if callable(r) else r))
    s.path(*points, **kwargs)


def star(s, p, scale=1):
    s.egg(p, (1.54*scale, 6*scale, 2.12*scale))
    s.egg(p, (4.67*scale, 1.54*scale, 2.12*scale))


def gate(s):
    """Moon gate. The lintel joins both pillars above a flush open threshold."""
    for d in [-1, 1]:
        b = s.at((50*d,0,0))
        b.base(0,0,19,20,n=6,h=8)
        b.slab((0,41,0),(11,36,11),6)
        b.slab((0,10,0),(15,3,15),6)
        b.slab((0,14,0),(13,2,13),6)
        b.slab((0,75,0),(14.51,4.22,14.51),6)
        b.slab((0,79,0),(17,2.44,17),6)
        for i in [-1,1]:
            b.path((i*9,13,9,2.28), (i*9,74,9,2.28))
            b.path((i*9,13,-9,2.28), (i*9,74,-9,2.28))
        # Guardian fox, turned slightly toward the opening.
        g = b.at((0,13,13), yaw=-90+17*d, scale=.78)
        g.egg((2,14,0),(12.52,14.59,14.9))
        g.egg((-1,26,0),(10.29,17,12.93))
        g.egg((-5,36,0),(10,13,10.76), 19)
        for j in [-1,1]:
            g.path((-7,29,j*6,5.24),(-11,6,j*6,3.01))
            paw(g,(-13,4,j*6), scale=1.11)
        canine(g.at((-8,47,0),scale=1.19))
        b.path((d*7,21,15,4.67),(d*15,27,15,6.67),(d*18,39,12,6.1),
               (d*13,49,11,4.36),(d*14,56,13,1.13))
        # Reverse side medallion and acanthus-like carved leaves.
        for j in range(3):
            star(b, (0,28+16*j,-11), 1.13)
            for i in [-1,1]:
                b.egg((i*4,24+16*j,-11), (2.01,5.31,2.36), i*31)
    arc(s,(0,76,0),50,0,180,(10.7,10.7,11),n=3.18)
    for z in [-10.6,10.6]:
        for r in [42,58]:
            arc(s,(0,76,z),r,0,180,2.52)
        for i in range(1,20):
            a = i*pi/20
            s.egg((50*cos(a),76+50*sin(a),z),(4.54,2.51,2.21), i*9)
    keystone=s.at((0,126,0),roll=90)
    keystone.slab((0,0,0),(14,13,14),2)
    for d in [-1,1]:
        s.egg((0,126,13*d), (9,9,3.2))
        s.cut((3,129,15*d), (7.27,7.27,4))


def pine(s, x, y, z, height):
    t = s.at((x,y,z), scale=height/30)
    t.path((0,0,0,1.51),(0,24,0,1.07))
    for j in range(4):
        w = 10-j*1.45
        t.path((0,5+j*5,0,(w,1.49,2.11)),(0,16+j*5,0,.94))


def nocturne(s):
    """Flat-backed moonlit wolf relief for hanging on a wall."""
    disk=s.at((0,54,0),roll=90)
    disk.slab((0,0,0),(54,2.1,54),2)
    disk.slab((0,2.5,0),(51,1.34,51),2)
    arc(s,(0,54,4),51,0,360,2.64,steps=86)
    arc(s,(0,54,4),46,0,360,1.43,steps=78)
    disk.slab((-14,4,-16),(21.6,1.82,21.6),2)
    for x,y,size in [(14,87,.85),(27,80,.58),(6,93,.41),(-34,64,.62),(-36,49,.43)]:
        star(s,(x,y,5),size)
    for d in [-1,1]:
        for j in range(3):
            pine(s, d*(23+j*7), 22+j*5,5,26-j*5+(6 if d>0 else 0))
    s.egg((1,23,6), (29,9.11,3.68),-4)
    s.egg((-2,16,5),(19,4.11,2.79),3)
    # Wolf in profile. Chin and nose cut across the moon.
    s.egg((10,37,8),(13,12,5))
    s.egg((2,46,8),(11,18,5.42),28)
    s.path((0,45,8,9),(-7,58,9,7.31),(-9,65,9,6.77))
    canine(s.at((-9,67,9),tilt=-62,scale=.72),wolf=True, ears=18)
    for d in [-1,1]:
        s.path((-4,46,9+d*3,4.22),(-7+d*3,31,9+d*3,2.63),
               (-12+3*d,29,9+d*3,(5.66,2.37,2.57)))
    s.path((15,39,8,6.11),(22,33,8,5.68),(20,27,8,4.35),(9,25,10,2.61),(1,26,10,1.01))
    for i in [-1,1]:
        s.path((2,53,10,2.92),(9,45+i*4,9,1.82))


def luna(s):
    """Moon hare balanced on a crescent. The interior stays open to the sky."""
    s.base(0,0,43,20,n=2.98)
    arc(s,(0,51,0),42,50,304,lambda t:(1.11+12.31*sin(pi*t),)*2 + (1.33+8.4*sin(pi*t),), steps=71)
    for z in [-1,1]:
        arc(s,(0,51,z*6),42,110,259,2.1)
        for i in range(6):
            a = pi*(130+i*23)/180
            depth = 1.12+8.4*sin(pi*(130+i*23-50)/254)
            star(s,(42*cos(a),51+42*sin(a),z*depth),.61 if i%2 else .78)
    b=s.at((-4,8,3),yaw=-162)
    b.egg((5,14,0),(16,14.61,13.16))
    b.egg((-4,26,0),(11.61,15.86,10.52),27)
    b.egg((17,11,0),(6.07,6.78,6.55))
    for d in [-1,1]:
        b.egg((2,11,d*10),(11.4,8.71,6.13))
        b.egg((-7,5.3,d*9),(10.03,4.11,4.17))
        b.path((-7,26,d*7,4.31),(-12,10,d*7,2.94),(-16,7,d*7,3.04))
    rabbit(b.at((-10,41,0),tilt=-17,scale=.97), swept=-16)


def lantern(s):
    """Raven overlooking an open-sided garden lantern."""
    s.base(0,0,25,25,h=7,n=4)
    for y,h,r in [(9,3.4,19),(13,2,16),(37,2.5,14),(41,2,20),(43,2,25),(46,2,23),(49,2,21)]:
        s.slab((0,y,0),(r,h,r),5)
    s.slab((0,25,0),(9.8,14,9.8),4)
    for x in [-1,1]:
        for z in [-1,1]:
            s.path((x*10,49,z*10,3.07),(x*10,72,z*10,3.07))
            s.path((x*10,66,z*10,3.07),(x*5,72,z*10,3.07))
            s.path((x*10,66,z*10,3.07),(x*10,72,z*5,3.07))
            s.path((x*8,75,z*8,4.65),(x*17,72,z*17,3.91),(x*25,76,z*25,1.08))
    s.slab((0,72,0),(21,2.62,21),6)
    for j in range(6):
        r = 21-j*3
        s.slab((0,74+j*2.23,0),(r,1.72,r),6)
    b=s.at((0,85,0),yaw=-13)
    b.egg((0,13,0),(9.87,17,10.21),33)
    b.egg((-9,25,0),(8.71,8.19,8.31))
    b.path((-12,26,0,5.29),(-21,26,0,(5.7,3.41,3.51)),(-30,23,0,.93))
    eye_pair(b,(-13,27,7),.82)
    for d in [-1,1]:
        b.egg((5,15,d*7),(7,14.27,4.83),41)
        b.path((8,11,5*d,6.1),(16,5,5*d,4.25),(30,-2,6*d,(4,1.97,3.69)))
        b.path((-1,10,d*4,2.39),(-4,0,d*4,2.09),(-8,0,d*4,1.66))


def lotus(s, small=False):
    """Frog in a ring of opened water-lily petals."""
    s.base(0,0,41,41,h=4.7)
    for j in range(14):
        petal=s.at((0,4,0),yaw=j*360/14)
        petal.path((8,1,0,(11,3.78,7)),(26,6,0,(11.48,6.77,8.74)),
                   (34,10+j%2*5,0,(6.67,4.96,6.45)), (42,18+j%2*3,0,1.82))
        if not small:
            petal.cut((28,14.67+j%2*2,0),(8.3,3.12,5.33),26+j%2*7)
    s.egg((0,12,0),(23,10,23))
    s.egg((0,28,-1),(18,13.74,18.86),roll=23)
    s.egg((0,35,9),(20,10.11,15.91))
    s.cut((0,32,21),(20,.89,9))
    for d in [-1,1]:
        s.egg((d*11,41,12),(8.1,8.53,8.41))
        s.cut((d*12,43,18),(6.01,6.11,4.47))
        s.egg((d*12,43,18),4.24)
        s.cut((d*5.61,38,22.6),1.56)
        s.egg((d*16,22,-6),(8.6,9.47,15.36),tilt=d*43,roll=21)
        s.path((d*17,20,4,4.83),(d*12,16,-8,4.34),(d*20,15,-16,2.51))
        s.path((d*13,32,11,5.31),(d*19,25,12,4.63),(d*11,18,19,3.51))
        for j in [-1,0,1]:
            s.path((d*11,18,19,2.31),(d*(12+j*5),15,26-j,1.76))
            s.egg((d*(12+j*5),15,26-j),2.31)
