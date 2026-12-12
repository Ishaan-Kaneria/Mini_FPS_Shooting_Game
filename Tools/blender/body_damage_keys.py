"""Author bounded limb damage and flex shapes on the soldier and its uniform.
Run Blender in background with --python Tools/blender/body_damage_keys.py.
Unity transfers these shapes onto its original meshes with FPSKitGruntTest.Bake.
"""
import math
import os
import sys
from pathlib import Path

import bpy
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(root / "Assets/Characters/HumanSoldier/Human_Soldier.fbx"), use_anim=False)
rig = next(obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
meshes = [obj for obj in bpy.context.scene.objects if obj.type == "MESH" and obj.name in ("Human_Body", "Outfit_Worksuit")]
regions = {
    "LeftArm": ("LeftArm", "LeftForeArm"),
    "RightArm": ("RightArm", "RightForeArm"),
    "LeftLeg": ("LeftUpLeg", "LeftLeg"),
    "RightLeg": ("RightUpLeg", "RightLeg"),
}
for mesh in meshes:
    mesh.shape_key_add(name="Basis")
    world = mesh.matrix_world
    inverse = world.to_3x3().inverted()
    for region, (upper, lower) in regions.items():
        bone = rig.data.bones["mixamorig:" + upper]
        start = rig.matrix_world @ bone.head_local
        end = rig.matrix_world @ bone.tail_local
        axis = (end - start).normalized()
        length = (end - start).length
        groups = {group.index for group in mesh.vertex_groups if group.name in ("mixamorig:" + upper, "mixamorig:" + lower)}
        injury = mesh.shape_key_add(name="Damage_" + region, from_mix=False)
        flex = mesh.shape_key_add(name="Flex_" + region, from_mix=False)
        maximum = 0.0
        for vertex in mesh.data.vertices:
            weight = min(1.0, sum(group.weight for group in vertex.groups if group.group in groups))
            point = world @ vertex.co
            along = (point - start).dot(axis)
            radial = point - (start + axis * along)
            if radial.length < 0.00001:
                continue
            envelope = math.exp(-((along - length * 0.55) / max(0.03, length * 0.35)) ** 2)
            direction = radial.normalized()
            # A shallow persistent asymmetry. Clothing follows the same world-space field.
            displacement = direction * (0.008 * envelope * weight)
            injury.data[vertex.index].co = mesh.data.shape_keys.reference_key.data[vertex.index].co + inverse @ displacement
            flex.data[vertex.index].co = mesh.data.shape_keys.reference_key.data[vertex.index].co + inverse @ (direction * (0.006 * envelope * weight))
            maximum = max(maximum, displacement.length)
        print(f"BODY_SHAPE {mesh.name} {region} maximum {maximum * 1000:.2f} mm", flush=True)
bpy.ops.object.select_all(action="DESELECT")
for obj in meshes + [rig]:
    obj.select_set(True)
output = root / "Assets/Models/Enemy/Human_Body_Damage.fbx"
bpy.ops.export_scene.fbx(filepath=str(output), use_selection=True, object_types={"ARMATURE", "MESH"},
                         add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=False,
                         axis_forward="-Z", axis_up="Y")
print(f"BODY_EXPORT {output}", flush=True)
sys.stdout.flush()
os._exit(0)
