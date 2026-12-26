"""Generate the bundled quiet lake illustration with Pillow."""
from PIL import Image, ImageDraw
from math import cos, sin, exp
import random

random.seed(4)
w, h = 492, 942
img = Image.new("RGB", (w, h))
draw = ImageDraw.Draw(img)

def blend(a, b, value):
    return tuple(round(lo + (hi - lo) * value) for lo, hi in zip(a, b))

for y in range(h):
    if y < 571:
        color = blend((126, 176, 187), (246, 240, 213), (y / 571) ** .75)
    else:
        color = blend((183, 205, 194), (48, 108, 117), ((y - 571) / 371) ** .85)
    draw.line((0, y, w, y), fill=color)

for y in range(45, 570):
    for x in range(w):
        distance = ((x - 283) ** 2 + (y - 320) ** 2) ** .5
        glow = .48 * exp(-(max(0, distance - 80) / 131) ** 1.6)
        img.putpixel((x, y), blend(img.getpixel((x, y)), (255, 248, 198), glow))
draw.ellipse((208, 245, 358, 395), fill=(255, 250, 221))

for index in range(4):
    x, y = 74 + index * 42, 258 - index * 19 + (index % 3 == 0) * 16
    draw.arc((x - 21, y, x + 1, y + 18), 230, 360, fill='#416068', width=2)
    draw.arc((x, y - 4, x + 26, y + 25), 193, 289, fill='#416068', width=2)

for color, base, height, phase in [('#adc6bd',455,68,50),('#80aba6',522,106,145),('#55898b',578,115,232),('#346974',633,130,8)]:
    points=[]
    for x in range(w):
        y = base - height * (abs(x - 261)/261)**1.65 + 40*cos((x+phase)/74) + 9*sin((x+phase)/26)
        points.append((x,y))
    draw.polygon(points+[(w,max(579, base+10)),(0,max(579, base+10))], fill=color)

for _ in range(1050):
    y = random.randint(644, h)
    x = random.randint(-5,w+5)
    radius = random.randint(6,42)
    glow = exp(-((x-280)/67)**2)
    color = blend(img.getpixel((min(w-1,max(0,x)), min(y, h-1))), (255, 243, 199), random.random()*(.12+.65*glow))
    draw.line((x-radius,y,x+radius,y), fill=color, width=1)

draw.polygon([(186, 748),(248, 748),(235, 756),(201,756)], fill='#1e4d59')
draw.polygon([(215,684),(215,743),(190,743)],fill='#fff8e1')
draw.polygon([(220,697),(220,743),(246,743)],fill='#f3c387')
draw.line((217,682,217,749), fill='#2e5764', width=2)

for x0, y0, a in [(0,827,1),(w,880,-1)]:
    color='#224f5a' if a==1 else '#153944'
    points=[(x0+dx*a,y0+dx*dx*.0014+9*cos(dx/37)) for dx in range(296)]
    draw.polygon(points+[(x0,h)],fill=color)
    for x,y in points[::8]:
        scale=random.uniform(.3,1.25)*(1-abs(x-x0)/302)
        draw.polygon([(x-scale*10,y+8),(x,y-88*scale),(x+scale*10,y+8)],fill=color)
img.save('banner.bmp')
