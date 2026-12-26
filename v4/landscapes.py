"""Three original landscape illustrations for Jingyu. Python + Pillow + NumPy."""
import numpy as np
from PIL import Image,ImageDraw,ImageFilter,ImageColor
import random,math,sys
if len(sys.argv)==1:sys.argv.extend(["night","dawn","day"])
from math import sin,cos,pi
W,H=2200,1500
X=np.arange(W,dtype="float32")[None,:]
Y=np.arange(H,dtype="float32")[:,None]
R=random.uniform
def C(c):return ImageColor.getrgb('#'+c) if isinstance(c,str) else tuple(c)
def blend(a,b,t):return tuple(int(max(0,min(255,aa+(bb-aa)*t))) for aa,bb in zip(C(a),C(b)))
def line(points,c,w=1):d.line(points,C(c),int(w),joint='curve')
def poly(pts,c):d.polygon(pts,C(c))
def box(b,c):d.rectangle(b,C(c))
def disc(x,y,r,c,h=None):
 h=r if h==None else h;d.ellipse((x-r,y-h,x+r,y+h),C(c))
def use(i):
 global im,d
 im=i;d=ImageDraw.Draw(im,'RGBA')
def gradient(stops):
 keys=[p[0] for p in stops]; vals=[C(p[1]) for p in stops]
 out=np.stack([np.interp(Y,keys,[p[i] for p in vals]) for i in range(3)],axis=2).astype('uint8')
 use(Image.fromarray(np.repeat(out,W,axis=1)))
def tint(color,mask): im.paste(C(color),(0,0,W,H),Image.fromarray((255*np.clip(mask,0,1)).astype(np.uint8)))
def glow(x,y,r,c,f,aspect=1):tint(c,np.exp(-((X-x)**2+((Y-y)/aspect)**2)/(r*r))*f)
def noise(w,h):
 return np.array(Image.fromarray(np.random.rand(h,w).astype('float32')).resize((W,H),3))
def finish(name,grain=4):
 arr=np.asarray(im,dtype=np.float32)
 n=np.random.randn(H,W).astype('float32')*grain
 for s,t in [(6,8),(70,5),(380,3),(900,3)]:n+=(noise(s,int(s*.68))-.5)*t
 for i in range(3):arr[:,:,i]+=n
 art=Image.fromarray(np.clip(arr,0,255).astype('uint8'))
 art.save(name+'.jpg',quality=94,optimize=True,subsampling=0)
 art.thumbnail((900,640),1);art.save(name+'_check.png')
def curve(points,n=60):
 p=np.array(points);return [tuple(((1-t)**3*p[0]+3*(1-t)**2*t*p[1]+3*t*t*(1-t)*p[2]+t**3*p[3])) for t in np.linspace(0,1,n)]
def ridge(pts,amp=20,spread=180):
 x,y=zip(*pts)
 result=np.interp(np.arange(W),x,y)
 for k,t in [(1,1),(3,.5),(7,.28),(17,.18),(42,.08),(100,.06)]:
  nn=max(2,min(W,int(W*k/spread)))
  result+=np.interp(np.arange(W),np.linspace(0,W,nn),np.random.uniform(-amp*t,amp*t,nn))
 return result
def fillhill(h,c,base=H):poly([(0,base)]+list(enumerate(h))+[(W,base)],c)
def pine(x,y,h,c):
 w=h*R(.11,.21)
 line([(x,y),(x,y-h)],c,max(1,h*.024))
 for sd in [-1,1]:
  for t in np.arange(.02,.98,.035):
   wi=w*(.04+t**.83)*R(.6,1.15)*sd
   top=y-h+h*t*.88
   poly([(x,top-h*.045),(x+wi*.5,top+h*.027),(x+wi,top+h*.087),(x+wi*.48,top+h*.064),(x+wi*.6,top+h*.092),(x,top+h*.07)],c)
   if h>135:
    for j in range(4):
     u=R(.28,1);p=x+wi*u;q=top+h*(u*.11-.024)
     line([(p,q),(p+wi*.18,q+h*R(.01,.052))],c,h*.008)
