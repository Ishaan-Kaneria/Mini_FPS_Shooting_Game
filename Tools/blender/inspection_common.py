"""Shared pieces of the Kesar inspection walkthrough export (2026-12-09): clip a building's site to its own plot so
neighbours can stand side by side, write the library's in-memory textures to PNGs so the FBX carries pixels, and the
FBX export settings every walkthrough export uses (the same as export_kirana_proto.py). Needs bpy.
"""
import re
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

OUTDOOR = ('street', 'paving', 'covered', 'garden', 'court', 'void')


def clip_objects(objs, x0, x1, ymin):
    """Cuts each mesh at x = x0, x = x1 and y = ymin (world plan coordinates) and keeps only the part inside:
    the neighbour's footway, the shared street and the review context are the walkthrough's own, not each plot's."""
    n = 0
    for o in objs:
        if o.type != 'MESH':
            continue
        mw, mi = o.matrix_world, o.matrix_world.inverted()
        bm = bmesh.new(); bm.from_mesh(o.data)
        for co, no in (((x0, 0, 0), (-1, 0, 0)), ((x1, 0, 0), (1, 0, 0)), ((0, ymin, 0), (0, -1, 0))):
            p = mi @ Vector(co)
            nl = (mi.to_3x3().transposed().inverted() @ Vector(no)).normalized()   # plane normal into object space
            geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
            bmesh.ops.bisect_plane(bm, geom=geom, plane_co=p, plane_no=nl, clear_outer=True, dist=1e-5)
        bm.to_mesh(o.data); bm.free(); o.data.update()
        n += 1
    return n


def save_textures(objs, folder):
    """Writes every image the kept meshes use and that has pixels but no file on disk (the library's tints) as a PNG,
    and points the image at it; images already on disk (the finish textures) are left as they are."""
    folder.mkdir(parents=True, exist_ok=True)
    used = {m for o in objs if o.type == 'MESH' for m in o.data.materials if m}
    saved = 0
    for m in used:
        if not m.use_nodes:
            continue
        for nd in m.node_tree.nodes:
            im = getattr(nd, 'image', None)
            if nd.type != 'TEX_IMAGE' or im is None or im.get('ins_saved'):
                continue
            if im.filepath and Path(bpy.path.abspath(im.filepath)).is_file() and not im.packed_file:
                continue
            if im.size[0] == 0:
                continue
            safe = re.sub(r'[^A-Za-z0-9_.-]', '_', im.name)
            path = folder / (safe if safe.lower().endswith('.png') else safe + '.png')
            im.filepath_raw = str(path); im.file_format = 'PNG'
            im.save()
            im['ins_saved'] = 1
            saved += 1
    return saved


def export_fbx(path, objs):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    vl = {o.name for o in bpy.context.view_layer.objects}
    missing = []
    for o in objs:
        if o.name in vl:
            o.hide_set(False); o.hide_viewport = False; o.select_set(True)
        else:
            missing.append(o.name)
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH', 'EMPTY'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y',
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False,
                             path_mode='COPY', embed_textures=True, use_custom_props=False)
    return missing


def markers(link, prefix=''):
    """Four empties at the plan origin and one metre along x, y and z: Unity reads them to map plan metres onto its axes."""
    out = []
    for nm, loc in (('O', (0, 0, 0)), ('X', (1, 0, 0)), ('Y', (0, 1, 0)), ('Z', (0, 0, 1))):
        e = bpy.data.objects.new(f'{prefix}INS_{nm}', None)
        e.location = loc
        out.append(link(e))
    return out
