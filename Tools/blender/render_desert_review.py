"""Render (or resume) the v2 Blender approval camera sequences from the saved model."""
import bpy
import os
import sys
from pathlib import Path

out=Path(bpy.data.filepath).parent
scene=bpy.context.scene
scene.render.resolution_x=960
scene.render.resolution_y=640
scene.render.resolution_percentage=100
scene.render.image_settings.file_format="PNG"

def complete_png(path):
    if not path.exists() or path.stat().st_size<64:
        return False
    with path.open("rb") as file:
        file.seek(-8,2)
        return file.read()==b"IEND\xaeB`\x82"

for camera_name,folder,count in [("Exterior_Pan","exterior_frames",73),("Walkthrough","walkthrough_frames",409)]:
    destination=out/folder
    destination.mkdir(exist_ok=True)
    missing=[frame for frame in range(1,count+1) if not complete_png(destination/f"frame_{frame:04}.png")]
    if not missing:
        continue
    scene.camera=bpy.data.objects[camera_name]
    scene.frame_start=min(missing)
    scene.frame_end=count
    scene.render.filepath=str(destination/"frame_")
    print("RENDER_SEQUENCE",camera_name,scene.frame_start,count,flush=True)
    bpy.ops.render.render(animation=True)
print("ALL_REVIEW_FRAMES_COMPLETE",flush=True)
sys.stdout.flush()
os._exit(0)