def forest(h,c,size,a=0,b=W):
 x=a
 while x<b:
  i=int(max(0,min(W-1,x)));z=R(.35,1.3)*size
  pine(x,h[i]+z*.06,z,c)
  x+=R(.08,.22)*size
def water(y0,y1,base,low,sun,beam,light):
 # Break the inverted silhouette into horizontal brush strokes.
 reflection=im.crop((0,2*y0-y1,W,y0)).transpose(Image.Transpose.FLIP_TOP_BOTTOM)
 arr=np.asarray(reflection)
 for y in range(y0,y1):
  t=(y-y0)/(y1-y0)
  row=np.roll(arr[y-y0],int(R(-1,1)*(3+t*45)),axis=0)
  r=(row*.36+np.asarray(blend(base,low,t))*.64)
  im.paste(Image.fromarray(np.uint8(r)[None,:,:]),(0,y))
 for _ in range(5000):
  x=R(0,W);y=R(y0,y1);t=(y-y0)/(y1-y0)
  w=R(5,60)*(t+.35);col=blend(base,low,R(-.2,1.3))
  disc(x,y,w,col+(int(R(35,145)),),R(.5,2)*(t+.5))
 for _ in range(950):
  y=R(y0,y1);t=(y-y0)/(y1-y0)
  x=random.gauss(sun,beam*(.45+t*.8));w=R(3,60)*(t+.26)
  disc(x,y,w,C(light)+(int(R(10,178)*(1-t*.8)),),R(.5,2.7)*(t+.55))
def bird(x,y,s,c):
 for side in [-1,1]:
  poly(curve([(x,y),(x+side*s*.44,y-s*.56),(x+side*s*.75,y-s*.33),(x+side*s,y-s*.25)])+[(x+s*.52*side,y-s*.23),(x,y+s*.1)],c)
