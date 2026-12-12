"""Encode the Blender approval stills and walkthrough with review captions.
Run with Tools/mocap/.venv/bin/python after the Blender build --video finishes.
"""
from pathlib import Path
import json
import subprocess

import cv2
import imageio_ffmpeg
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "BuildingApproval/DesertMixedUse_v2"
FPS, WIDTH, HEIGHT = 12, 1280, 900
frames = sorted((OUT / "walkthrough_frames").glob("frame_*.png"))
exterior_frames=sorted((OUT/"exterior_frames").glob("frame_*.png"))
if len(frames) != 409:
    raise RuntimeError(f"Expected 409 complete walkthrough frames, found {len(frames)}")
if len(exterior_frames)!=73:
    raise RuntimeError(f"Expected 73 exterior frames, found {len(exterior_frames)}")

destination = OUT / "DesertMixedUse_Approval.mp4"
process = subprocess.Popen([
    imageio_ffmpeg.get_ffmpeg_exe(), "-y", "-loglevel", "error",
    "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{WIDTH}x{HEIGHT}",
    "-r", str(FPS), "-i", "pipe:0", "-an", "-c:v", "libx264",
    "-preset", "fast", "-crf", "20", "-pix_fmt", "yuv420p",
    "-movflags", "+faststart", str(destination)
], stdin=subprocess.PIPE)
count = 0

def emit(path, title, subtitle, repeats=1):
    global count
    source = cv2.imread(str(path))
    if source is None:
        raise RuntimeError(f"Missing image {path}")
    canvas = np.full((HEIGHT, WIDTH, 3), 25, dtype=np.uint8)
    # Preserve the reference image's aspect ratio as well as Blender's 16:9 frames.
    ratio = min(WIDTH/source.shape[1], (HEIGHT-100)/source.shape[0])
    image = cv2.resize(source, (round(source.shape[1]*ratio), round(source.shape[0]*ratio)), interpolation=cv2.INTER_AREA)
    x, y = (WIDTH-image.shape[1])//2, 50+(HEIGHT-100-image.shape[0])//2
    canvas[y:y+image.shape[0], x:x+image.shape[1]] = image
    cv2.putText(canvas, title, (20,33), cv2.FONT_HERSHEY_SIMPLEX, .72, (244,244,244), 1, cv2.LINE_AA)
    cv2.putText(canvas, subtitle, (20,HEIGHT-20), cv2.FONT_HERSHEY_SIMPLEX, .59, (210,210,210), 1, cv2.LINE_AA)
    for _ in range(repeats):
        process.stdin.write(canvas.tobytes())
        count += 1

chapters = [
    ("concept_reference.png", "REVISION 2 | Generated design reference", "The same G+3 layout, with facade details rebuilt to follow this reference more closely.", 3),
    ("01_exterior.png", "REVISED MODEL | Reference features", "Broad balconies, solid aprons, horizontal rails, window surrounds, shop piers and roof coping.", 4),
]
for filename,title,subtitle,seconds in chapters:
    emit(OUT/filename,title,subtitle,seconds*FPS)
for path in exterior_frames:
    emit(path,"EXTERIOR | Blender camera pan","Neutral clay materials. Four ground shops and three connected residential levels.")
for filename,title,subtitle,seconds in [
    ("09_front_detail.png","FACADE | Shopfront and balcony alignment","Shop partitions and landings now meet their surrounding walls; the layout is retained.",3),
    ("07_shop_ceiling.png","CEILING CHECK | Inside the shop","Solid floor slab overhead. No unintended floor or ceiling gaps found in the mesh coverage audit.",3),
    ("08_top_floor_ceiling.png","CEILING CHECK | Top residential floor","The roof slab closes the apartment. The outdoor roof terrace remains intentionally uncovered.",3),
    ("02_cutaway.png","SECTION VIEW | Front facade and roof hidden for inspection","This is a deliberate review cutaway. All ceilings and the roof exist in the complete model.",4),
    ("03_ground_plan.png","GROUND PLAN | Four shops and stockrooms","Separate residential entrance, shared service corridor and rear stair core.",3),
    ("04_upper_plan.png","UPPER PLAN | Four apartments per floor","Central corridor and rear cross corridor connect the rooms to the stairs.",3),
    ("06_stair_core.png","STAIR CHECK | Continuous ground-to-roof connection","Full-width half-landings close the old side gaps. Both sides of the stair flights have rails.",3),
]:
    emit(OUT/filename,title,subtitle,seconds*FPS)

for index,path in enumerate(frames):
    seconds = index/FPS
    if seconds < 7:
        subtitle="Approach the shopfront. Residential entrance is separate at the centre."
    elif seconds < 12:
        subtitle="Shop interior: full-height party walls, shelving and a rear stockroom."
    elif seconds < 18:
        subtitle="Leave the stockroom through its back door into the shared service corridor."
    elif seconds < 28:
        subtitle="Climb both flights through the slab opening to the first residential level."
    else:
        subtitle="Follow the upper corridor and enter the front-west apartment."
    emit(path,"WALKTHROUGH | Shop - corridor - stairs - apartment",subtitle)

emit(OUT/"05_roof.png", "ROOF | Accessible terrace and stair head", "Layout approval prototype. Unity collision, navigation and lighting are the next integration step.", 4*FPS)
process.stdin.close()
if process.wait() != 0:
    raise RuntimeError("Video encoding failed")

capture=cv2.VideoCapture(str(destination))
decoded=0
while True:
    ok,_=capture.read()
    if not ok:
        break
    decoded += 1
video_fps=capture.get(cv2.CAP_PROP_FPS)
capture.release()
if decoded != count:
    raise RuntimeError(f"Video decode incomplete: {decoded}/{count}")
metadata={"file":destination.name,"frames":decoded,"fps":video_fps,
          "duration_seconds":round(decoded/video_fps,3),"width":WIDTH,"height":HEIGHT}
(OUT/"video_report.json").write_text(json.dumps(metadata,indent=2))
print(json.dumps(metadata,indent=2))
