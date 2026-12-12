"""Monuments with a sunken path and a ring of animal-topped columns."""
from .catalogue import register
from .altars import table,pier
from .motifs import *
from .spirit import guardian,blossom,firebird,hare,bear,wingstag

def court(s,k,icon,broken,layout):
    for j in range(5):
        s.slab((0,j*3+1.54,-3*j),(84-j*4,1.62,77-j*5),2.64 if layout==0 else 6)
    top=s.at((0,14,0))
    # A dais lifts the spirit above the table, leaving the forecourt open.
    top.slab((0,3,-33),(44,4.5,29),3.67)
    top.slab((0,10,-33),(40,4,25),3.67)
    top.slab((0,15,-33),(37,3,24),3.67)
    b=top.at((0,17,-34))
    icon(b)
    table(top.at((0,0,22),scale=.69),k,4 if broken else 0,False)
    for d in sides:
        for j,(x,z,h) in enumerate([(46,-48,86),(57,-9,63),(45,27,39)]):
            angle=0 if layout==1 else d*(j-1)*18
            if layout==0 and j==0:x=36
            if broken and (d==1 and j!=1 or d==-1 and j==1):
                h=(21,27,14)[j]
            t=top.at((x*d,0,z),yaw=angle,scale=.88)
            pier(t,h,k,5 if broken else 0,d)
            if h>=63:
                t.egg((0,h+9,0),(9,4,9))
                if layout or j:
                    head(t.at((0,h+17,0),scale=.81),k)
            elif h==39:
                t.slab((0,40,0),(11,3,11),4)
                t.egg((0,44,0),(12,5,12))
                t.cut((0,49,0),(9,6,9))
            else:
                debris=top.at((d*(x-12),6,z+4),yaw=d*25,tilt=90)
                debris.slab((0,0,0),(7,12,7),3)
                for i in range(4):
                    top.egg((d*(x-14+i*4),3,z+8+i*2),(5,i+4,6),i*34,n=3.64)
        for j in range(3):
            top.slab((d*(32+j*7),3,4+5*j),(4,4,26-4*j),4)
    if layout==0:
        arc(top,(0,79,-48),36,76 if broken else 0,180,5.6)
        if broken:
            # A truncated arch can only cantilever a little beyond one abutment.
            top.cut((29,94,-48),(39,41,14),tilt=-8,n=4)
        else:
            star(top,(0,115,-43),1.74)
            arc(top,(0,79,-42),36,0,180,2.27)
    if broken:
        for j in range(5):
            s.cut(((-1)**j*(14+j*11),6,68-3*j),(9,6,9),-j*22,n=3)
        for j in range(2):
            t=top.at((-23+j*46,0,29))
            for i in range(6):
                leaf(t.at((0,0,0),yaw=60*i,roll=15+i*7),22,5,3,False)
            flower(t.at((0,6,4),scale=.68),6,False)
def temple(k,icon,broken,layout,n):
    s=Clay()
    court(s,k,icon,broken,layout)
    return s.fire(n)
for i,(tag,title,k,icon) in enumerate([
    ('briar','Briar Moon','Wolf',lambda s:guardian(s.at((0,0,0),scale=1.21))),
    ('denning','The Sleeping Orchard','Fox',lambda s:blossom(s.at((0,0,0),scale=.82))),
    ('warren','Hall of the Jackalope','Hare',lambda s:hare(s.at((0,0,0),yaw=-25))),
    ('rebirth','Ash and Feather','Raven',lambda s:firebird(s.at((0,0,0),scale=.64))),
    ('whisper','Whispering Pines','Bear',lambda s:bear(s.at((0,0,0),yaw=-32,scale=.78))),
    ('monsoon','Rain Caller','Dragon',lambda s:guardian(s,'Dragon','lotus')),
    ('summer','Crown of Summer','Stag',lambda s:wingstag(s.at((0,0,0),yaw=-43,scale=.76),'elder')),
    ('vesper','Vesper Star','Kitsune',lambda s:guardian(s,'Kitsune','halo'))]):
    for state in (0,1):
        register('hollows','Open Air Temples',tag+str(state),title+(' - Ruins' if state else ' - Temple'),
            lambda t,n,k=k,f=icon,b=state,j=i:temple(k,f,b,j%2,n),-21,22,(0,0,128,288))