def night():
 gradient([(0,'091936'),(380,'103659'),(725,'21718a'),(910,'70bdb7'),(H,'315478')])
 glow(1590,614,720,'42dfd5',.28)
 # Atmospheric streamers and star dust
 cloud=noise(8,5)*.56+noise(36,20)*.29+noise(128,78)*.15
 mask=np.exp(-((Y-1510+X*.75)/170)**2)
 tint('b0d5f3',cloud*mask*.22)
 for i in range(2550):
  x=R(0,W);y=R(0,865)
  a=int(R(20,225)*(1-(y/920)**1.4))
  disc(x,y,R(.2,1.7),random.choice([(255,254,226,a),(164,242,255,a)]))
 for i in range(44):
  x=R(100,W);y=R(30,645);r=R(1.2,3.5)
  for j in range(14,0,-1):disc(x,y,j*r*.56,(155,222,255,6))
  disc(x,y,r,'fcffe8');line([(x-r*3,y),(x+r*3,y)],(255,255,255,110),1)
  line([(x,y-r*3),(x,y+r*3)],(255,255,255,145),1)
 for x,y,s in [(1250,360,185),(1830,140,88)]:
  for i in range(125):
   a=i/125
   line([(x+s*a,y-s*a*.6),(x+s*a+2,y-s*a*.6-1)],(194,248,255,int(220*(1-a)**2)),2)
  disc(x,y,3,'f6ffff')
 for r,f in [(380,.19),(195,.26),(118,.57)]:glow(1602,387,r,'fffbc3',f)
 disc(1602,387,90,'fffbd4')
 for y in range(825,420,-1):
  a=(825-y)/405
  if random.random()<.33:
   x=R(520,2200);disc(x,y,R(15,198),(119,218,222,int(R(5,28)*(1-a))),R(.4,5))
 h=ridge([(0,500),(310,636),(542,472),(835,699),(970,593),(1170,711),(1380,571),(1580,745),(1720,670),(1900,535),(2030,647),(2200,513)],34,165)
 fillhill(h,'317388')
 for i in range(0,W-60,5):
  if h[i+42]<h[i]:
   poly([(i,h[i]),(i+3,h[i+3]),(i-R(5,100),h[i]+R(50,298))],(17,67,98,52))
 for i in range(0,W-30,3):
  if h[i+24]>h[i]:
   poly([(i,h[i]),(i+7,h[i+7]),(i+R(12,80),h[i]+R(42,195))],(112,199,196,48))
 glow(1520,848,450,'a8dad8',.47,aspect=.32)
 h=ridge([(0,595),(435,710),(800,871),(1130,807),(1340,879),(1710,775),(2120,614),(2200,638)],22)
 fillhill(h,'17546c');forest(h,'17546c',20)
 glow(1350,963,850,'59ced6',.47,.18)
 h=ridge([(0,698),(480,834),(900,940),(1330,962),(1600,931),(2200,703)],12)
 fillhill(h,'0c3d53');forest(h,'0c3d53',40)
 water(971,1500,'39768a','0d2946',1604,95,'ffe7ae')
 h=ridge([(0,915),(350,935),(530,995),(710,1011),(1160,1024),(1400,971),(1700,950),(2200,796)],9)
 # Cabin headland, with distant pines.
 poly([(1134,1025)]+list(enumerate(h[1134:],1134))+[(2200,1225),(1990,1124),(1740,1083),(1600,1039)],'0a293c')
 forest(h,'0a293c',86,1260,W)
 for x,z in [(1310,146),(1375,207),(1450,130),(1860,290),(1930,245),(2040,420),(2150,540)]:pine(x,h[x]+15,z,'082639')
 # Roof and lit timber cladding
 box((1484,907,1732,988),'3c2a2d')
 poly([(1476,910),(1549,827),(1622,910)],'603634')
 box((1608,904,1732,986),'1e212c')
 for y in range(917,988,9):line([(1484,y),(1608,y)],(208,112,61,100),2)
 box((1677,797,1695,858),'192432')
 poly([(1548,825),(1680,825),(1751,914),(1612,914)],'101d31')
 line([(1470,913),(1548,825),(1621,914)],'0c1828',14)
 line([(1469,909),(1548,819),(1683,819),(1756,910)],'66979d',5)
 for x,y,ww,hh in [(1511,951,15,19),(1581,951,15,19),(1549,886,11,12),(1645,947,12,16),(1698,947,12,16)]:
  box((x-ww-4,y-hh-4,x+ww+4,y+hh+4),'150f19')
  box((x-ww,y-hh,x+ww,y+hh),'ffda71')
  line([(x,y-hh),(x,y+hh)],'583325',3);line([(x-ww,y),(x+ww,y)],'583325',3)
 glow(1555,942,123,'ff8a27',.24);glow(1555,959,80,'f8ad43',.25)
 for j in range(54):
  y=R(1043,1170);disc(random.gauss(1580,53),y,R(2,36),(255,176,74,int(130*(1170-y)/127)),R(1,3))
 for j in range(80):
  t=j/80;disc(1686+62*t+19*sin(5*t),796-t*152,4+t*20,(172,217,217,int(18*(1-t))),8+t*9)
 for i in range(90):
  x=R(1230,2170);disc(x,1035+.0004*(x-1550)**2,R(10,70),'09283a',R(1,5))
 for h,c,a,b in [(ridge([(0,932),(300,995),(671,1194),(986,1344),(1401,1494),(2200,1600)],23),'081e30',0,617),
                (ridge([(0,1750),(1200,1700),(1745,1380),(2200,1076)],28),'071b2c',1900,2200)]:
  fillhill(h,c);forest(h,c,225,a,b)
 for x,y,z in [(80,1080,651),(283,1040,388),(468,1168,454),(2050,1366,440),(2180,1366,602)]:pine(x,y,z,'071a2b')
 finish('night',3.1)
if __name__=='__main__' and 'night' in sys.argv:
 np.random.seed(12);random.seed(12);night()
