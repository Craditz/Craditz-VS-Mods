"""The den. Anatomy is posed in small local frames around hip, shoulder and skull."""
from math import sin, cos, radians

WORKS = ['pounce', 'ember', 'greeting', 'runners', 'playbow']


def paw(s, p, tilt=0, scale=1, mat=1):
    f = s.at(p, tilt=tilt, scale=scale)
    f.egg((0, 0, 0), (4.4, 2.65, 3.05), -7, n=2.45, mat=mat)
    for side in [-1, 1]:
        f.cut((-3.75, .82, side*1.1), (2.12, 1.54, .29), 18)


def canine(s, wolf=False, asleep=False, ears=0, color=False):
    white, dark = (2, 3) if color else (1, 1)
    # Tapered muzzle below the stop, projecting cheek ruffs.
    s.egg((0, 0, 0), (9.35, 8.65, 8.9), tilt=5)
    for d in [-1, 1]:
        s.path((-2, -2.5, d*5, (5.6, 4.6, 4.6)),
               (3, -3, d*8, (4, 3.6, 3.1)), (7, -3.6, d*10.5, 1.1), mat=white)
        s.path((-3, -4, d*3, (4, 4.4, 4.6)), (4, -6.7, d*6.3, (3.1, 2.1, 3.4)),
               (6.9, -7.4, d*8.5, .6), mat=white)
    wide = 1.17 if wolf else 1
    s.path((-5, -3, 0, (5.3, 5, 6.3)), (-12.8, -4, 0, (4.6, 3.5, 3.85*wide)),
           (-15.6, -3.9, 0, (2.6, 2.3, 2.55*wide)), blend=1)
    s.path((-7, -6.6, 0, (5, 2.46, 4.8)), (-14.3, -6.3, 0, (2.4, 1.3, 2.7)), mat=white)
    s.egg((-17.1, -3.45, 0), (2.25, 1.94, 2.6*wide), 7, n=2.5, mat=dark)
    for d in [-1, 1]:
        s.cut((-12.9, -5.85, 3.55*d), (5.2, .49, 1.45), 1, yaw=15*d)
        # Near ear is cocked a little further back than the far one.
        ear = s.at((2, 4.35, d*5.3), tilt=-ears - d*3, roll=17*d, scale=.81 if wolf else 1)
        ear.path((0, 0, 0, (4.4, 3.4, 4.98)), (1, 5.6, 0, (3.35, 4.9, 3.82)),
                 (2.7, 12.7, 0, (.79, 1, .91)), blend=.72)
        ear.egg((1.36, 7.3, 0), (3.98, 6.8, 5), mat=dark, paint=True)
        ear.cut((-2.34, 6.4, -.21*d), (2.73, 5.94, 2.62), -14)
        e = s.at((-6.66, 1.26, d*5.8), tilt=8, yaw=39*d)
        e.egg((0, 1.9, 0), (1.56, 1.2, 3.3), roll=d*11, blend=.61)
        if asleep:
            e.cut((-.05, -.27, 0), (1.78, .59, 3.74), roll=-d*13)
        else:
            e.cut((-.36, 0, 0), (2.35, 1.85, 2.62), roll=-d*21)
            e.egg((.68, -.38, 0), (1.33, 1.20, 1.38), mat=dark)


