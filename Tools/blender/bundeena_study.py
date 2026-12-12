"""Bundeena House by Tribe Studio. Approximate study derived from the Dwell plan and Katherine Lu photographs."""
import bpy, math, random, sys
from pathlib import Path
from mathutils import Vector
from math import sin,cos,atan2,hypot
assert bpy.app.background
O=Path(__file__).resolve().parents[2]/'BuildingApproval/Bundeena_v1'
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
s.unit_settings.system='METRIC'
random.seed(11)
def layer(n):
 global C
 C=bpy.data.collections.new(n);s.collection.children.link(C);return C
def mat(n,h):
 m=bpy.data.materials.new(n);m.diffuse_color=tuple((int(h[i:i+2],16)/255)**2.2 for i in (0,2,4))+(1,);m.use_nodes=True;m.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value=m.diffuse_color;return m
wall=mat('Chalk','f5f2e7');wood=mat('Blackbutt','be814e');oak=mat('Plywood','e1ae71');slab=mat('Concrete','c6c2b9');dark=mat('Iron','323937');sage=mat('Kitchen','426666');blue=mat('Dining','245bab');pink=mat('Entry','c9826e');grass=mat('Grass','849561');leaf=mat('Myrtle','4c704c');lime=mat('Sage','96ac6c');sand=mat('Gravel','d4bf9c');linen=mat('Linen','eee4d5');grey=mat('Upholstery','938c81');glass=mat('Reeded screen','a0b5b2');tile=mat('Wet rooms','abbcba');roof=mat('Zinc','8c989a')
def mesh(n,v,f,m):
 a=bpy.data.meshes.new(n);a.from_pydata(v,[],f);a.update();o=bpy.data.objects.new(n,a);C.objects.link(o);a.materials.append(m);return o
def poly(n,p,z,h,m):
 k=len(p);return mesh(n,[(x,y,u) for u in [z,z+h] for x,y in p],[tuple(reversed(range(k))),tuple(range(k,2*k))]+[(i,(i+1)%k,(i+1)%k+k,i+k) for i in range(k)],m)
def box(n,x,y,z,w,d,h,m=wall,a=0):
 assert min(w,d,h)>0,n
 o=poly(n,[(-w/2,-d/2),(w/2,-d/2),(w/2,d/2),(-w/2,d/2)],0,h,m)
 o.location=(x,y,z);o.rotation_euler.z=a;return o
def line(n,x,y,u,v,z,h,m=wall,t=.14):
 return box(n,(x+u)/2,(y+v)/2,z,hypot(u-x,v-y),t,h,m,atan2(v-y,u-x))
def rod(n,x,y,z,r,h,m):
 return poly(n,[(x+r*cos(i*math.pi/6),y+r*sin(i*math.pi/6)) for i in range(12)],z,h,m)
def plant(x,y,z,r,m):
 bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=1,location=(x,y,z))
 o=bpy.context.object;o.name='Canopy';o.scale=(r,r*.9,r*.85);o.rotation_euler.z=x+y;o.data.materials.append(m)
 for c in list(o.users_collection):c.objects.unlink(o)
 C.objects.link(o)
def tree(x,y,r):
 rod('Trunk',x,y,-.2,.17,3.4,wood)
 for dx,dy,dz in [(0,0,3.9),(-.65,.2,3.2),(.6,.4,3.5),(.05,-.6,3.1)]:
  plant(x+dx*r,y+dy*r,dz,r,leaf if dy>0 else lime)
site=layer('01  Site | street at south')
poly('Lot',[(-8,-5.65),(7.55,-6.05),(7.55,35.8),(-12.2,38)],-.38,.19,grass)
box('Street',0,-9,-.4,32,4,.18,dark);box('Verge',0,-6.54,-.36,27,1.1,.18,slab)
line('West fence',-8,-5.65,-12.2,38,-.2,1.65,wood,.085)
line('East fence',7.55,-6.05,7.55,35.8,-.2,1.65,wood,.085)
line('Back fence',-12.2,38,7.55,35.8,-.2,1.65,wood,.085)
for x in [-8,-.08,1.72,7.55]:
 box('Fence post',x,-5.85,-.2,.17,.18,1.23,wood)