def cloudbank(x,y,w,h,c,edge,shadow):
 # ellipse clusters with a lower warm horizontal rim
 pts=[]
 for i in range(34):
  t=R(-1,1);s=(1-abs(t))**.65
  a=x+w*t;b=y-R(.14,.9)*h*s;rad=R(.08,.34)*w*s+1
  pts.append((a,b,rad,h*s*R(.15,.67)))
 for dx,dy,col in [(0,-h*.069,edge),(0,0,c)]:
  for a,b,rx,ry in pts:
   disc(a+dx,b+dy,rx,col,min(ry,y-b+h*.03))
   disc(a+dx,y-h*.09,rx,col,h*.14)
 disc(x,y,w*.92,shadow,h*.084)
 for _ in range(14):
  s=R(-1.06,1.06);disc(x+s*w,y+R(-.25,.11)*h,R(.03,.25)*w,random.choice([edge,shadow,c]),h*R(.001,.023))
def dawn():
 gradient([(0,'744878'),(406,'db7085'),(691,'ff9b72'),(897,'ffcc89'),(H,'e07265')])
 n=noise(9,28)*.67+noise(30,107)*.24+noise(50,245)*.09
 tint('ffb481',np.clip((n-.36)*1.2,0,.34))
 glow(1433,641,635,'ffd070',.58)
 for x,y,w,h in [(60,390,690,135),(655,654,450,80),(2030,522,380,89),(2060,244,500,65),(1215,329,250,20),(597,172,475,32)]:
  cloudbank(x,y,w,h,'bb6280','e98178','ffb575')
 for _ in range(121):
  x=R(0,W);y=R(290,880)
  disc(x,y,R(25,260),(255,208,138,int(R(15,89))),R(.6,4))
 for r,f in [(550,.46),(306,.38),(179,.69)]:glow(1446,615,r,'ffda78',f)
 disc(1446,615,143,'fff6c8')
 for _ in range(127):
  x=R(0,W);y=R(662,896)
  disc(x,y,R(10,280),(255,195,127,int(R(29,133))),R(.5,4))
 h=ridge([(0,715),(210,686),(468,796),(610,758),(870,845),(1167,915),(1463,941),(1810,826),(2030,754),(2200,804)],13)
 fillhill(h,'c9747c')
 glow(1430,934,720,'ffca8a',.89,.3)
 h=ridge([(0,778),(165,761),(334,861),(552,825),(899,945),(1240,950),(1640,961),(1870,877),(2200,833)],11)
 fillhill(h,'975776')
 water(906,1500,'ee8879','89486f',1446,135,'fff4ac')
 glow(1442,898,400,'ffbf67',.49,.65)
 for j in range(350):
  y=R(906,1466);x=random.gauss(1446,63+(y-906)*.17)
  disc(x,y,R(1,57),(255,236,145,int(R(22,157))),R(.7,3))
 for pts,c in [([(0,805),(244,846),(440,958),(473,986),(636,1020),(0,1026)],'6b4166'),
               ([(0,911),(180,916),(294,1029),(364,1051),(0,1060)],'4a375b'),
               ([(0,1152),(315,1118),(569,1249),(896,1410),(1191,1560),(0,1560)],'3e304f')]:
  edgepts=[]
  source=random.Random(5)
  for (x,y),(a,b) in zip(pts,pts[1:]):
   n=max(1,int((abs(a-x)+abs(b-y))/6))
   for i in range(n):
    t=i/n;v=sin(pi*t)
    edgepts.append((x+(a-x)*t+v*source.uniform(-5,5),y+(b-y)*t+v*(source.uniform(-7,7)+sin(t*pi*3)*13)))
  poly(edgepts+[pts[-1]],c)
  for x,y in edgepts:
   if y<1031 and source.random()<.12:disc(x,y-1,source.uniform(2,15),c,source.uniform(4,12))
 for x,y,s in [(1130,553,46),(1232,475,27),(1297,435,17),(1075,459,24),(950,523,14),(1550,357,25),(1657,307,14)]:bird(x,y,s,'643d58')
 # cliff, shrubs, and lighthouse
 outline=[(1594,1099),(1582,1076),(1627,1027),(1616,972),(1639,909),(1632,891),(1715,831),(1807,811),(1982,841),(2114,763),(2200,728),(2200,1265)]
 poly(outline,'63375a')
 for (x,y),(a,b) in zip(outline[2:-2],outline[3:-1]):
  poly([(x,y),(a,b),(x+R(40,102),min(y+R(45,168),1086))],random.choice(['764262','904862','ab5666']))
 for j in range(61):
  x=R(1615,2170);disc(x,1087+(x-1615)*.202+R(-7,8),R(3,52),'673657',R(.3,5))
 for x,y,r in [(1530,1116,54),(1566,1105,47),(1557,1081,19),(1590,1076,41),(1471,1123,25)]:
  disc(x,y,r,'70415e',r*.25)
 for i in range(68):
  x=R(1722,2207);y=827-(x-1800)*.18
  disc(x,y,R(35,68),'603651',R(21,56))
 x=1752
 def tower(y):return 31+(y-502)*.097
 for a,b,col in [(503,567,'ffdfaf'),(567,641,'b5424f'),(641,714,'ffdfaf'),(714,768,'b5424f'),(768,838,'ffdfaf')]:
  r=tower(a);s=tower(b)
  poly([(x-r,a),(x+r,a),(x+s,b),(x-s,b)],col)
  poly([(x-r*.34,a),(x+r,a),(x+s,b),(x-s*.34,b)],(121,65,87,79))
  poly([(x+r*.42,a),(x+r,a),(x+s,b),(x+s*.42,b)],(66,39,69,96))
 for y in [555,622,689,756]:
  box((x-18,y-16,x-6,y+4),'4d304b');line([(x-20,y+6),(x-3,y+6)],'f7c699',3)
 box((x-14,786,x+15,835),'57334d')
 box((x-47,492,x+47,508),'432d4c')
 box((x-27,447,x+27,490),'fbba6d')
 for i in range(-2,3):line([(x+i*14,447),(x+i*14,489)],'3b2846',4)
 box((x-35,438,x+35,447),'49314c')
 poly([(x-37,438),(x+37,438),(x,409)],'522d49')
 line([(x,408),(x,379)],'512e49',4);disc(x,404,6,'5b3653')
 for i in range(-4,5):line([(x+i*12,472),(x+i*12,494)],'482e49',3)
 line([(x-49,471),(x+49,471)],'452e49',3)
 glow(x-11,466,65,'ffe585',.55);disc(x-9,466,7,'fff5bc')
 box((1817,769,1967,837),'bc817c')
 poly([(1811,771),(1884,717),(1976,771)],'63344d')
 box((1923,726,1940,759),'784358')
 for x in [1844,1888,1930]:box((x-9,783,x+9,803),'f9b977')
 for i in range(105):
  x=R(1695,2240);y=864-abs(x-1840)*.08+R(-10,20)
  disc(x,y,R(8,29),'63334f',R(10,27))
 for i in range(540):
  x=R(0,980);y=1141+max(0,x-307)*.427+R(2,48)
  line([(x,y),(x+R(-16,30),y-R(8,109))],'3e304f',R(1,6))
 for x,y,r in [(67,1128,105),(279,1107,72),(168,1112,101),(346,1135,59)]:
  disc(x,y,r,'3e304f',r*.37)
 h=ridge([(0,1650),(1240,1580),(1560,1416),(1870,1274),(2050,1230),(2200,1100)],22)
 fillhill(h,'382644')
 for _ in range(2000):
  x=int(R(1280,W));y=h[x]+R(-8,39);s=R(-72,25)
  line([(x,y),(x+s,y+R(-120,-5))],'382644',R(1,6))
 finish('dawn',3.7)