def pounce(s):
    """A fox diving snout first into a bank of snow, rear legs lifted clear."""
    s.base(0, 0, 48, 19, h=4, n=2.5)
    s.egg((-23, 5.1, 0), (22, 6.8, 15), 4, mat=2)
    s.egg((-5, 5, -6), (17, 4.2, 10), -8, mat=2)
    s.egg((22, 4, 3), (19, 4.1, 10), 4, mat=2)
    # Rear of the arch carries the weight of the brush.
    s.path((-11, 36, 0, (10, 12, 11.5)), (0, 48, 0, (10, 10, 10)),
           (11, 52, 0, (11, 10.6, 10.7)), blend=1.6)
    s.egg((-8, 40, 0), (12, 15, 11.2), -28)
    s.egg((-15, 32.5, 0), (9.5, 12, 10), -39, blend=1.4)
    s.egg((-14, 26.5, 0), (10.3, 6, 9), 42, mat=2)
    for d in [-1, 1]:
        x = d*2.3
        s.path((-8, 35, 7*d, (6, 9, 5.3)), (-7+x, 25, 7*d, 3.6),
               (-12+x, 15, 7.4*d, (2.9, 4, 2.72)), blend=.95)
        s.path((-10+x, 20, 7.1*d, 3.06), (-16+x, 10, 7.4*d, 2.84), mat=3)
        paw(s, (-16+x, 10, 7.4*d), 48, .9, 3)
        s.egg((13, 51, d*6.25), (10.25, 7.67, 6.1), 4)
        s.path((13, 49, d*7, 6), (24, 48+x, 7.1*d, (5.44, 3.65, 3.4)),
               (30, 45+x, 7.6*d, 2.97), blend=1.5)
        s.path((28, 46+x, 7.66*d, 3.09), (36+x, 43+x*1.7, 7.5*d, 2.36), mat=3)
        paw(s, (37+x, 42+x*1.7, d*7.5), 142+x*5, .88, 3)
    canine(s.at((-23.3, 27, 0), tilt=48, yaw=-12), ears=19, color=True)
    s.path((14, 57, 0, 6.1), (23, 64, -2, (7.6, 7.6, 7.5)),
           (31, 74, -4, (8.42, 9.1, 8.6)), (32, 84, -6, (7.4, 8.2, 7.6)),
           (29, 91, -6, 5.6), blend=1)
    s.path((32, 85, -6, 7.26), (28, 94, -5, 5.23), (20, 101, -3, 1.1), mat=2)


def ember(s):
    """Nose tucked into the tail. The outer brush doubles as a low rim."""
    s.base(0, 0, 44, 36, h=3.7)
    s.egg((-2, 17, -9), (34, 16.5, 21), 5, -5)
    s.egg((16, 16, -1), (21, 15.6, 22), -12)
    s.egg((14, 14, 10), (16, 12, 15), 8)
    s.egg((-22, 15, 0), (14, 13, 18), -18)
    s.egg((-13, 12.5, 7), (13.6, 10.5, 12), 9, mat=2)
    for z in [7, 14]:
        paw(s.at((-4, 9.1, z), yaw=180), (0, 0, 0), scale=1.5, mat=3)
    s.path((28, 14, -10, (8.5, 9, 10)), (34, 12, 2, (8.6, 9.1, 10)),
           (30, 11, 14, (9.1, 8.5, 10)), (20, 11, 22, (11, 8.5, 9)),
           (7, 11, 26, (12, 8.9, 9)), (-4, 10, 26, (11, 8, 8.8)), blend=1)
    s.path((-7, 10, 26, (10, 7.83, 8.3)), (-16, 9, 25, (9.6, 6, 7.1)),
           (-28, 7.1, 21, (5.5, 3.2, 4)), (-36, 6.1, 16, 1.15), mat=2)
    canine(s.at((-16, 28, 13), tilt=8, yaw=-128, roll=-15, scale=1.37), asleep=True, ears=22, color=True)


def greeting(s):
    """Wolves at the entrance to a den. One forepaw curls round the pup."""
    s.base(0, 0, 57, 25, n=2.4, h=4.7)
    s.egg((9, 23, -5), (28, 16, 14), 3)
    s.egg((24, 17, -4), (16, 14.2, 16), 17)
    s.path((0, 23, -5, (18, 16, 15)), (-12, 38, -4, (12, 17, 13)),
           (-19, 49, 0, (11.4, 13.2, 11.5)), blend=2)
    for d in [-1, 1]:
        s.egg((21, 16, d*8-4), (17.4, 10.7, 8.2), 12)
        paw(s, (8, 7.5, 12*d-4), scale=1.47)
        s.path((-7, 29, d*9-4, (10, 12, 7.9)), (-8, 14, d*10-4, (5, 7, 4.7)),
               (-19, 8, d*13-3, (9, 4, 4.2)), (-30+d*6, 7, d*11-1, 3.2), blend=1.2)
        paw(s, (-31+d*6, 7.1, d*11-1), scale=1.31)
        s.path((-10, 43, -3+d*8, 5.6), (-5, 36, -2+d*12, 4.6), (-3, 32, -2+d*14, .87))
    s.path((31, 18, -7, 6.4), (40, 15, -3, 7.4), (44, 11, 6, 7.2),
           (39, 9.4, 15, 6.64), (27, 8.7, 19, 5.6), (13, 7.4, 19, 3.7), (7, 6, 18, 1.4))
    canine(s.at((-25, 53, 1), tilt=42, yaw=-12, scale=1.25), wolf=True, ears=15)
    # The smaller jaw tips up to meet the adult.
    s.egg((-40, 14, 2), (9, 10, 10))
    s.egg((-39, 20, 2), (7.4, 11, 8.35), -14)
    for d in [-1, 1]:
        s.egg((-42, 10, 2+d*6), (6, 5.7, 4.8))
        s.path((-35, 18, 2+d*4, 3.3), (-33, 7, 2+d*4, 2.2))
        paw(s.at((-32, 6, 2+4*d), yaw=180), (0,0,0), scale=.68)
    canine(s.at((-42, 26, 2), tilt=-46, yaw=-185, scale=.72), wolf=True, ears=25)
    s.path((-44, 12, 1, 3.4), (-49, 9, 4, 4), (-49, 8, 10, 3.6), (-43, 7, 14, 2), (-39, 6, 14, .6))