for a,b in [(-8,-.08),(1.72,7.55)]:
 for z in [.04,.61]:box('Rail',(a+b)/2,-5.85,z,b-a,.095,.1,wood)
 for i in range(int((b-a)/.155)):
  box('Picket',a+.08+.155*i,-5.92,-.17,.13,.045,.99,oak if i%4 else wood)
gate=layer('02  Gate | inferred | rotate hinge Z')
hinge=bpy.data.objects.new('Pivot • gate',None);C.objects.link(hinge);hinge.location=(.01,-5.84,0)
for i in range(12):
 o=box('Gate slat',.07+i*.133,0,-.12,.105,.055,1.12,wood);o.parent=hinge
for z in [0,.85]:
 o=box('Gate frame',.8,0,z,1.6,.08,.1,dark);o.parent=hinge
hinge.rotation_euler.z=math.radians(87)
layer('03  Gardens and approach')
box('Walk',.84,-3.67,-.2,1.75,4.55,.045,sand)
for i in range(7):box('Paver',.84,-5.55+i*.61,-.155,1.54,.56,.05,slab)
box('Step',.84,-1.57,-.19,2.1,.46,.1,slab)
box('Landing',3,-.7,-.2,6.3,1.4,.2,slab)
for x,y,r in [(-5.6,-3.2,2.1),(5.5,-3.85,1.8),(-8,20,2.3),(5,23,2.6),(-4,31,2.8),(3,32,2.3)]:tree(x,y,r)
for i in range(42):
 x=random.choice([-1,1])*random.uniform(1.7,6.8)
 plant(x,random.uniform(-5,-2),.03,random.uniform(.23,.59),random.choice([leaf,lime]))
layer('04  Slab and planted court')
def edge(y):return -5.22-.112*y
poly('West tapered slab',[(edge(0),0),(-5.22+.01,0),(-5.21,16.9),(edge(16.9),16.9)],-.19,.19,slab)
for x,y,w,d in [(.39,2.85,11.22,5.7),(3,8.45,6,5.5),(.39,14.05,11.22,5.7),(.3,17.55,12.6,1.3)]:
 box('Floor',x,y,-.19,w,d,.19,slab)
box('Court',-2.6,8.45,-.23,5.2,5.5,.12,sand)
for i in range(36):
 x=random.uniform(-4.8,-.65);y=random.uniform(6.2,10.75)
 plant(x,y,.12,random.uniform(.25,.58),random.choice([leaf,lime,grass]))
H=3.12
layer('05  Enclosure | open doorways')
def X(y,a,b):line('Partition',a,y,b,y,0,H)
def Y(x,a,b):line('Partition',x,a,x,b,0,H)
def opening(x,y,u,v,sill=0,top=2.46):
 if sill:line('Sill wall',x,y,u,v,0,sill)
 line('Header',x,y,u,v,top,H-top)
 for a,b in [(x,y),(u,v)]:box('Jamb',a,b,sill,.095,.095,top-sill,wood)
 line('Timber head',x,y,u,v,top-.075,.075,wood,.17)
 if sill:line('Ledge',x,y,u,v,sill,.06,wood,.21)
def dx(y,a,b):opening(a,y,b,y)
def dy(x,a,b):opening(x,a,x,b)
X(0,-5.22,0);dx(0,0,1.7);X(0,1.7,6)
box('Sliding entry leaf • open',2.56,-.11,0,1.67,.07,2.45,pink)
for a,b in [(0,1.8),(3,4.5),(5.75,8),(9.3,11.2),(11.2,16.9)]:Y(6,a,b)
for a,b in [(1.8,3),(4.5,5.75),(8,9.3)]:opening(6,a,6,b,1.05)
for x in (0,1.7):
 for a,b in [(0,.6),(1.56,4.82),(5.88,7.55),(9.43,11.2)]:Y(x,a,b)
 for a,b in [(.6,1.56),(4.82,5.88),(7.55,9.43)]:dy(x,a,b)
X(2.1,1.7,6);X(2.1,-4.35,0);dx(2.1,-5.36,-4.35)
Y(-1.96,0,2.1);X(5.72,1.7,6);X(11.2,1.7,6)
for y in [5.72,11.2]:
 X(y,-1.8,0);dx(y,-5.22,-1.8)