if __name__=='__main__' and 'dawn' in sys.argv:
 np.random.seed(21);random.seed(21);dawn()
def leafy(x,y,h,c,glint):
 line([(x,y),(x,y-h*.69)],c,max(2,h*.061))
 for j in range(43):
  a=R(0,pi*2);r=R(.1,1)
  p=x+cos(a)*h*.33*r;q=y-.68*h+sin(a)*h*.26*r;z=R(.06,.165)*h
  disc(p,q,z,c)
 for j in range(100):
  a=R(2.74,5.47);r=R(.1,1)
  p=x+cos(a)*h*.34*r;q=y-.68*h+sin(a)*h*.32*r
  disc(p,q,R(.01,.068)*h,blend(c,glint,R(.22,.87)))
def grasshill(h,c,accent,shade,cnt=8000,flower=False):
 fillhill(h,c)
 for _ in range(cnt):
  x=int(R(0,W));y=R(h[x],H);sz=R(.02,.95);base=blend(c,accent if random.random()<.61 else shade,sz)
  rad=R(2,40);disc(x,y,rad,base+(int(R(50,137)),),R(1,rad*.29))
  if flower:line([(x,y),(x+R(2,19),y-R(8,38))],base,R(1,4))
 if flower:
  for j in range(3250):
   x=int(R(0,W));y=h[x]+R(0,100);line([(x,y),(x+R(3,44),y-R(15,71))],blend(c,accent,R(.04,.89)),R(1,3))
  for i in range(390):
   x=int(R(0,W));y=R(h[x],H);sz=R(.2,1.1)*(y/H)**2
   col=random.choice(['fff7df','fff6bf','ffdb62','fffaf5','f98a66'])
   rx=x+R(0,42)*sz;ry=y-R(18,135)*sz
   line([(x,y),(rx,ry)],shade,max(1,2*sz))
   for j in range(6):disc(rx+cos(pi*j/3)*7*sz,ry+sin(pi*j/3)*5*sz,4.8*sz,col,4*sz)
   disc(rx,ry,4*sz,'efb64a')
