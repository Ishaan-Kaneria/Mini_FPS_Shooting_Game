"""Supplied finish textures (Kesar finishing pass, 2026-12-09): one registry for every home and shop.

Each entry: the base-colour PNG on disk (never packed: the .blend and any export point at these files), whether it is a
wall or a floor finish, its real repeat size in metres (one image = `size` x `size` m) and its roughness. Materials are
Principled (metallic 0, white tint, no emission) with the image as base colour, so Workbench "Texture" preview and the
later Unity import read the same map.

UVs are world-planar in metres divided by `size`: floors use (x, y), walls use (along the wall, height above the
floor). So one floor grid runs unbroken through every connected room that shares a finish, and a wallpaper's pattern
lines up from wall to wall at the same height.
"""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
B = 'BuildingApproval'
TEX = {
    # new set (Finishes_v2): wallpapers
    'peacock_arc': (f'{B}/KesarBuildingSet_v1/Finishes_v2/PeacockArcWall_BaseColor.png', 'wall', 1.2, 0.8, 'Peacock Arc'),
    'saffron_ribbon': (f'{B}/KesarBuildingSet_v1/Finishes_v2/SaffronRibbonWall_BaseColor.png', 'wall', 1.1, 0.8, 'Saffron Ribbon'),
    'neem_silhouette': (f'{B}/KesarBuildingSet_v1/Finishes_v2/NeemSilhouetteWall_BaseColor.png', 'wall', 0.9, 0.8, 'Neem Silhouette'),
    'indigo_ikat': (f'{B}/KesarBuildingSet_v1/Finishes_v2/IndigoIkatWall_BaseColor.png', 'wall', 0.8, 0.85, 'Indigo Ikat'),
    # new set: floors
    'travertine': (f'{B}/KesarBuildingSet_v1/Finishes_v2/TravertineFloor_BaseColor.png', 'floor', 1.6, 0.5, 'Ivory Travertine'),
    'graphite_mosaic': (f'{B}/KesarBuildingSet_v1/Finishes_v2/GraphiteMosaicFloor_BaseColor.png', 'floor', 0.8, 0.45, 'Graphite Mosaic'),
    'honey_parquet': (f'{B}/KesarBuildingSet_v1/Finishes_v2/HoneyParquetFloor_BaseColor.png', 'floor', 1.0, 0.55, 'Honey Parquet'),
    'celadon_cement': (f'{B}/KesarBuildingSet_v1/Finishes_v2/CeladonCementFloor_BaseColor.png', 'floor', 1.2, 0.6, 'Celadon Cement'),
    # earlier set (Finishes_v1)
    'kota_tex': (f'{B}/KesarBuildingSet_v1/Finishes_v1/KotaFloor_BaseColor.png', 'floor', 1.2, 0.5, 'Kota Floor'),
    'oxide_tex': (f'{B}/KesarBuildingSet_v1/Finishes_v1/OxideFloor_BaseColor.png', 'floor', 1.2, 0.45, 'Oxide Floor'),
    'loom_wall': (f'{B}/KesarBuildingSet_v1/Finishes_v1/LoomWall_BaseColor.png', 'wall', 1.0, 0.85, 'Loom Wall'),
    'stepwell_wall': (f'{B}/KesarBuildingSet_v1/Finishes_v1/StepwellWall_BaseColor.png', 'wall', 1.2, 0.85, 'Stepwell Wall'),
    # Finishes_v3 (Codex, 2026-12-09): facades, plinths and porches, bathrooms, stairs, roofs, laundry cloth
    'jaipur_rose': (f'{B}/KesarBuildingSet_v1/Finishes_v3/JaipurRose_BaseColor.png', 'facade', 2.0, 0.9, 'Jaipur Rose'),
    'marigold_ochre': (f'{B}/KesarBuildingSet_v1/Finishes_v3/MarigoldOchre_BaseColor.png', 'facade', 2.0, 0.9, 'Marigold Ochre'),
    'blue_courtyard': (f'{B}/KesarBuildingSet_v1/Finishes_v3/BlueCourtyard_BaseColor.png', 'facade', 2.0, 0.9, 'Blue Courtyard'),
    'pista_facade': (f'{B}/KesarBuildingSet_v1/Finishes_v3/PistaFacade_BaseColor.png', 'facade', 2.0, 0.9, 'Pista Facade'),
    'porch_brick': (f'{B}/KesarBuildingSet_v1/Finishes_v3/PorchBrick_BaseColor.png', 'plinth', 1.1, 0.85, 'Porch Brick'),
    'basalt_plinth': (f'{B}/KesarBuildingSet_v1/Finishes_v3/BasaltPlinth_BaseColor.png', 'plinth', 1.2, 0.8, 'Basalt Plinth'),
    'bath_jade': (f'{B}/KesarBuildingSet_v1/Finishes_v3/BathJade_BaseColor.png', 'bath_wall', 1.2, 0.25, 'Bath Jade'),
    'bath_pearl': (f'{B}/KesarBuildingSet_v1/Finishes_v3/BathPearl_BaseColor.png', 'bath_wall', 0.9, 0.25, 'Bath Pearl'),
    'washroom_floor': (f'{B}/KesarBuildingSet_v1/Finishes_v3/WashroomFloor_BaseColor.png', 'floor', 1.2, 0.85, 'Washroom Floor'),
    'stair_kota': (f'{B}/KesarBuildingSet_v1/Finishes_v3/StairKota_BaseColor.png', 'stair', 1.2, 0.6, 'Stair Kota'),
    'roof_paver': (f'{B}/KesarBuildingSet_v1/Finishes_v3/RoofPaver_BaseColor.png', 'roof', 1.2, 0.85, 'Roof Paver'),
    'laundry_stripe': (f'{B}/KesarBuildingSet_v1/Finishes_v3/LaundryStripe_BaseColor.png', 'cloth', 0.6, 0.9, 'Laundry Stripe'),
    # the bungalow's approved anchors (KesarFinishes_v1)
    'monsoon_lotus': (f'{B}/KesarFinishes_v1/MonsoonLotus_BaseColor.png', 'wall', 2.0, 0.8, 'Monsoon Lotus'),
    'ivory_terrazzo': (f'{B}/KesarFinishes_v1/IvoryTerrazzo_BaseColor.png', 'floor', 2.0, 0.55, 'Ivory Terrazzo'),
}


def path(key):
    return ROOT / TEX[key][0]


def size(key):
    return TEX[key][2]


def missing():
    """Registry entries whose file is not on disk (system Python)."""
    return [k for k in TEX if not path(k).is_file()]


def material(key):
    """The shared Blender material for one finish (created once per file). Needs bpy."""
    import bpy
    name = f'FIN_{key}'
    m = bpy.data.materials.get(name)
    if m:
        return m
    p = path(key)
    if not p.is_file():
        raise SystemExit(f'finish texture missing on disk: {p}')
    img = bpy.data.images.load(str(p), check_existing=True)
    img.colorspace_settings.name = 'sRGB'
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get('Principled BSDF')
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img; tex.extension = 'REPEAT'
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Metallic'].default_value = 0.0
    bsdf.inputs['Roughness'].default_value = TEX[key][3]
    nt.nodes.active = tex
    m['finish_key'] = key; m['finish_size_m'] = TEX[key][2]
    return m


if __name__ == '__main__':
    print('missing:', missing() or 'none', '| entries:', len(TEX))
