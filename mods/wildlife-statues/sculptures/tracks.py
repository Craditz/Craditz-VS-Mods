"""Block-aligned matching trail pavers, round floor seals and wall reliefs."""
import numpy as np
from .catalogue import register
from .clay import connect
from .motifs import *

def path_tile(kind,style,n):
    u=(np.arange(n)+.5)/n
    x,z=np.ix_(u-.5,u-.5)
    mark=np.zeros((n,n),bool)
    def step(cx,cz,a,size):
        dx,dz=(x-cx)/size,(z-cz)/size
        X,Y=dx*cos(a)+dz*sin(a),dx*sin(a)-dz*cos(a)
        def oval(i,j,w,h,theta=0):
            q=cos(theta)*(X-i)+sin(theta)*(Y-j)
            p=sin(theta)*(X-i)-cos(theta)*(Y-j)
            mark[:] |= (q/w)**2+(p/h)**2<=1
        if kind=='Stag':
            for d in sides:
                oval(.35*d,0,.255,.72,d*.245)
                oval(.54*d,-.79,.115,.145)
        elif kind=='Raven':
            for i in sides:oval(.32*i,.18,.114,.62,i*.74)
            oval(0,.25,.121,.696)
            oval(-.11,-.5,.12,.44,-.3)
        elif kind=='Hare':
            for d in sides:oval(.4*d,.25,.21,.57,d*.11)
            oval(-.14,-.59,.18,.23)
            oval(.23,-.81,.158,.2)
        else:
            bear=kind=='Bear'
            oval(0,-.43,.59 if bear else .472,.289)
            oval(0,-.25,.285,.31)
            for d in sides: oval(d*.299,-.53,.226,.224)
            for i in (range(-2,3) if bear else (-1.5,-.5,.5,1.5)):
                q=i*(.346 if bear else .401)
                r=.56-i*i*(.065 if bear else .131)
                oval(q,r,.139 if bear else .165,.19 if kind=='Lynx' else .223,i*.17)
                if kind!='Lynx' and n>=64:
                    oval(q*.93,r+.316,.062,.084)
    if style in ('Seal','Sunken'):
        step(0,0,0,.35 if kind in ('Stag','Hare','Bear') else .392)
    elif style in ('Left','Right'):
        d=1 if style=='Right' else -1
        for j in range(3):
            a=(j+.5)*pi/6
            r=.5+(-1)**j*.082*d
            step(d*(.5-r*cos(a)),.5-r*sin(a),a*d,.095)
    elif style=='Crossing':
        for i in sides:
            step(i*.108,i*.327,0,.146)
            step(i*.327,-i*.108,pi/2,.146)
    else:
        for i in range(3 if style=='Meander' else 2):
            step((-1)**i*(.124 if style=='Meander' else .138),
                 (.335-i*.335 if style=='Meander' else .247-i*.494),
                 (-1)**i*.39 if style=='Meander' else .08*(-1)**i,
                 .15 if style=='Meander' else .202)
    # All pavers in one tier have equal edge height, even at turns and crossings.
    h=4 if n==32 else 6 if n==64 else 8
    carved=np.full(mark.shape,h)
    carved[mark]+= (h//2 if style=='Seal' else -(h//2))
    if style in ('Seal','Sunken'):
        r=x*x+z*z
        carved[r>.25]=0
        carved[(r<.239)&(r>.197)]+=2
    return connect((np.arange(h+5)[None,:,None]<carved[:,None,:]).astype('uint8'))

def roundel(kind,garland,t,n):
    s=Clay()
    b=s.at((0,0,0),roll=90)
    b.slab((0,0,0),(36,2.66,36),2)
    arc(s,(0,0,2),34,0,360,2.4,steps=54)
    arc(s,(0,0,2),30.7,0,360,1.14,steps=50)
    if garland:
        for d in sides:
            for j in range(8):
                a=d*(32+j*17)
                leaf(s.at((0,0,0),tilt=a).at((0,21,3),tilt=-d*49,scale=.7),cuts=t>1)
        flower(s.at((0,-25,3),scale=.54),6,False)
        star(s,(0,25,3),.9)
    else:
        for i in range(16):
            a=2*pi*i/16
            s.egg((26*cos(a),26*sin(a),2),(2.61,1.26,1.92),360*i/16)
    mask(s.at((0,-1,2.6),scale=1.31 if kind=='Hare' else 1.65),kind)
    return s.fire(n)

def passage(kind,t,n):
    s=Clay()
    s.at((0,0,0),roll=90).slab((0,0,0),(66,3,24),9)
    for d in sides:
        s.path((-58,21*d,3,1.48),(58,21*d,3,1.48))
    for i in range(5):
        p=s.at(((i-2)*24,(-1)**i*6,3),tilt=-90+(-1)**i*16,scale=.9)
        printmark(p,kind)
    return s.fire(n)

for kind in ('Wolf','Lynx','Bear','Stag','Hare','Raven'):
    for style in ('Straight','Left','Right','Crossing','Meander','Seal','Sunken'):
        register('tracks','Tracks and Trails',kind.lower()+'step'+style.lower(),kind+' Tracks - '+style,
            lambda t,n,k=kind,v=style:path_tile(k,v,n),-9,60,(32 if style in ('Seal','Sunken','Straight') else 0,64,96,0))
    register('tracks','Tracks and Trails',kind.lower()+'frieze',kind+' Trail Frieze',
        lambda t,n,k=kind:passage(k,t,n),-6,9,(0,64,128,192))
for kind in kinds:
    for variant in (0,1):
        register('tracks','Tracks and Trails',kind.lower()+'seal'+str(variant),kind+(' in Laurel' if variant else ' Sun Seal'),
                 lambda t,n,k=kind,v=variant:roundel(k,v,t,n),-11,13,(32 if not variant else 0,64,112,160))
