"""Create the clay mixed-use building approval model and its review cameras.
The current town block is imported as a separate inspection collection.
Run with Blender --background --python this_file.py.
"""
import json
import math
import os
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "BuildingApproval/DesertMixedUse_v2"
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
scene.unit_settings.scale_length = 1
scene.render.engine = "BLENDER_WORKBENCH"
scene.render.resolution_x = 1200
scene.render.resolution_y = 800
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.fps = 12
scene.display.shading.light = "STUDIO"
scene.display.shading.studio_light = "paint.sl"
scene.display.shading.studiolight_rotate_z = 0.15
scene.display.shading.color_type = "MATERIAL"
scene.display.shading.show_shadows = True
scene.display.shading.show_cavity = True
scene.display.shading.cavity_type = "BOTH"
scene.display.shading.curvature_ridge_factor = .65
scene.display.shading.curvature_valley_factor = .9
scene.display.shading.show_specular_highlight = False
scene.display.shading.background_type = "WORLD"
scene.world = bpy.data.worlds.new("ApprovalWorld")
scene.world.color = (0.24, 0.24, 0.24)
scene.view_settings.view_transform = "Standard"
scene.render.film_transparent = False

def collection(name, parent=None):
    result = bpy.data.collections.new(name)
    (parent.children if parent else scene.collection.children).link(result)
    return result

proposal = collection("02_PROPOSED_MIXED_USE")
reference = collection("01_CURRENT_UNITY_COPY")
context = collection("03_REVIEW_GROUND")
level_names = ["00_Ground_Shops", "01_Residential", "02_Residential", "03_Residential", "04_Roof"]
levels = [collection(name, proposal) for name in level_names]
shells = []
slabs = []
mat = {}
for name, grey, alpha in [("Clay_Walls", .73, 1), ("Clay_Structure", .57, 1),
                          ("Clay_Slabs", .83, 1), ("Clay_Fixtures", .46, 1),
                          ("Clay_Rails", .48, 1), ("Clay_Glass", .34, .28),
                          ("Clay_Trim", .88, 1), ("Clay_Recess", .24, 1),
                          ("Clay_Reference", .61, 1), ("Clay_Ground", .37, 1)]:
    material = bpy.data.materials.new(name)
    material.diffuse_color = (grey, grey, grey, alpha)
    mat[name] = material

