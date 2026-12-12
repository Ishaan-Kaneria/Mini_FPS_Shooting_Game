DESERT ARENA BUILDING — APPROVAL PROTOTYPE v1

Start with DesertMixedUse_Approval.mp4. Open DesertMixedUse_Approval.blend
to inspect the editable geometry and the animated Walkthrough camera.
All dimensions are in metres. Materials are neutral clay placeholders.

SOURCE FINDINGS
The current town apartment generator builds a multi-storey exterior mass.
Apartment instances are not marked enterable, so they do not receive the
house interior generator. Shops are separate shallow inserts, approximately
3.2 m deep. They have back, side and ceiling quads, but these do not form
one coherent, thick-walled building with apartments, stairs and corridors.
This arrangement is consistent with the exposed-shell problem reported.
Runtime views of every affected shop have not been individually diagnosed.

The actual scene geometry was copied from DesertOutpost.unity into the
hidden 01_CURRENT_UNITY_COPY collection. Town meshes are merged in chunks,
so the export uses a spatial triangle selection around one apartment block.
Some boundary details and neighbouring surfaces can be clipped or included.
See current_building_source.txt for the precise source location and bounds.

PROPOSED LAYOUT
Chosen pilot footprint: 24 x 18 m. This is a redesign for approval, rather
than an exact match to the source building's footprint or floor count.
Ground floor: four shops, four stockrooms and a separate central entrance.
Three residential levels: four apartment blockouts per level.
Central hall: 2.2 m clear. Rear cross corridor: 1.55 m clear.
Rear U-stair: 1.7 m flight width, continuing from ground to accessible roof.
Ground stair: 24 risers at 175 mm. Upper stairs: 20 risers at 160 mm.
Real slab openings are modelled at each upper level and the roof.
Outer walls: 250 mm. Slabs: 240 mm. Internal partitions vary by function.
Shopfront glazing, frames, partial shutters, balconies and parapets are
included as blockout components. Interior doors remain open apertures.
Furniture, kitchen and bathroom fixtures are simple scale/layout placeholders.

BLENDER REVIEW
02_PROPOSED_MIXED_USE contains separate collections for ground, residential
levels and roof. Hide higher collections to inspect the level below.
01_CURRENT_UNITY_COPY is hidden by default. Hide the proposal and enable
the source collection to compare with the original scene geometry.
The generated concept is packed into the .blend as a hidden image reference.
04_REVIEW_CAMERAS contains exterior, cutaway, plans, roof, stair and
Walkthrough cameras. The walkthrough animation spans frames 1–409 at 12 fps.
Stills named 00–06 provide the review views without manual scene setup.
02_cutaway.png hides the street facade and roof, retaining real floor slabs.
06_stair_core.png isolates only stair components for visual review.

VALIDATION AND LIMITS
The Unity export completed successfully. Blender saved the model and
rendered the review views. Dimension assertions check the intended shop
and stair counts, riser ranges and flight widths. The sampled camera eye
path is checked against solid blockout components every three frames.
This is not a character-capsule, headroom, navigation or physics test.
The model has not replaced the current Unity buildings. Unity collider,
NavMesh, performance and gameplay testing follow layout approval.
No colour textures, final materials, baked lighting, destruction behaviour
or animated doors are included in this approval model.

APPROVAL POINTS
Review the G+3 height, exterior proportions, shop depths, corridor position,
stair arrangement and apartment density before Unity integration.

REPRODUCTION
Unity exporter: Assets/Scripts/Editor/FPSKitBuildingExport.cs
Blender generator: Tools/blender/build_desert_mixeduse_approval.py
Video encoder: Tools/blender/package_desert_building_review.py
Run the Blender generator with -- --video to render the walkthrough frames.
Then run the encoder using Tools/mocap/.venv/bin/python.
