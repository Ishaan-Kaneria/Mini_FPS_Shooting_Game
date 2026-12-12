"""Restore Blender's height-based wall paint to Unity Lit with a separate UV coordinate bake."""
import json
from pathlib import Path
from PIL import Image
import numpy as np

out=Path('Assets/Art/DesertMixedUse/Source')
manifest=out/'Building.json'
spec=json.loads(manifest.read_text())
source=np.fromfile(out/'Building.bytes',dtype=np.uint8)
offset=4
palette={"Blue_Green":"719795","Mint":"82A69B","Ochre":"C3A16F","Peach":"C28F76"}
stencil=Image.open('BuildingApproval/DesertMixedUse_Textures_v5/DecorTextures/interior_stencil_border_albedo.png').convert('RGB')
for material in spec['materials']:
    count=int.from_bytes(source[offset:offset+4],'little')
    offset+=4
    block=source[offset:offset+count*32].view('<f4').reshape(-1,8)
    offset+=count*32
    name=material['name']
    if not name.endswith('_Decorative_Border'):
        continue
    if name.startswith('Paint_Corridor_Band_'):
        base=float(name.split('_Band_')[1].split('_')[0])
        color='7F9A8B'
    else:
        base=0
        color=palette[name.split('Paint_Shop_')[1].split('_Band')[0]]
    w,h=1024,1024
    depth=5.0
    original=material['albedo'].removeprefix('Band_')
    albedo=Image.open(out/original).convert('RGB').resize((w, round(h*3/depth)))
    v=(np.arange(h)+.5)/h
    rows=np.mod((1-v)*depth/3+base/3,1)
    rows=np.minimum(albedo.height-1,((1-rows)*albedo.height).astype(int))
    pixels=np.asarray(albedo)[rows].copy()
    # Paint follows the underlying plaster grain so its colour field and stencil
    # remain visible without reading as disconnected flat decals.
    luminance=pixels.astype(np.float32).mean(axis=2)
    grain=np.clip(luminance/max(1,np.median(luminance)),.7,1.3)
    grain=1+(grain-1)*.55
    heights=(1-v)*depth
    lower=heights<1.12
    paint=np.array([int(color[i:i+2],16) for i in (0,2,4)])
    pixels[lower]=np.clip(grain[lower,:,None]*paint,0,255).astype(np.uint8)
    band=(heights>1.06)&(heights<1.24)
    tile=np.asarray(stencil.resize((256,int(band.sum()))))
    pixels[band]=np.clip(grain[band,:,None]*np.tile(tile,(1,4,1)),0,255).astype(np.uint8)
    fn='Band_'+original
    Image.fromarray(pixels).save(out/fn)
    material['albedo']=fn
    material['normal']=''
    block[:,7]=np.clip((block[:,1]-base)/depth,0,1)
assert offset==len(source)
(out/'Building.bytes').write_bytes(source)
manifest.write_text(json.dumps(spec,indent=2))