line('Court screen',-5.22,5.72,-5.22,11.2,0,H)
for a,b in [(0,.65),(1.8,4.5),(5.7,11.2),(11.2,15.25),(16.4,16.9)]:
 line('Angled boundary',edge(a),a,edge(b),b,0,H)
for a,b in [(.65,1.8),(4.5,5.7),(15.25,16.4)]:opening(edge(a),a,edge(b),b,1.15)
X(16.9,edge(16.9),-5.22);dx(16.9,-5.22,-1.82);X(16.9,-1.82,.01);dx(16.9,.01,5.2);X(16.9,5.2,6)
box('Centre screen',-.9,16.99,.12,1.66,.08,2.32,glass)
for x in [-1.8,0]:box('Screen frame',x,17,0,.12,.14,2.5,wood)
for i in range(36):
 x=-5.12+i*.317
 if x<-.05 or x>1.78:box('Front batten',x,-.08,0,.029,.035,H,linen)
layer('06  Bathrooms and laundry')
for x in (-5.25,2):
 box('Wet floor',x+1.52,1,.002,3.05,1.94,.015,tile)
 rod('WC',x+1.76,.67,.02,.28,.42,wall)
 box('Cistern',x+1.76,.27,.33,.55,.28,.5,wall)
 box('Vanity',x+2.62,.37,.04,.72,.53,.77,oak)
 box('Basin',x+2.62,.37,.81,.74,.55,.1,wall)
 box('Mirror',x+2.62,.11,1.08,.7,.04,.89,glass)
 box('Shower',x+.57,.76,.02,.96,1.26,.05,wall)
 box('Shower screen',x+1.05,.73,.05,.04,1.25,1.97,glass)
 rod('Drain',x+.57,.7,.074,.065,.01,dark)
box('Laundry unit',-1.5,1,.01,.72,1.65,.88,wall)
box('Worktop',-1.5,1,.89,.77,1.71,.07,oak)
layer('07  Sleeping wing | two doubles and six bunks')
for x in [-2.6,3.75]:
 box('Bed base',x,3.35,.02,1.8,2.12,.32,wood)
 box('Duvet',x,3.36,.34,1.77,2.07,.23,linen)
 box('Throw',x,4.01,.575,1.78,.67,.04,sage)
 for d in [-.44,.44]:
  box('Pillow',x+d,2.67,.57,.72,.44,.11,wall)
  box('Nightstand',x+2.76*d,2.59,0,.45,.53,.47,oak)
for y in [6.39,10.51]:
 for x in [2.08,5.55]:box('Bunk end',x,y,0,.09,1,2.5,oak)
 for j in range(3):
  z=.18+j*.81
  box('Bunk shelf',3.82,y,z,3.47,.99,.085,wood)
  box('Mattress',3.82,y,z+.085,3.36,.91,.13,linen)
  box('Bed roll',5.04,y,z+.215,.46,.8,.12,grey)
layer('08  Kitchen and dining')
for i in range(8):
 y=11.62+i*.646
 box('Cabinet',5.6,y,0,.64,.624,.86,sage)
box('Stone bench',5.59,14.0,.86,.72,5.23,.065,linen)
box('Sink',5.58,14.68,.928,.46,.76,.02,dark)
box('Oven top',5.54,13.27,.93,.55,.84,.025,dark)
for i in range(3):box('Upper cabinet',5.74,12.3+i*.68,1.59,.43,.66,.86,sage)
box('Dining table',3.14,14,.74,1.12,2.8,.09,oak)
for dx in [-.45,.45]:
 for dy0 in [-1.25,1.25]:box('Table leg',3.14+dx,14+dy0,0,.085,.085,.74,wood)
for side in [-1,1]:
 for y in [13,14,15]:
  x=3.14+side*.89
  box('Chair',x,y,.42,.5,.52,.08,blue)
  box('Chair back',x+side*.23,y,.48,.065,.52,.39,blue)
  for a in [-.19,.19]:
   for b in [-.19,.19]:box('Chair leg',x+a,y+b,0,.045,.045,.42,blue)
