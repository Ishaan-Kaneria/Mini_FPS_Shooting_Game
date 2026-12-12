"""Draw an orthographic review sheet directly from the Blender generator's measurements."""
import json, sys, graphlib
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

out = Path(sys.argv[1])
models = json.loads((out / 'blocks.json').read_text())
S = 2
im = Image.new('RGB',(1400*S,1120*S),'#eeeae1')
draw = ImageDraw.Draw(im)
ink = '#233c3d'


def text(x,y,value,size,bold=False,color=ink):
    font = ImageFont.truetype('DejaVuSans' + ('-Bold' if bold else '') + '.ttf', size*S)
    draw.text((x*S,y*S),value,font=font,fill=color)


text(48,28,'KESAR   /   Building studies',38,True)
text(50,86,'EXTERIOR MASSING     •     METRES     /     WIDTH × DEPTH × HEIGHT',16)
text(1130,50,'01    /    CLAY',22,True)
for i,(name,blocks) in enumerate(models.items()):
    x0,y0 = 40 + i%2*670, 142 + i//2*470
    draw.rectangle((x0*S,y0*S,(x0+650)*S,(y0+448)*S),fill='#faf8f2')
    bounds = [(x-w/2,x+w/2,y-d/2,y+d/2,z,z+h) for _,x,y,z,w,d,h in blocks]
    dims = [max(a[j+1] for a in bounds)-min(a[j] for a in bounds) for j in (0,2,4)]
    text(x0+24,y0+20,f'0{i+1}   {name}',23,True)
    text(x0+24,y0+54,' × '.join(f'{d:g}' for d in dims)+f' m    /    {len(blocks)*12} tris',16)
    def point(x,y,z):
        return (round(S*(x0+325+16*x+9*y)),round(S*(y0+254+7*dims[2]+4*x-7*y-15*z)))
    def face(points,color,edge='#746751'):
        xy = [point(*p) for p in points]
        draw.polygon(xy,fill=color)
        draw.line(xy+[xy[0]],fill=edge,width=S)
    w,d,_ = dims
    face([(-w/2,-d/2,0),(w/2+1,-d/2,0),(w/2+1,d/2+1,0),(-w/2,d/2+1,0)],'#dfd9ca','#dfd9ca')
    order = graphlib.TopologicalSorter()
    for j,a in enumerate(bounds):
        order.add(j)
        for k,b in enumerate(bounds):
            if (a[0]>=b[1]-.0001 or a[3]<=b[2]+.0001 or a[4]>=b[5]-.0001) and not (
                a[1]<=b[0]+.0001 or a[2]>=b[3]-.0001 or a[5]<=b[4]+.0001):
                order.add(j,k)
    for j in order.static_order():
        l,r,f,b,z,t = bounds[j]
        face([(l,f,z),(r,f,z),(r,f,t),(l,f,t)],'#d6b894')
        face([(r,f,z),(r,b,z),(r,b,t),(r,f,t)],'#a78c71')
        face([(l,f,t),(r,f,t),(r,b,t),(l,b,t)],'#f5dfbc')
im.resize((1400,1120),Image.Resampling.LANCZOS).save(out/'Review.png')
