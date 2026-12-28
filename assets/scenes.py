"""Rebuild the original Sight preview artwork with Python 3 and Inkscape."""
import math
import random
import subprocess
import tempfile
from pathlib import Path

base = Path(__file__).resolve().parent
def path(d, c, a=1):
    parts.append(f'<path fill="{c}" opacity="{a}" d="{d}"/>')
def poly(pts,c,a=1):
    path('M'+' '.join('%.1f,%.1f'%p for p in pts)+'Z',c,a)
def rect(x,y,w,h,c,a=1):
    parts.append(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{c}" opacity="{a}"/>')
def dot(x,y,r,c,a=1):
    parts.append(f'<circle cx="{x}" cy="{y}" r="{r}" fill="{c}" opacity="{a}"/>')
def line(d,c,w=1,a=1):
    parts.append(f'<path stroke="{c}" fill="none" stroke-width="{w}" opacity="{a}" d="{d}"/>')
def grad(i,colors,radial=False):
    tag='radialGradient' if radial else 'linearGradient'
    attr='' if radial else 'x2="0" y2="1"'
    parts.append(f'<{tag} id="{i}" {attr}>')
    for stop,col,opacity in colors:
        parts.append(f'<stop offset="{stop}" stop-color="{col}" stop-opacity="{opacity}"/>')
    parts.append(f'</{tag}>')
    return 'url(#'+i+')'

def jag(a,b,amount=.08):
    x,y=a
    u,v=b
    dist=math.hypot(x-u,y-v)
    if dist<3:return [a]
    mid=((x+u)/2+rng.uniform(-1,1)*amount*dist,(y+v)/2+rng.uniform(-1,1)*amount*dist)
    return jag(a,mid,amount)+jag(mid,b,amount)
def ridge(points,c,amount=.08,bottom=500):
    chain=[]
    for a,b in zip(points,points[1:]):chain.extend(jag(a,b,amount))
    chain.append(points[-1])
    poly(chain+[(points[-1][0],bottom),(points[0][0],bottom)],c)
    return chain

def tree(x,y,h,c):
    t=y-h
    w=h*rng.uniform(.105,.19)
    pts=[(x,t)]
    sides=[[],[]]
    steps=12 if h>45 else 7 if h>15 else 4
    for i in range(steps):
        z=(i+1)/steps
        for j,s in enumerate([-1,1]):
            dx=s*w*(.06+z)*rng.uniform(.63,1.1)
            dy=t+(.08+z*.84)*h+rng.uniform(-.6,.6)*h/steps
            sides[j].append((x+dx,dy))
            if h>30:
                for k in range(1,5):
                    sides[j].append((x+dx*(1-k*.145),dy+h*rng.uniform(-.09,.02)))
            sides[j].append((x+dx*.37,dy-.8*h/steps))
    poly(pts+sides[0]+[(x+.013*h,y-h*.22),(x+.014*h,y),(x-.014*h,y),(x-.011*h,y-h*.22)]+sides[1][::-1],c)

def forest(points,c,h=20,sp=2):
    ridge(points,c,.034)
    for (x,y),(u,v) in zip(points,points[1:]):
        for i in range(x,u,sp):
            j=i+rng.random()*sp
            tree(j,y+(v-y)*(j-x)/(u-x)+h*.2,h*rng.uniform(.4,1.4),c)

def clouds():
    for x,y,size in [(75,82,185),(416,114,140),(44,143,160),(210,110,68),(350,173,141),(161,154,60),(380,72,56)]:
        for i in range(12):
            l=rng.uniform(.18,.83)*size
            cx=x+rng.uniform(-.5,.5)*size
            cy=y+rng.uniform(-.09,.09)*size
            h=rng.uniform(.8,3.5)
            poly([(cx-l*.49,cy+l*.07),(cx-l*.2,cy-h+l*.03),(cx+l*.14,cy-h*1.1-l*.02),(cx+l*.51,cy-l*.07),(cx+l*.07,cy+h*.22)],'#ffe49e',rng.uniform(.045,.26))
def tower():
    c='#242037'
    for x,d in [(67,-1),(99,1)]:
        line(f'M{x},219 l{d*6},91',c,3.3)
    for i in range(3):
        y=227+i*21
        line(f'M{67-i*1.4},{y} l{33+i*2.8},21 M{99+i*1.4},{y} l{-33-i*2.8},21',c,1.8)
        line(f'M{65-i*1.4},{y+21} h{37+i*2.8}',c,1.8)
    rect(58,222,51,5,c)
    rect(65,203,36,18,c)
    rect(68,206,31,9,'#ef8360')
    rect(90,206,9,9,'#ffcf7e')
    for i in range(5):rect(69+i*7,206,1.2,11,c)
    poly([(60,204),(73,197),(96,197),(106,204)],c)
    poly([(79,197),(96,197),(106,204),(102,204)],'#bb5851')
    line('M58,222 v-7 h51 v7 M57,220 h53',c,1.2)
    for i in range(8):rect(59+i*7,215,1,8,c)
    line('M75,198 v-26 M70,181 h10 M71,185 h8 M76,184 l6,14 M93,198 v-13',c,1.2)
    dot(75,172,1.4,'#ffce77')
    line('M-10,205 Q32,239 74,190 M-10,211 Q31,248 74,192',c,.85)
    line('M98,222 L69,243 H59 M69,243 L99,265 H109 M99,265 L68,288',c,2)
    line('M98,217 L68,238 M69,238 L99,260 M99,260 L68,283',c,.8)
    for i in range(10):rect(97-i*3,222+i*2.1,4.5,1.3,c)

def sun():
    sky=grad('sky',[(0,'#554675',1),(.25,'#e7786e',1),(.42,'#ffac67',1),(.6,'#ffd38d',1),(1,'#fee2ae',1)])
    rect(0,0,440,470,sky)
    glow=grad('glow',[(0,'#ffed97',.93),(.48,'#ffb660',.45),(1,'#ff9d43',0)],True)
    dot(291,151,167,glow)
    dot(291,151,37,'#fff2be')
    clouds()
    for x,y,s in [(126,124,5),(144,118,4),(169,129,3),(182,111,3.6),(134,139,2.2)]:
        line(f'M{x-s},{y-2} q{s*.6},-.3 {s},2 q{s*.2},-2 {s},-3','#4b2c45',.95)
    ridge([(-8,185),(46,157),(82,186),(129,164),(190,199),(215,186),(257,206),(316,191),(358,154),(393,166),(450,119)],'#e9825f')
    ridge([(-10,133),(56,187),(87,177),(147,218),(197,201),(235,227),(280,210),(309,196),(329,198),(385,146),(408,160),(441,130)],'#c95b54')
    poly(jag((241,222),(318,199))+jag((318,199),(346,182))+jag((346,182),(381,151))+jag((381,151),(359,184))+jag((359,184),(241,222)), '#ffaa67',.7)
    ridge([(-5,160),(57,201),(102,188),(142,217),(167,213),(242,251),(290,225),(344,210),(388,170),(412,184),(449,161)],'#99465a')
    poly(jag((101,189),(151,221))+jag((151,221),(174,218))+jag((174,218),(222,252))+jag((222,252),(167,229))+jag((167,229),(101,189)), '#f1815c',.72)
    ridge([(-5,204),(140,258),(192,243),(213,259),(245,244),(275,246),(314,220),(344,224),(402,195),(460,173)],'#813e56')
    mist=grad('mist',[(0,'#ffb36f',0),(.51,'#ff966a',.57),(1,'#ffb564',.91)])
    rect(0,196,440,144,mist)
    forest([(-4,203),(44,224),(89,221),(132,238),(186,264),(261,279),(316,306)],'#75374f',9,1)
    forest([(-5,323),(190,300),(255,275),(318,268),(365,240),(405,238),(445,207)],'#59324c',12,1)
    haze=grad('haze',[(0,'#ff9473',0),(.7,'#ffb071',.48),(1,'#ffbc77',.9)])
    rect(0,236,440,94,haze)
    river=grad('river',[(0,'#f6a570',1),(.23,'#ffcb7a',1),(.78,'#c05e61',1),(1,'#342640',1)])
    rect(0,297,440,174,river)
    for i in range(180):
        x=rng.uniform(0,440); y=rng.uniform(300,422)
        rect(x,y,rng.uniform(2,34),rng.uniform(.25,1.35),'#ffea9b',rng.uniform(.14,.57))
    forest([(-6,242),(60,245),(105,256),(157,288),(201,295),(266,300),(284,303)],'#563049',13,1)
    forest([(-5,340),(165,324),(192,314),(245,312),(305,294),(361,279),(447,238)],'#442841',16,1)
    path('M0 290 L228 302 Q252 306 174 307 Q155 308 184 311 L139 324 H0Z','#563049')
    path('M440 313 L237 314 Q115 325 223 327 L304 333 L440 330Z','#442841')
    tower()
    forest([(-6,270),(28,278),(85,289),(121,301),(163,329),(239,337),(274,343)],'#242037',14,1)
    forest([(-5,400),(117,379),(202,357),(256,350),(337,325),(381,300),(450,277)],'#241e36',32,2)
    for x,y,h in [(15,294,106),(34,309,78),(48,310,48),(119,322,56),(129,317,28),(143,330,38),(396,303,75),(421,289,106)]:
        tree(x,y,h,'#242037')
    forest([(-5,329),(70,362),(116,388),(181,408),(283,410),(343,376),(444,335)],'#121524',41,3)
    for x,y,h in [(31,394,102),(5,363,124),(80,411,77),(105,422,100),(356,417,126),(389,404,100),(428,398,190),(327,413,77)]:
        tree(x,y,h,'#121524')
def night():
    sky=grad('sky',[(0,'#090f32',1),(.32,'#1c3979',1),(.62,'#7ee4ec',1),(.8,'#17375e',1)])
    rect(0,0,440,470,sky)
    glow=grad('glow',[(0,'#d4fafa',.75),(.3,'#92bdff',.17),(1,'#8de4ff',0)],True)
    dot(111,126,107,glow)
    for i in range(370):
        dot(rng.uniform(0,440),rng.uniform(0,225),rng.uniform(.16,.92),'#ffffff',rng.uniform(.2,.95))
    path('M120 97 A29 29 0 1 0 140 131 A25 25 0 0 1 120 97','#eeffff')
    for x,y in [(216,116),(69,71),(333,64),(377,137)]:
        line(f'M{x}, {y} l-37,17','#92d3ff',.74,.62)
        dot(x-37,y+17,.88,'white')
    aurora=grad('aurora',[(0,'#5c61ea',0),(.4,'#07dfce',.2),(.7,'#72fbdb',.44),(1,'#1e86d7',0)])
    for i in range(24):
        path(f'M-10 {182+i*.7} Q114 {135+i*.8} 221 {103+i*2} T450 {36+i} V-45 H-5Z',aurora,.103)
    ridge([(-3,151),(100,216),(157,178),(203,203),(240,179),(305,216),(393,146),(450,135)],'#4d89b9')
    ridge([(-4,126),(82,184),(120,213),(177,202),(221,218),(287,167),(330,125),(389,178),(450,142)],'#35598e')
    poly(jag((183,231),(284,164))+jag((284,164),(297,165))+jag((297,165),(331,125))+jag((331,125),(307,173))+jag((307,173),(282,179))+jag((282,179),(183,231)),'#b9e2fb')
    ridge([(178,244),(290,192),(338,159),(360,171),(385,167),(445,124)],'#263e77')
    ridge([(-2,176),(53,204),(90,214),(104,207),(130,219),(156,217),(197,247),(234,231),(311,213),(387,187),(449,174)],'#284873')
    haze=grad('haze',[(0,'#5bccde',0),(.88,'#81d8e4',.77),(1,'#81d8e4',1)])
    rect(0,180,440,132,haze)
    forest([(-3,206),(64,237),(99,238),(144,264),(190,263),(236,273),(281,260),(327,240),(395,231),(445,206)],'#25416a',13,1)
    forest([(-3,234),(60,255),(99,257),(154,280),(229,285),(315,264),(395,244),(444,249)],'#142b50',14,1)
    water=grad('water',[(0,'#8ccfee',1),(.18,'#468ec5',1),(.65,'#112c63',1),(1,'#0a112c',1)])
    rect(0,286,440,184,water)
    for i in range(510):
        x=rng.uniform(0,440); y=rng.uniform(286,432)
        rect(x,y,rng.uniform(1,28),rng.uniform(.3,1.4),'#b5faff',rng.uniform(.15,.7) if abs(x-106)<rng.uniform(1,43) else rng.uniform(.04,.24))
    for i in range(54):
        dot(rng.uniform(56,340),rng.uniform(280,285),rng.uniform(.3,1.12),'#ffc383')
    ridge([(172,302),(237,297),(269,294),(313,294),(433,258),(449,257)],'#112342',.025,302)
    for x in range(197,440,3):
        tree(x,300-(x-209)*.03,rng.uniform(7,23)*(x-189)/120,'#112342')
    forest([(-5,275),(36,304),(92,333),(152,354),(222,379),(263,378),(307,360),(341,333),(378,331),(450,280)],'#0a1833',23,2)
    for x,y,h in [(1,311,170),(37,336,138),(81,354,82),(94,377,112),(115,361,45),(139,381,64),(303,378,69),(343,370,95),(388,350,93),(409,342,170),(443,357,231)]:
        tree(x,y,h,'#0a1833')
    forest([(-2,338),(82,379),(160,413),(274,413),(344,376),(443,328)],'#080f25',28,3)
for drawing in [sun,night]:
    rng=random.Random(237)
    parts=['<svg xmlns="http://www.w3.org/2000/svg" width="440" height="470">']
    drawing()
    parts.append('</svg>')
    with tempfile.TemporaryDirectory() as temp:
        svg=Path(temp)/'art.svg'
        svg.write_text(''.join(parts))
        subprocess.run(['inkscape',str(svg),'-w','1320','-o',str(base/(drawing.__name__+'.png'))],check=True)