def day():
 gradient([(0,'5db6da'),(460,'8cd4e8'),(891,'ffefd0'),(1500,'b3c987')])
 tint('fff7de',(noise(17,11)*.54+noise(43,25)*.33+noise(121,78)*.13)**3*.52)
 for x,y,w,h in [(110,596,653,188),(546,684,588,118),(1185,556,159,68),(2100,523,387,190),(1894,672,386,90),(775,335,358,65),(1245,755,521,112)]:
  cloudbank(x,y,w,h,'ffeecf','fff9e7','fffbed')
 for x,y,s in [(1062,426,34),(1128,382,18),(1148,464,29),(1211,409,16),(1945,352,24),(1947,235,15)]:
  bird(x,y,s,'3d7280')
 glow(1400,335,378,'fffcd7',.43)
 h=ridge([(0,561),(351,766),(745,835),(1125,673),(1429,856),(1720,848),(2200,637)],24)
 fillhill(h,'86b9bc')
 h=ridge([(0,686),(293,805),(583,930),(1130,821),(1344,911),(1840,895),(2200,803)],17)
 fillhill(h,'609d9c');forest(h,'609d9c',15)
 glow(1158,965,690,'ffe9b6',.65,.25)
 h=ridge([(0,784),(389,811),(634,879),(1280,1067),(2200,1011)],4)
 grasshill(h,'72ad83','b2d995','59937e',1700)
 for x in range(0,580,17):leafy(x,h[x]+R(2,7),R(27,110),'427d6a','98c16a')
 h=ridge([(0,1044),(720,1062),(1218,898),(1460,844),(1830,827),(2200,870)],3)
 grasshill(h,'a1c96c','e6e981','83b76a',6800)
 for x in [1950,2088,2169,2197,1270,1353,1910]:
  leafy(x,h[x]+18,R(62,188),'367967','b1d854')
 # village
 for x,y,s in [(1851,840,.76),(1422,858,.52)]:
  box((x-83*s,y-77*s,x+83*s,y),'fbf1c8')
  poly([(x-95*s,y-77*s),(x-19*s,y-136*s),(x+62*s,y-133*s),(x+94*s,y-77*s)],'c5633e')
  for j in [-1,0,1]:box((x+j*47*s-13*s,y-49*s,x+j*47*s+4*s,y-21*s),'436465')
 # white stucco windmill
 x=1620
 poly([(x-73,509),(x+73,509),(x+119,872),(x-119,872)],'fff9dc')
 poly([(x+15,509),(x+73,509),(x+119,872),(x+23,872)],'ecc69d')
 poly([(x+55,509),(x+73,509),(x+119,872),(x+81,872)],'c3aa91')
 for _ in range(190):
  q=R(548,865);r=65+.1*(q-548)
  p=x+R(-r,r)
  box((p,q,p+R(5,14),q+R(2,8)),(154,98,77,int(R(9,59))))
 poly([(1521,517),(1620,399),(1719,517)],'cd5830')
 poly([(1620,399),(1719,517),(1656,517)],'a0422d')
 line([(1522,517),(1717,517)],'795345',10)
 for y in [606,713]:
  box((1601,y-21,1631,y+21),'3c575d')
  line([(1616,y-21),(1616,y+21)],'feeac4',3)
  line([(1601,y),(1631,y)],'feeac4',3)
  line([(1596,y+22),(1638,y+22)],'a05138',6)
 disc(1618,816,26,'83543b')
 box((1592,816,1644,871),'83543b')
 box((1488,752,1752,763),'6d5741')
 line([(1491,713),(1749,713)],'775b41',6)
 for i in range(14):line([(1491+i*19.75,713),(1491+i*19.75,752)],'795945',4)
 for i in range(4):
  a=i*pi/2+pi*.175
  def pt(u,v=0):return x+u*cos(a)-v*sin(a),506+u*sin(a)+v*cos(a)
  poly([pt(80,0),pt(295,0),pt(295,64),pt(80,39)],'ffefbf')
  for j in range(9):
   u=80+j*27
   line([pt(u,0),pt(u,39+j*3.1)],'94623e',4)
  line([pt(80,39),pt(295,64)],'846143',5)
  line([pt(80,19),pt(295,32)],'bc8956',3)
  line([pt(0),pt(300)],'704c36',10)
 disc(x,506,26,'75533e');disc(x,506,13,'e5ad56')
 for j in range(26):
  x=random.choice([R(1284,1574),R(1658,2044)]);leafy(x,R(854,882),R(15,62),'669347','d1da61')
 path=curve([(1620,870),(1685,942),(1110,977),(1176,1176)])
 poly(path+curve([(1367,1176),(1245,983),(1728,941),(1638,870)]),'efe1a2')
 for j in range(6000):
  x=int(R(0,W));y=R(h[x]+9,1240)
  if y<1176:
   idx=int(np.argmin(abs(np.asarray(path)[:,1]-y)))
   if abs(path[idx][0]+(y-865)*.28-x)<48+(y-865)*.25:continue
  disc(x,y,R(.6,3.4),random.choice(['fff8b7','ffdf6a','f5f1b8','75a34b']))
 for j in range(720):
  idx=int(R(0,len(path)));x,y=path[idx]
  x+=R(-25,8)
  if x<1220 and y>1033:continue
  disc(x,y,R(.6,2.7),random.choice(['fff8b7','ffdf6a','f5f1b8','75a34b']))
 h=ridge([(0,939),(333,987),(648,1042),(1168,1139),(1434,1163),(1826,1099),(2200,961)],5)
 grasshill(h,'669f5c','c0d664','39775d',13600,True)
 for x,y,z in [(18,1093,495),(156,1058,304),(355,1051,224),(2033,1098,216),(2176,1062,386)]:leafy(x,y,z,'256a58','a9d343')
 h=ridge([(0,1212),(440,1293),(1090,1429),(1678,1365),(2200,1180)],12)
 grasshill(h,'367958','86b645','145843',11500,True)
 tint('ffefb4',(noise(23,17)+noise(72,39))*.04)
 finish('day',4.4)
if __name__=='__main__' and 'day' in sys.argv:
 np.random.seed(9);random.seed(9);day()

