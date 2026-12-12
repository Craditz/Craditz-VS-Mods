"""Spirits of wood, sky and river, with a few less extraordinary neighbours."""
from .catalogue import register
from .motifs import *
from .den import paw,ember
from .aviary import spread
from .highland import deer,legs,cloven
from .wood import flight
from .tide import wave,raft

def antlers(s,thin=False):
    for d in sides:
        b=s.at((d*5,5,0),mirror=d<0)
        r=1.97 if thin else 2.54
        b.path((0,0,0,2.63),(6*d,8,1,r),(16*d,14,0,r),(20*d,21,-3,r),(19*d,31,-5,.92))
        b.path((6*d,8,1,r),(8*d,15,4,r),(7*d,22,6,.85))
        b.path((15*d,13,0,r),(14*d,24,2,1.21))
        b.path((19*d,20,-2,r),(26*d,26,-3,1.13))

def wings(s,size=1):
    b=s.at((0,-55*size,0),scale=size)
    for d in sides:spread(b,d)

def hare(s,horns=True,wing=False):
    s.base(0,0,28,20,h=4)
    s.egg((3,19,0),(16,19,14),14)
    s.egg((-6,30,0),(11,16,10),-14)
    s.egg((20,16,0),7)
    for d in sides:
        s.egg((6,14,d*9),(12,11,7),-14)
        s.egg((-3,6,12*d),(13,3.31,4.68))
        s.path((-9,28,7*d,5.11),(-14,18,7*d,3.11),(-14,7,d*6,2.96))
        paw(s,(-16,6,d*6))
    h=s.at((-11,43,0),yaw=-43)
    rabbit(h,-22)
    if horns:antlers(h.at((0,0,0),yaw=-90),True)
    if wing:wings(s.at((0,27,-1),yaw=82),.48)
def bound(s):
    flight(s)
    antlers(s.at((-34,44,0),yaw=-106,scale=.83))
def wingstag(s,style):
    s.base(0,0,43,21,h=4.2)
    if style=='kirin':
        s.egg((0,44,0),(26,12,12))
        s.egg((-16,46,0),(13,14,14))
        legs(s,1,lift=True)
        s.path((-16,45,0,13),(-23,63,0,10),(-25,77,0,8))
        dragon_head(s.at((-26,78,0),yaw=-29,scale=.84))
        for j in range(10):
            s.egg((-12+j*3.81,55,0),(3.75,7.7-j*.32,3),-39)
        s.path((20,46,0,6),(36,48,0,5),(44,63,0,5),(42,76,0,4),(34,84,0,1.51))
        for i in range(6):
            s.egg((42,60+i*3,0),(7.2,2.4,3),18+i*6)
    else:
        deer(s,stag='mini' if style!='doe' else False)
        if style=='peryton':wings(s.at((-6,51,0),yaw=77),.78)
        if style=='elder':
            for d in sides:
                for i in range(4):
                    t=s.at((-31,79,0),tilt=-3,yaw=-57,roll=4)
                    leaf(t.at((6+i*4,20+i*6,d*(15+i*4)),tilt=d*39,roll=d*28,scale=.86),cuts=False)
            for i in range(5):
                flower(s.at((i*12-24,5,13),scale=.6),6,False)
            weave(s.at((-21,46,0),tilt=16),9,28,1.26)
def guardian(s,kind='Wolf',mode='vine'):
    s.base(0,0,32,25,h=4.5,n=2.38)
    b=s.at((0,6,0),yaw=-13)
    image(b,kind)
    if mode=='vine':
        weave(b.at((0,1,0)),13.35,28,1.31,.7,1.14)
        for d in sides:
            flower(b.at((d*11,21,6),yaw=-d*25,scale=.61),6,False)
            s.path((0,7,-16,5.63),(d*22,14,-13,4.56),(d*26,37,-13,3.24),(d*16,58,-12,2.12))
            leaf(s.at((d*24,32,-12),tilt=-d*42),18,5)
            leaf(s.at((d*21,49,-12),tilt=d*53),15,5)
        arc(s,(0,39,-14),24,12,246,lambda u:1.36+2.57*sin(pi*u))
    if mode=='halo':
        arc(s,(0,38,-16),28,0,360,3.6)
        for i in range(14):
            a=2*pi*i/14
            s.egg((30*cos(a),38+30*sin(a),-16),(6.51 if i%2 else 10.51,2.8,3.6),i*360/14)
    if mode=='horn':antlers(b.at((0,33,4)))
    if mode=='wings':wings(b.at((0,22,-3)),.61)
    if mode=='lotus':
        for i in range(12):
            t=s.at((0,3,0),yaw=i*30)
            t.path((0,3,6,5),(0,3,22,(6.16,4,11)),(0,10,29,2.16))
def blossom(s):
    ember(s)
    s.path((31,4,-14,7),(35,28,-19,6.12),(27,48,-21,5.5),(4,60,-20,4),(-27,62,-12,3.6),(-45,55,-4,1.5))
    for j in range(7):
        x=-36+j*10
        y=61-abs(x+10)*.26
        s.path((26,46,-21,4),(x,y,-13,3.11),(x-6,y+7,1,2.33))
        flower(s.at((x-6,y+7,1),scale=.84,roll=(j%3-1)*23,tilt=j*39),5)
        leaf(s.at((x,y,-13),tilt=(-1)**j*35))
        if j%2:
            s.path((x,y,-13,2.7),(x-3,y-12,-8,1.82))
            flower(s.at((x-3,y-12,-8),scale=.53),5,False)