def playbow(s):
    """Low shoulders, alert ears and a high, loose brush."""
    s.base(0, 0, 53, 21, h=4, n=2.3)
    s.egg((5, 30, 0), (26, 10, 10), 27)
    s.egg((20, 37, 0), (12, 11.25, 11))
    s.egg((-10, 21, 0), (14, 11, 11.4), 24)
    s.egg((-18, 22, 0), (10.6, 9.5, 10), -24)
    for d in [-1, 1]:
        s.path((-10, 20, d*7, (8, 8, 5.2)), (-14, 12, d*8.4, 3.9),
               (-30+d*3, 7, d*9.4, (5, 3, 3.08)), blend=1.2)
        s.path((-25, 8, d*9, 3.2), (-34+d*3, 6, d*9.3, 2.5), mat=3)
        paw(s, (-37+d*3, 6, d*9.3), scale=1.14, mat=3)
        s.egg((19, 33, d*7), (8, 12.2, 6.1), -16)
        s.path((16, 29, d*7.5, 6), (15, 24, d*8, 4.9), (25+d*3, 16, d*8, 3.05))
        s.path((25+d*3, 17, d*8, 3.2), (23+d*3, 7, d*8, 2.6), mat=3)
        paw(s, (21+d*3, 6.5, d*8), scale=1.13, mat=3)
    canine(s.at((-26, 24, 1.7), tilt=6, yaw=-29, roll=-12, scale=1.12), color=True)
    s.path((26, 40, 0, 6.2), (37, 44, -2, 7.54), (46, 51, -3, 8.6),
           (52, 63, -1, 8.2), (51, 74, 2, 6), blend=1.3)
    s.path((52, 68, 1, 7.28), (49, 77, 4, 5.4), (41, 85, 5, 1.1), mat=2)


def runners(s):
    """Two wolves running abreast. Offsetting the strides keeps four pairs of legs legible."""
    s.base(0, 0, 81, 33, n=2.8, h=4)
    for side in [-1, 1]:
        w = s.at((side*10-2, 1, side*13), yaw=side*4, scale=1 if side<0 else .87)
        w.egg((0, 32, 0), (28, 11, 10.3), side*6)
        w.egg((-17, 33-side*2, 0), (15, 14, 12), 13)
        w.egg((20, 34+side*2, 0), (12.7, 11.4, 10))
        w.path((-20, 35, 0, 12), (-30, 41, 0, 11), (-38, 41, 0, 8.7), blend=2)
        canine(w.at((-40, 42, 0), tilt=-3, yaw=-7, scale=1.06), wolf=True, ears=43)
        for d in [-1, 1]:
            f = d*side
            w.egg((-16, 31, 7*d), (8.2, 11, 6.9), -12)
            knee = ((-28, 16, -37, 6) if f>0 else (-11, 19, -2, 11))
            w.path((-17, 32, 7*d, 6.5), (*knee[:2], 7.6*d, 3.8), (*knee[2:], 8*d, 2.9))
            paw(w, (knee[2]-2, knee[3], 8*d), 7 if f>0 else 65)
            hock = (35, 20, 49, 13) if f>0 else (18, 16, 11, 6)
            w.egg((20, 32, d*6), (10, 11.2, 6.3), f*34)
            w.path((20, 32, d*6, 6.4), (17+f*6, 22, d*7, 4.7),
                   (*hock[:2], d*7.4, 3.28), (*hock[2:], d*7.9, 2.7))
            paw(w, (hock[2]+f*2, hock[3]-.5, d*7.9), 155 if f>0 else 7)
        w.path((26, 36, 0, 6.4), (40, 35+side*4, 1, 6.95),
               (51, 31+side*7, 4, 6.31), (63, 29+side*9, 5, 3.74), (69, 32+side*9, 6, 1.1))