layer('09  Lounge')
box('Hearth',-.3,14,.01,.75,2.94,.19,wood)
box('Fireplace',-.3,12.99,.2,.67,.86,.84,dark)
rod('Flue',-.3,13,1.04,.12,2.74,dark)
box('Sofa base',-5.62,13.96,0,1.19,4.68,.31,wood)
for i in range(4):
 box('Cushion',-5.56,12.24+i*1.15,.31,1,1.12,.2,grey)
 box('Backrest',-6.08,12.24+i*1.15,.32,.22,1.12,.62,linen)
box('Mat',-3.46,14,.004,2.83,3.78,.018,sand)
for y in [13.34,14.62]:rod('Low table',-3.43,y,.02,.51,.36,pink)
R=layer('10  ROOF | hide for cutaway')
for x,y,w,d in [(.38,2.82,11.56,6.05),(3,8.45,6.34,5.25),(.4,14.19,11.6,6.31)]:
 box('Roof deck',x,y,H,w,d,.17,roof)
poly('Tapered eave',[(edge(0)-.12,-.2),(-5.22,-.2),(-5.22,17.34),(edge(17.34)-.12,17.34)],H,.17,roof)
for y in [-.19,17.31]:box('Fascia',.3 if y<0 else -.54,y,2.76,11.83 if y<0 else 13.43,.13,.57,wall)
for i in range(22):box('Exposed joist',-6.23+i*.56,14.22,2.87,.09,6.07,.25,oak)
box('Entry awning',2.91,-.68,2.57,6.31,1.45,.14,wall)
for i in range(11):box('Porch rafter',.1+i*.57,-.7,2.45,.09,1.45,.15,wood)
layer('11  Review cameras')
s.world=bpy.data.worlds.new('Sky');s.world.use_nodes=True
bg=s.world.node_tree.nodes.get('Background');bg.inputs[0].default_value=(.82,.9,1,1);bg.inputs[1].default_value=.82
sun=bpy.data.lights.new('Daylight','SUN');sun.energy=2.7;sun.angle=.13
light=bpy.data.objects.new('Sun',sun);C.objects.link(light);light.rotation_euler=(.45,-.38,.4)
s.render.engine='CYCLES';s.cycles.samples=2;s.cycles.max_bounces=2;s.cycles.use_denoising=True
s.render.resolution_percentage=72
s.view_settings.view_transform='AgX'
def camera(n,loc,aim,lens,ortho=False):
 d=bpy.data.cameras.new(n);o=bpy.data.objects.new(n,d);C.objects.link(o);o.location=loc
 o.rotation_euler=(Vector(aim)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
 if ortho:d.type='ORTHO';d.ortho_scale=lens
 else:d.lens=lens
 return o
cams=[camera('Cutaway',(-13,-21,32),(0,6,0),31,True),camera('Front gate',(.42,-11.8,2.08),(.68,0,1.35),24),camera('Dining',(-1,14.87,1.58),(5.6,13.76,1.25),20),camera('Garden',(1,28,1.72),(-.5,16.85,1.46),25),camera('Floor plan',(0,5.9,40),(0,5.9,0),25.8,True)]
s.camera=cams[0]
for a in bpy.context.screen.areas:
 if a.type=='VIEW_3D':
  a.spaces.active.shading.color_type='MATERIAL'
  a.spaces.active.region_3d.view_perspective='CAMERA'
R.hide_viewport=True;R.hide_render=True
bpy.ops.object.select_all(action='DESELECT')
p=str(O/'Bundeena.blend')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=p)
bpy.ops.wm.open_mainfile(filepath=p)
s=bpy.context.scene
print('TRIANGLES',sum(sum(len(f.vertices)-2 for f in o.data.polygons) for o in s.objects if o.type=='MESH'),flush=True)
for name,w,h in [('Cutaway',1060,1000),('Front gate',1000,600),('Dining',960,600),('Garden',960,570),('Floor plan',860,1120)]:
 s.camera=bpy.data.objects[name];bpy.data.collections['10  ROOF | hide for cutaway'].hide_render=name in ['Cutaway','Floor plan']
 s.view_settings.exposure=3.3 if name=="Dining" else 0
 s.render.resolution_x=w;s.render.resolution_y=h;s.render.filepath=str(O/(name+'.png'))
 bpy.ops.render.render(write_still=True)
