"""Rebuild the Jingyu app mark with Python 3, Pillow and NumPy."""
from pathlib import Path
from math import sin,cos,radians
import numpy as np
from PIL import Image,ImageDraw,ImageColor,ImageOps

ROOT=Path(__file__).resolve().parent
SIZES=[16,20,24,32,40,48,64,96,128,256]
A=Image.Resampling.LANCZOS
def rgb(s): return ImageColor.getrgb('#'+s)
def point(*coords):return tuple(round(c*scale) for c in coords)
def msk():return Image.new('L',(w,w),0)
def rounded(x1,y1,x2,y2,r):
    mask=msk()
    ImageDraw.Draw(mask).rounded_rectangle(point(x1,y1,x2,y2),round(r*scale),255)
    return mask
def disc(x,y,r):
    mask=msk()
    ImageDraw.Draw(mask).ellipse(point(x-r,y-r,x+r,y+r),255)
    return mask
def path(start,*sections):
    mask=msk();pts=[point(*start)];p0=np.array(start)
    for section in sections:
        if len(section)==2:
            pts.append(point(*section));p0=np.array(section)
        else:
            p1,p2,p3=np.array(section).reshape((3,2))
            for t in np.linspace(0,1,75)[1:]:
                u=1-t
                p=u*u*u*p0+3*t*u*u*p1+3*t*t*u*p2+t*t*t*p3
                pts.append(point(*p))
            p0=p3
    ImageDraw.Draw(mask).polygon(pts,255)
    return mask
def ring(cx,cy,r,a1,a2,stroke):
    mask=msk()
    draw=ImageDraw.Draw(mask)
    draw.arc(point(cx-r-stroke/2,cy-r-stroke/2,cx+r+stroke/2,cy+r+stroke/2),a1,a2,255,width=round(stroke*scale))
    for a in (a1,a2):
        x=cx+r*cos(radians(a));y=cy+r*sin(radians(a))
        draw.ellipse(point(x-stroke/2,y-stroke/2,x+stroke/2,y+stroke/2),255)
    return mask
def gradient(v,*stops):
    idx=[s[0] for s in stops];colors=np.array([rgb(s[1]) for s in stops])
    return Image.fromarray(np.stack([np.interp(v,idx,c).astype('uint8') for c in colors.T],axis=2))
def fill(mask,color):
    canvas.paste(rgb(color) if isinstance(color,str) else color,(0,0,w,w),mask)
def glow(x,y,r,col,alpha):
    mask=np.maximum(0,1-((X-x)**2+(Y-y)**2)/(r*r))
    fill(Image.fromarray(np.round(255*alpha*mask**2).astype('uint8')),col)
def render_master():
    """The 512 px master is the only drawing, with 4x supersampling."""
    global scale,w,X,Y,canvas
    scale=4
    w=round(512*scale);scale=w/512
    xs=np.arange(w,dtype='float32')/scale
    Y,X=xs[:,None],xs[None,:]
    pad=9
    shape=rounded(pad,pad,512-pad,512-pad,109)
    canvas=gradient(Y+X*.38,(0,'2C6986'),(155,'112F54'),(380,'08344F'),(554,'07536A'),(735,'07334A')).resize((w,w))
    glow(374,245,420,'078F92',.42)
    glow(228,168,180,'529685',.18)
    glow(231,455,285,'054161',.58)
    rim=rounded(pad+3,pad+3,509-pad,509-pad,107)
    edge=ImageOps.invert(rim).point(lambda p:round(p*.18))
    fill(edge,'DBFDFF')
    arc=ring(256,255,169,181,350,23)
    fill(arc,gradient(Y+X*.15,(75,'FFFFFF'),(191,'E6FFFF'),(309,'A7F7F0')))
    fill(rounded(245,82,267,123,11),'F6FFFF')
    sx,sy,sr=290,212,55
    glow(sx,sy,126,'F3BA64',.29)
    sun=disc(sx,sy,sr)
    fill(sun,gradient(Y,(sy-sr,'FFF2AB'),(sy,'FFCC60'),(sy+sr,'FF9953')).resize((w,w)))
    back=path((151,323),(207,290,310,287,352,219),(358,210,369,206,377,220),
        (404,263,419,286,452,314),(456,318,455,323,447,323))
    front=path((55,315),(124,281,142,212,177,192),(194,184,207,220,226,242),
        (267,291,304,313,380,323),(59,323),(52,323,51,317,55,315))
    fill(back,gradient(Y-X*.42,(53,'69E0ED'),(133,'32ACC8'),(222,'23789F')))
    fill(front,gradient(Y*.8+X*.32,(209,'A8FFE2'),(250,'63E4C8'),(301,'22BCB9'),(387,'138AA5')))
    fill(rounded(112,347,226,361,6),'52BCBD')
    fill(rounded(160,380,209,392,5),'36959F')
    fill(rounded(244,347,374,363,11),'FFE594')
    fill(rounded(227,380,322,395,11),'FFC470')
    fill(rounded(255,411,301,424,6),'FFA86F')
    canvas.putalpha(shape)
    return canvas.resize((512,512),A)

if __name__=='__main__':
    # One master render is resized for every ICO entry. This deliberately avoids
    # a separate small-size drawing and keeps the mark identical at every scale.
    master=render_master()
    master.save(ROOT/'logo.png',optimize=True)
    icons=[master.resize((size,size),A) for size in SIZES]
    tiles=[(size,size) for size in SIZES]
    icons[-1].save(ROOT/'app.ico',format='ICO',sizes=tiles,append_images=icons[:-1])
    with Image.open(ROOT/'app.ico') as result:
        assert result.ico.sizes()==set(tiles)
        for source in icons:
            target=result.ico.getimage(source.size)
            assert target.convert("RGBA").tobytes()==source.tobytes()