# Shared cube mesh keeps the numerous blockout components lightweight.
cube_mesh = bpy.data.meshes.new("UnitCube")
cube_mesh.from_pydata([(-.5,-.5,-.5),(.5,-.5,-.5),(.5,.5,-.5),(-.5,.5,-.5),
                      (-.5,-.5,.5),(.5,-.5,.5),(.5,.5,.5),(-.5,.5,.5)],
                     [], [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
cube_mesh.update()

def box(name, center, size, target, material="Clay_Walls", shell=False, slab=False):
    if min(size) < .001:
        return None
    obj = bpy.data.objects.new(name, cube_mesh)
    target.objects.link(obj)
    obj.location = center
    obj.scale = size
    obj.data = cube_mesh
    # Object-linked material permits shared geometry with different clay values.
    if not obj.data.materials:
        obj.data.materials.append(mat["Clay_Walls"])
    obj.material_slots[0].link = "OBJECT"
    obj.material_slots[0].material = mat[material]
    if shell:
        shells.append(obj)
    if slab:
        slabs.append(obj)
    return obj

def wall(name, axis, fixed, a0, a1, z0, z1, target, openings=(), thick=.25, shell=False):
    # Wall caps belong inside the 240 mm slab, rather than coplanar with its walkable top.
    for floor_z in [4.2,7.4,10.6,13.8]:
        if abs(z1-floor_z)<.0001:
            z1=floor_z-.22
    stops = sorted(set([a0, a1] + [max(a0, min(a1, v)) for opening in openings for v in opening[:2]]))
    heights = sorted(set([z0, z1] + [max(z0, min(z1, v)) for opening in openings for v in opening[2:]]))
    for left, right in zip(stops, stops[1:]):
        for low, high in zip(heights, heights[1:]):
            a, z = (left+right)/2, (low+high)/2
            if any(o[0] < a < o[1] and o[2] < z < o[3] for o in openings):
                continue
            center = (a, fixed, z) if axis == "X" else (fixed, a, z)
            size = (right-left, thick, high-low) if axis == "X" else (thick, right-left, high-low)
            box(name, center, size, target, shell=shell)

def floor_slab(level, z, opening=True):
    group = levels[level]
    if opening:
        # Continuous slab around the stair opening, with no slab across either flight.
        for name, x0, x1, y0, y1 in [
            ("Slab_West",-12,-2.4,0,18), ("Slab_East",2.4,12,0,18),
            ("Slab_Front",-2.4,2.4,0,11.1), ("Slab_Rear",-2.4,2.4,16.4,18)]:
            box(name, ((x0+x1)/2,(y0+y1)/2,z-.12), (x1-x0,y1-y0,.24), group, "Clay_Slabs", slab=True)
    else:
        box("Ground_Slab", (0,9,z-.12), (24,18,.24), group, "Clay_Slabs", slab=True)

def rail(name, a, b, target):
    a, b = Vector(a), Vector(b)
    mid = (a+b)/2
    obj = box(name, mid, (.055,.055,(b-a).length), target, "Clay_Rails")
    obj.rotation_euler = (b-a).to_track_quat("Z","Y").to_euler()
    if name.startswith("Balcony"):
        shells.append(obj)

def handrail(name, x, ya, yb, za, zb, target):
    rail(name, (x,ya,za+1.05), (x,yb,zb+1.05), target)
    for t in [0,.25,.5,.75,1]:
        y, z = ya+(yb-ya)*t, za+(zb-za)*t
        rail(name+"_Post", (x,y,z), (x,y,z+1.05), target)

def framed_opening(name,axis,fixed,a,b,z0,z1,target,balcony=False,shell=False,outward=-1,open_door=False):
    """Actual empty aperture with trim, sill, lintel and sliding clay glazing."""
    def part(label,ac,yoffset,zc,aw,depth,zh,material):
        center=(ac,fixed+yoffset,zc) if axis=="X" else (fixed+yoffset,ac,zc)
        size=(aw,depth,zh) if axis=="X" else (depth,aw,zh)
        return box(name+label,center,size,target,material,shell=shell)
    width=b-a
    for edge in [a,b]:
        part("_Jamb",edge,outward*.10,(z0+z1)/2,.11,.16,z1-z0+.12,"Clay_Trim")
    part("_Head",(a+b)/2,outward*.12,z1+.06,width+.2,.21,.12,"Clay_Trim")
    part("_Sill",(a+b)/2,outward*.17,z0+.015,width+.25,.34,.10,"Clay_Trim")
    part("_LintelHood",(a+b)/2,outward*.24,z1+.20,width+.48,.50,.16,"Clay_Trim")
    if open_door:
        return
    if balcony:
        # One open sliding leaf gives access to the balcony, rather than a solid glass barrier.
        part("_SlidingLeaf",(a+3*b)/4,0,(z0+z1)/2,width/2,.035,z1-z0,"Clay_Glass")
        part("_LeafEdge",(a+b)/2,0,(z0+z1)/2,.055,.065,z1-z0,"Clay_Rails")
    else:
        part("_Glazing",(a+b)/2,0,(z0+z1)/2,width-.05,.035,z1-z0-.05,"Clay_Glass")
        part("_Mullion",(a+b)/2,outward*.025,(z0+z1)/2,.055,.075,z1-z0,"Clay_Rails")

def front_band(name,z,height,depth,target):
    box(name,(0,-depth/2+.03,z),(24.3,depth,height),target,"Clay_Trim",shell=True)

def balcony_bay(name,x,z,target,canopy=False):
    # The concept uses broad bays, a solid low parapet, two horizontal rails and side returns.
    box(name+"_Slab",(x,-.90,z-.12),(4.4,1.95,.24),target,"Clay_Trim",shell=True)
    box(name+"_Apron",(x,-1.83,z+.22),(4.4,.18,.60),target,"Clay_Walls",shell=True)
    box(name+"_ApronCap",(x,-1.83,z+.54),(4.5,.24,.10),target,"Clay_Trim",shell=True)
    for edge in [x-2.12,x+2.12]:
        box(name+"_SideReturn",(edge,-.92,z+.22),(.18,1.83,.60),target,"Clay_Walls",shell=True)
        for yy in [-1.83,-.18]:
            box(name+"_Post",(edge,yy,z+.80),(.075,.075,.60),target,"Clay_Rails",shell=True)
        for zz in [.78,1.06]:
            rail("Balcony_SideRail",(edge,-1.83,z+zz),(edge,-.12,z+zz),target)
    for zz in [.78,1.06]:
        rail("Balcony_FrontRail",(x-2.12,-1.83,z+zz),(x+2.12,-1.83,z+zz),target)
    if canopy:
        box(name+"_Canopy",(x,-.90,z+2.78),(4.65,2.05,.20),target,"Clay_Trim",shell=True)
    # Solid buttresses below the slab visually match the reference's concrete brackets.
    for edge in [x-1.9,x+1.9]:
        box(name+"_Bracket",(edge,-.38,z-.36),(.28,.8,.50),target,"Clay_Trim",shell=True)

heights = [0,4.2,7.4,10.6,13.8]
stairs = []
for level, base in enumerate(heights[:-1]):
    rise = heights[level+1]-base
    steps = 12 if level == 0 else 10
    tread = 3.36/steps
    riser = rise/(steps*2)
    target = levels[level]
    for step in range(steps):
        z = base+(step+1)*riser
        y = 11.1+(step+.5)*tread
        box(f"Stair_L{level}_FlightA_{step+1:02}", (-1.25,y,z-.09), (2.3,tread+.008,.18), target, "Clay_Structure")
        z2 = base+rise/2+(step+1)*riser
        y2 = 14.46-(step+.5)*tread
        box(f"Stair_L{level}_FlightB_{step+1:02}", (1.25,y2,z2-.09), (2.3,tread+.008,.18), target, "Clay_Structure")
    box(f"Stair_L{level}_HalfLanding", (0,15.43,base+rise/2-.12), (4.8,1.96,.24), target, "Clay_Structure")
    handrail("FlightA_Handrail", -.15,11.1,14.46,base,base+rise/2,target)
    handrail("FlightB_Handrail", .15,14.46,11.1,base+rise/2,base+rise,target)
    handrail("FlightA_OuterRail", -2.14,11.1,14.46,base,base+rise/2,target)
    handrail("FlightB_OuterRail", 2.14,14.46,11.1,base+rise/2,base+rise,target)
    rail("HalfLanding_Guard",(-2.25,16.32,base+rise/2+1.05),(2.25,16.32,base+rise/2+1.05),target)
    # Guarded top landing, with clear openings at the two flights.
    if level > 0:
        rail("Landing_Guard",(-.22,11.06,base+1.05),(.22,11.06,base+1.05),target)
    stairs.append({"level":level,"rise":round(rise,3),"risers":steps*2,"riser":round(riser,4),
                   "tread":round(tread,4),"flight_width":2.175,"tread_mesh_width":2.3,"opening":[-2.4,2.4,11.1,16.4]})

# Ground floor envelope and four independently enclosed shops.
floor_slab(0,0,False)
shop_spans = [(-11.875,-6.6),(-6.35,-1.35),(1.35,6.35),(6.6,11.875)]
front_holes = [(a+.15,b-.15,0,3.05) for a,b in shop_spans] + [(-.95,.95,0,2.7)]
wall("Ground_StreetFacade","X",0,-12,12,0,4.2,levels[0],front_holes,shell=True)
wall("Ground_Back","X",18,-12,12,0,4.2,levels[0])
for x in [-12,12]:
    side_holes=[(y-.65,y+.65,1.35,2.75) for y in [4,14]]
    wall("Ground_Side","Y",x,0,18,0,4.2,levels[0],side_holes)
    for a,b,low,high in side_holes:
        framed_opening("Ground_SideWindow","Y",x,a,b,low,high,levels[0],outward=1 if x>0 else -1)
for x in [-6.475,-1.225,1.225,6.475]:
    # The central corridor has a full-height solid wall on both sides.
    wall("Shop_PartyWall","Y",x,.12,9,0,4.2,levels[0])
# Stockroom partitions and controlled rear doors to the shared service corridor.
for index,(a,b) in enumerate(shop_spans,1):
    mid=(a+b)/2
    wall(f"Shop{index}_StockroomWall","X",6.5,a,b,0,4.2,levels[0],[(mid-.55,mid+.55,0,2.3)],thick=.16)
    wall(f"Shop{index}_RearWall","X",9,a,b,0,4.2,levels[0],[(mid-.55,mid+.55,0,2.3)])
    # A recessed framed shopfront. Most of the frontage is glazed, with one controlled doorway.
    door = a+1.0
    box(f"Shop{index}_Fascia",(mid,-.13,3.43),(b-a,.35,.65),levels[0],"Clay_Structure",shell=True)
    box(f"Shop{index}_ShutterHousing",(mid,.10,3.12),(b-a-.2,.35,.25),levels[0],"Clay_Fixtures",shell=True)
    for x in [a+.15,door-.64,door+.64,b-.15]:
        box(f"Shop{index}_FrontFrame",(x,.20,1.48),(.065,.12,2.96),levels[0],"Clay_Rails",shell=True)
    glass_start=door+.68
    if b-.2 > glass_start:
        box(f"Shop{index}_Glazing",((glass_start+b-.2)/2,.20,1.48),(b-.2-glass_start,.035,2.9),levels[0],"Clay_Glass",shell=True)
        box(f"Shop{index}_Sill",((glass_start+b-.2)/2,.20,.36),(b-.2-glass_start,.16,.72),levels[0],"Clay_Structure",shell=True)
    # A shutter is partially lowered above the clear opening, with simple rib geometry.
    box(f"Shop{index}_ShutterSheet",(mid,.13,2.83),(b-a-.3,.055,.44),levels[0],"Clay_Fixtures",shell=True)
    for z in [2.65,2.73,2.81,2.89,2.97]:
        box(f"Shop{index}_ShutterSlat",(mid,.10,z),(b-a-.3,.06,.055),levels[0],"Clay_Fixtures",shell=True)
    box(f"Shop{index}_Counter",(b-.70,3.25,.48),(.8,2.7,.96),levels[0],"Clay_Fixtures")
    for side_x in [a+.28,b-.28]:
        for z in [.3,.85,1.4,1.95]:
            box(f"Shop{index}_Shelf",(side_x,4.6,z),(.42,2.8,.07),levels[0],"Clay_Fixtures")
    for offset in [-1.5,1.4]:
        box(f"Shop{index}_Stock",(mid+offset,7.75,.45),(.8,.9,.9),levels[0],"Clay_Fixtures")
# The rear corridor remains connected to the central entrance and stair landing.
wall("Service_BackWall","X",10.8,-12,-2.4,0,4.2,levels[0],[(-7.1,-6,0,2.3)])
wall("Service_BackWall","X",10.8,2.4,12,0,4.2,levels[0],[(6,7.1,0,2.3)])
for x in [-2.4,2.4]:
    wall("StairCore_Ground","Y",x,10.8,18,0,4.2,levels[0])
box("Entry_Canopy",(0,-.65,2.95),(2.5,1.35,.18),levels[0],"Clay_Structure",shell=True)
for x in [-11.93,-6.475,-1.225,1.225,6.475,11.93]:
    box("Shop_StonePier",(x,-.15,1.97),(.48,.56,3.94),levels[0],"Clay_Walls",shell=True)
    box("Shop_PierBase",(x,-.17,.17),(.65,.63,.34),levels[0],"Clay_Trim",shell=True)
    box("Shop_PierCapital",(x,-.18,3.63),(.66,.66,.27),levels[0],"Clay_Trim",shell=True)
front_band("Shop_Entablature",3.95,.32,.52,levels[0])
for x in [-1.34,1.34]:
    box("Entry_DoorSurround",(x,-.40,1.6),(.22,.55,3.2),levels[0],"Clay_Trim",shell=True)
box("Entry_Lintel",(0,-.46,3.2),(3.12,.65,.28),levels[0],"Clay_Trim",shell=True)

# Upper levels have two front and two rear units off a central/T-shaped shared corridor.
def furnish_unit(prefix,x0,x1,y0,y1,z,target):
    width=x1-x0
    # An interior distribution passage down one side keeps every room connected.
    hall_x=x1-1.45
    split=y0+(y1-y0)*.56
    wall(prefix+"_RoomPartition","X",split,x0,hall_x,z,z+2.96,target,
         [(hall_x-1.12,hall_x-.12,z,z+2.25)],thick=.13)
    bath_y=y1-2.15
    wall(prefix+"_Bathroom","X",bath_y,x0,x0+2.25,z,z+2.96,target,
         [(x0+.75,x0+1.65,z,z+2.2)],thick=.13)
    wall(prefix+"_BathroomSide","Y",x0+2.25,bath_y,y1,z,z+2.96,target,thick=.13)
    box(prefix+"_Bed",(x0+width*.48,min(y1-1.4,split+1.55),z+.30),(1.6,2,.6),target,"Clay_Fixtures")
    box(prefix+"_Pillow",(x0+width*.48,min(y1-1.4,split+1.55)+.7,z+.67),(1.2,.42,.13),target,"Clay_Slabs")
    box(prefix+"_Sofa",(x0+.75,y0+2.1,z+.40),(.85,2.2,.8),target,"Clay_Fixtures")
    box(prefix+"_Table",(x0+width*.48,y0+2.1,z+.36),(1.35,.75,.72),target,"Clay_Fixtures")
    box(prefix+"_Kitchen",(x1-.48,y0+2.0,z+.46),(.65,2.5,.92),target,"Clay_Fixtures")
    box(prefix+"_Basin",(x0+.5,y1-.55,z+.45),(.65,.55,.9),target,"Clay_Fixtures")

for level in range(1,4):
    z=heights[level]
    target=levels[level]
    floor_slab(level,z)
    # Street window openings, all cut through walls with real sill/head thickness.
    windows=[(x-(1.15 if abs(x)==8.8 else .9),x+(1.15 if abs(x)==8.8 else .9),
              z if abs(x)==8.8 else z+.85,z+2.4) for x in [-8.8,-3.7,3.7,8.8]]
    wall("Upper_StreetFacade","X",0,-12,12,z,z+3.2,target,windows,shell=True)
    for index,(a,b,low,high) in enumerate(windows):
        framed_opening(f"L{level}_StreetWindow{index}","X",0,a,b,low,high,target,balcony=index in [0,3],shell=True)
    front_band("Residential_FloorBand",z+.04,.20,.32,target)
    for x in [-12,12]:
        wall("Upper_Side","Y",x,0,18,z,z+3.2,target,
             [(y-.7,y+.7,z+.9,z+2.35) for y in [3,7,12,16]])
        for y in [3,7,12,16]:
            framed_opening(f"L{level}_SideWindow","Y",x,y-.7,y+.7,z+.9,z+2.35,target,outward=1 if x>0 else -1)
        box("Side_FloorBand",(x,9,z+.04),(.34,18.25,.20),target,"Clay_Trim")
    wall("Upper_Back","X",18,-12,12,z,z+3.2,target,
         [(x-.7,x+.7,z+.9,z+2.35) for x in [-9,-5,5,9]])
    # Front apartments open to the 2.2m central hall.
    for x in [-1.225,1.225]:
        wall("FrontUnit_CorridorWall","Y",x,.12,9,z,z+3.2,target,[(4.0,5.15,z,z+2.3)])
    for a,b in [(-12,-1.1),(1.1,12)]:
        wall("FrontUnit_RearWall","X",9,a,b,z,z+3.2,target)
    # Rear apartment entries face the 1.8m T corridor.
    for a,b,door in [(-12,-2.4,-7),(2.4,12,6)]:
        wall("RearUnit_CorridorWall","X",10.8,a,b,z,z+3.2,target,[(door,door+1.15,z,z+2.3)])
    for x in [-2.4,2.4]:
        wall("StairCore_Wall","Y",x,10.8,18,z,z+3.2,target)
    for prefix,x0,x1,y0,y1 in [
        ("FrontWest",-11.875,-1.35,.125,8.875),("FrontEast",1.35,11.875,.125,8.875),
        ("RearWest",-11.875,-2.525,10.925,17.875),("RearEast",2.525,11.875,10.925,17.875)]:
        furnish_unit(f"L{level}_{prefix}",x0,x1,y0,y1,z,target)
    for x in [-8.8,8.8]:
        balcony_bay(f"L{level}_Balcony",x,z,target,canopy=level==3)
    for x in [-11.93,-6.45,6.45,11.93]:
        box("Facade_ShallowPilaster",(x,-.11,z+1.6),(.26,.12,3.2),target,"Clay_Walls",shell=True)

floor_slab(4,13.8)
for x in [-12,12]:
    wall("Roof_Parapet","Y",x,0,18,13.8,14.9,levels[4])
for y in [0,18]:
    wall("Roof_Parapet","X",y,-12,12,13.8,14.9,levels[4],shell=y==0)
    box("Roof_Coping_FrontBack",(0,y,14.95),(24.4,.46,.16),levels[4],"Clay_Trim",shell=y==0)
for x in [-12,12]:
    box("Roof_Coping_Side",(x,9,14.95),(.46,18,.16),levels[4],"Clay_Trim")
    for y in [0,6,12,18]:
        box("Roof_ParapetPier",(x,y,14.4),(.48,.48,1.2),levels[4],"Clay_Walls",shell=y==0)
        box("Roof_PierCap",(x,y,15.06),(.65,.65,.17),levels[4],"Clay_Trim",shell=y==0)
for x in [-6.45,6.45]:
    box("Roof_FrontPier",(x,0,14.4),(.42,.43,1.2),levels[4],"Clay_Walls",shell=True)
    box("Roof_FrontPierCap",(x,0,15.06),(.6,.59,.17),levels[4],"Clay_Trim",shell=True)
front_band("Roof_Cornice",13.77,.24,.50,levels[4])
for x in [-2.6,2.6]:
    wall("Roof_StairHead_Side","Y",x,9.5,18,13.8,16.5,levels[4])
wall("Roof_StairHead_Back","X",18,-2.6,2.6,13.8,16.5,levels[4])
wall("Roof_StairHead_Entry","X",9.5,-2.6,2.6,13.8,16.5,levels[4],[(-.7,.7,13.8,16.1)])
box("Roof_StairHead_Roof",(0,13.75,16.61),(5.5,8.7,.22),levels[4],"Clay_Slabs",slab=True)
box("Roof_Head_Cornice",(0,9.42,16.52),(5.7,.42,.26),levels[4],"Clay_Trim")
framed_opening("RoofHead_Door","X",9.5,-.7,.7,13.8,16.1,levels[4],open_door=True)
box("Review_Pavement",(0,-1.5,-.20),(30,3,.18),context,"Clay_Structure")
box("Review_Ground",(0,8,-.39),(70,70,.20),context,"Clay_Ground")

# Actual scene copy imported separately and kept hidden in the default presentation.
source=OUT/"current_building.obj"
if not source.exists():
    raise RuntimeError("Export the current Unity building before building this approval scene.")
before=set(bpy.data.objects)
bpy.ops.wm.obj_import(filepath=str(source), forward_axis="Y", up_axis="Z")
reference_objects=[obj for obj in bpy.data.objects if obj not in before]
for obj in reference_objects:
    for linked in list(obj.users_collection):
        linked.objects.unlink(obj)
    reference.objects.link(obj)
    obj.data.materials.clear()
    obj.data.materials.append(mat["Clay_Reference"])
reference.hide_render=True
reference.hide_viewport=True
concept_path=OUT/"concept_reference.png"
if concept_path.exists():
    concept_image=bpy.data.images.load(str(concept_path))
    concept_image.pack()
    concept_ref=bpy.data.objects.new("Generated_Concept_Reference",None)
    reference.objects.link(concept_ref)
    concept_ref.empty_display_type="IMAGE"
    concept_ref.data=concept_image
    concept_ref.empty_display_size=24
    concept_ref.location=(0,25,10)
    concept_ref.hide_render=True

cameras=collection("04_REVIEW_CAMERAS")
def camera(name,location,look,ortho=None):
    obj=bpy.data.objects.new(name,bpy.data.cameras.new(name))
    cameras.objects.link(obj)
    obj.location=location
    obj.rotation_euler=(Vector(look)-obj.location).to_track_quat("-Z","Y").to_euler()
    obj.data.lens=28
    obj.data.clip_start=.06
    obj.data.clip_end=500
    if ortho:
        obj.data.type="ORTHO"
        obj.data.ortho_scale=ortho
    return obj

exterior=camera("Exterior",(-29,-42,15),(0,5,7.2))
exterior.data.lens=43
section=camera("Cutaway",(0,-49,27),(0,8,7),44)
ground_plan=camera("Ground_Floor_Plan",(0,9,47),(0,9,0),36)
upper_plan=camera("Upper_Floor_Plan",(0,9,47),(0,9,4.2),36)
walk=camera("Walkthrough",(0,-9,1.7),(0,5,1.7))
sourcecam=camera("Current_Building_Copy",(-38,-28,25),(0,0,7),56)
scene.camera=exterior
# Continuous route through a shop, service corridor, both stair flights and an apartment.
route=[
    (0, (-26,-30,16),(0,8,7)),
    (4, (0,-12,1.7),(0,5,1.7)),
    (7, (-10.875,-1,1.7),(-10.875,5,1.7)),
    (8, (-10.875,1.1,1.7),(-9.2375,6,1.7)),
    (10,(-9.2375,5.8,1.7),(-9.2375,8.5,1.7)),
    (12,(-9.2375,7.6,1.7),(-9.2375,9.8,1.7)),
    (15,(-9.2375,9.8,1.7),(0,9.8,1.7)),
    (16.3,(-7,9.8,1.7),(0,9.8,1.7)),
    (18,(0,9.8,1.7),(-1.1,11.3,1.7)),
    (20,(-1.1,11.15,1.7),(-1.1,14.4,3.8)),
    (23,(-1.1,14.7,3.8),(1.1,15.2,3.8)),
    (25,(1.1,14.45,3.8),(1.1,11.1,5.9)),
    (28,(1.1,10.5,5.9),(0,6.5,5.9)),
    (31,(0,4.6,5.9),(-4.0,4.6,5.9)),
    (34,(-4.5,4.6,5.9),(-8,2.2,5.9)),
]
# Keep linear interpolation to avoid camera overshoot through walls.
walk.rotation_mode="QUATERNION"
previous_rotation=None
for seconds,at,look in route:
    frame=round(seconds*12)+1
    walk.location=at
    rotation=(Vector(look)-Vector(at)).to_track_quat("-Z","Y")
    if previous_rotation is not None and previous_rotation.dot(rotation) < 0:
        rotation.negate()
    walk.rotation_quaternion=rotation
    previous_rotation=rotation.copy()
    walk.keyframe_insert(data_path="location",frame=frame)
    walk.keyframe_insert(data_path="rotation_quaternion",frame=frame)
action=walk.animation_data.action
for layer in action.layers:
    for strip in layer.strips:
        for bag in strip.channelbags:
            for curve in bag.fcurves:
                for point in curve.keyframe_points:
                    point.interpolation="LINEAR"
orbit=camera("Exterior_Pan",(-29,-42,15),(0,5,7.2))
orbit.data.lens=43
orbit.rotation_mode="QUATERNION"
for frame,position in [(1,(-29,-42,15)),(37,(0,-48,15)),(73,(29,-42,15))]:
    orbit.location=position
    orbit.rotation_quaternion=(Vector((0,5,7.2))-Vector(position)).to_track_quat("-Z","Y")
    orbit.keyframe_insert(data_path="location",frame=frame)
    orbit.keyframe_insert(data_path="rotation_quaternion",frame=frame)
for layer in orbit.animation_data.action.layers:
    for strip in layer.strips:
        for bag in strip.channelbags:
            for curve in bag.fcurves:
                for point in curve.keyframe_points:
                    point.interpolation="LINEAR"
scene.frame_start=1
scene.frame_end=409
scene.frame_set(1)
scene.camera=exterior

# Structural assertions tied to the dimensions in this model.
assert len(shop_spans)==4 and len(stairs)==4
assert all(.14 <= stair["riser"] <= .19 for stair in stairs)
assert all(stair["flight_width"] >= 1.6 for stair in stairs)
assert all(11.1+3.36 <= 16.4 for stair in stairs)
report={
    "purpose":"Untextured architectural game prototype for approval, not a construction design.",
    "footprint_metres":[24,18],
    "occupied_levels":4,
    "shops":4,
    "apartments_per_upper_level":4,
    "upper_levels":3,
    "animation_frames":409,
    "animation_fps":12,
    "central_corridor_width_metres":2.2,
    "rear_cross_corridor_clear_width_metres":1.55,
    "stairs":stairs,
    "source_reference_objects":len(reference_objects),
    "revision":2,
    "reference_features":["Broad corner balconies with solid aprons and horizontal rails",
        "Window surrounds, sills and lintel hoods", "Shop piers, capitals and entry surround",
        "Floor bands, roof coping and parapet piers", "Neutral white clay presentation"],
    "notes":[
        "Original Unity copy is in a hidden collection, including source geometry rather than regenerated geometry.",
        "Shopfront openings have full-height partitions, back rooms and solid floor slabs overhead.",
        "Stair slab openings are retained at every upper level and the roof.",
        "Only neutral clay materials are used. Fixtures are blockout furnishings.",
        "Unity collision, navigation and lighting integration follow approval."
    ]
}
(OUT/"structure_report.json").write_text(json.dumps(report,indent=2))
print("BUILDING_GEOMETRY_COMPLETE",str(OUT/"DesertMixedUse_Approval.blend"),flush=True)

def render(name,cam):
    scene.camera=cam
    scene.render.filepath=str(OUT/(name+".png"))
    bpy.ops.render.render(write_still=True)

render("01_exterior",exterior)
# Architectural section hides the street facade and roof, retaining the actual floor slabs.
for obj in shells:
    obj.hide_render=True
levels[4].hide_render=True
render("02_cutaway",section)
for obj in shells:
    obj.hide_render=False
levels[4].hide_render=False
# Floor-plan cameras isolate a single level.
for index,group in enumerate(levels):
    group.hide_render=index!=0
render("03_ground_plan",ground_plan)
for index,group in enumerate(levels):
    group.hide_render=index!=1
render("04_upper_plan",upper_plan)
for group in levels:
    group.hide_render=False
proposal.hide_render=True
reference.hide_render=False
reference.hide_viewport=False
render("00_current_unity_copy",sourcecam)
reference.hide_render=True
reference.hide_viewport=True
proposal.hide_render=False
roof_camera=camera("Roof_Terrace",(19,-5,32),(0,10,13.8),40)
render("05_roof",roof_camera)
scene.camera=exterior

# Isolate the connected stair geometry for an additional structural inspection.
stairs_camera=camera("Stair_Core_Section",(8,0,13),(0,13.5,7),34)
stair_names=("Stair_L","FlightA","FlightB","HalfLanding","Landing_Guard")
for obj in proposal.all_objects:
    obj.hide_render=not obj.name.startswith(stair_names)
render("06_stair_core",stairs_camera)
for obj in proposal.all_objects:
    obj.hide_render=False

ceiling_cam=camera("Shop_Ceiling_Proof",(-9.2,1.8,1.65),(-9.2,7.5,2.95))
render("07_shop_ceiling",ceiling_cam)
ceiling_cam=camera("Top_Floor_Ceiling_Proof",(-2.5,1,12.1),(-9,5,12.6))
ceiling_cam.data.lens=24
render("08_top_floor_ceiling",ceiling_cam)
front_cam=camera("Reference_Front",(-5,-42,12),(0,5,7.4))
front_cam.data.lens=43
render("09_front_detail",front_cam)

# Check the camera's continuous eye path against every solid blockout component.
scene.frame_set(1)
solid_boxes=[(obj.name,obj.matrix_world.inverted()) for obj in proposal.all_objects
             if obj.type=="MESH" and obj.data==cube_mesh]
collisions=[]
for frame in range(1,410,3):
    scene.frame_set(frame)
    eye=walk.location
    for name,inverse in solid_boxes:
        point=inverse @ eye
        if all(-.499 < value < .499 for value in point):
            collisions.append((frame,name))
            break
report["camera_eye_intersections"]=collisions
(OUT/"structure_report.json").write_text(json.dumps(report,indent=2))
if collisions:
    raise RuntimeError(f"Walkthrough camera intersects geometry: {collisions[:12]}")
sys.path.insert(0,str(Path(__file__).parent))
from audit_desert_building import audit_structure
report["coverage_audit"]=audit_structure(proposal,slabs,heights,OUT)
(OUT/"structure_report.json").write_text(json.dumps(report,indent=2))
scene.frame_set(1)
scene.camera=exterior

# Persist the complete model and animation, leaving all actual walls and slabs present.
for filename in ["README.txt","concept_design_brief.txt"]:
    if (OUT/filename).exists():
        bpy.data.texts.load(str(OUT/filename))
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=="VIEW_3D":
            area.spaces.active.region_3d.view_perspective="CAMERA"
            area.spaces.active.shading.type="SOLID"
            area.spaces.active.shading.light="STUDIO"
            area.spaces.active.shading.color_type="MATERIAL"
            area.spaces.active.shading.studio_light="paint.sl"
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"DesertMixedUse_Approval.blend"))
print("STILLS_COMPLETE",flush=True)
if "--video" in sys.argv:
    import render_desert_review
sys.stdout.flush()
os._exit(0)