def bear(s):
    s.base(0,0,47,23,h=4)
    s.egg((0,30,0),(32,18,17))
    s.egg((-16,32,0),(18,21,17))
    for d in sides:
        for x in (-18,18):
            s.path((x,29,d*9,10),(x+d*3,11,d*10,6))
            paw(s,(x-2+d*3,7,d*10),scale=1.67)
    head(s.at((-34,31,0),yaw=-64,scale=1.34),'Bear')
    for i,(x,h) in enumerate(((-15,28),(0,46),(15,26))):
        t=s.at((x,40,0),tilt=i*6-6)
        t.path((0,0,0,4),(0,h,0,1.87))
        for j in range(4):
            r=12-j*2.5
            t.path((0,h*.42+j*h*.16,0,(r,3,r)),(0,h*.7+j*h*.16,0,1.42))
    for j in range(4):
        t=s.at((-17+j*10,37,11))
        t.egg((0,6,0),(6,3.58,8))
        t.path((0,0,0,2.24),(0,5,0,2.24))
def firebird(s):
    s.base(0,0,39,24,h=4)
    for d in sides:
        for i in range(4):
            x=d*(4+6*i)
            s.path((x,5,-2,6.8),(x*1.21,20-i*2,-5,5),(x*.48,30+i*3,0,3.12),(x*.52,42+i,4,1.6))
    s.egg((0,42,0),(12,23,11),roll=27)
    wings(s.at((0,50,0)),.82)
    s.path((0,50,3,10),(-4,68,1,8),(-16,78,3,7))
    head(s.at((-17,78,3),yaw=41,scale=.97),'Raven')
    for i in range(4):
        s.path((-12,83,0,4),(3,90-3*i,0,3),(17+i,102-6*i,0,1.26))
def hearth(s):
    s.base(0,0,38,24,h=5)
    for d in sides:
        b=s.at((d*15,6,0),yaw=d*29,scale=.9 if d<0 else .76)
        image(b,'Fox')
    image(s.at((0,6,13),scale=.48),'Fox')
def kit(s):
    s.base(0,0,25,22,h=4)
    s.egg((0,10,0),(18,9,15))
    for d in sides:
        s.egg((9*d,6,9),(6,3.46,9))
        s.egg((12*d,22,4),(4.36,6.52,5),tilt=-d*12)
    head(s.at((0,17,5),roll=13,tilt=-9),'Fox')
    s.path((-12,9,-5,5),(-15,19,-11,6),(-4,29,-13,6),(9,29,-13,3),(16,23,-13,1.4))
def tidal(s):
    raft(s)
    for d in sides:
        wave(s,(d*21,6,-9),.86,yaw=12*d)
        flower(s.at((d*24,4,9),roll=-64,scale=.87),7,False)

def register_pose(slug,title,fn,az=-21,el=14,spans=(0,64,120,208)):
    def fire(t,n):
        s=Clay()
        fn(s)
        return s.fire(n)
    register('spirit','Keepers of the Grove',slug,title,fire,az,el,spans)

register_pose('jack','Jackalope',hare,-38,12)
register_pose('jackleap','Jackalope in Flight',bound,-31,14)
register_pose('wolper','Wolpertinger',lambda s:hare(s,True,True),-47,14,(0,0,120,208))
register_pose('bun','Listening Rabbit',lambda s:hare(s,False),-22,14,(32,64,112,176))
register_pose('peryton','Peryton',lambda s:wingstag(s,'peryton'),-34,13,(0,0,128,240))
register_pose('kirin','Kirin of the East',lambda s:wingstag(s,'kirin'),-23,13)
register_pose('elder','Elder Stag',lambda s:wingstag(s,'elder'),-25,11,(0,0,128,240))
register_pose('verdant','Verdant Wolf',guardian,-21)
register_pose('mossback','Mossback Bear',bear,-33,12)
register_pose('blossom','Blossom Fox',blossom,11,21)
register_pose('suntail','Phoenix Rising',firebird,-12,9,(0,0,128,240))
register_pose('hearth','Three at the Den',hearth,-11,19)
register_pose('kit','Fox Kit at Rest',kit,13,26,(32,64,96,160))
register_pose('tidekeeper','Keeper of the River',tidal,28,29)
for slug,title,kind,mode in [
    ('sunwolf','Sun Wolf','Wolf','halo'),('nightbird','Raven of the Eclipse','Raven','halo'),
    ('suncub','Child of Summer','Bear','halo'),('solstice','Solstice Fox','Fox','halo'),
    ('antlerwolf','Wolf of the Hunt','Wolf','horn'),('hornfox','Briar Fox','Fox','horn'),
    ('skyfox','Sky Fox','Fox','wings'),('skywolf','Wind Runner','Wolf','wings'),
    ('fey','Sylvan Fox','Fox','vine'),('greenlord','Lord of the Thicket','Stag','vine'),
    ('pondhare','Lotus Hare','Hare','lotus'),('pondfox','Kitsune in the Reeds','Kitsune','lotus'),
    ('pondwyrm','Keeper of the Spring','Dragon','lotus'),('thorn','Thorn Dragon','Dragon','vine')]:
    register_pose(slug,title,lambda s,k=kind,m=mode:guardian(s,k,m),-15,16)
