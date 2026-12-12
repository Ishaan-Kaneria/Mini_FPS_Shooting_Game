DESERT ARENA BUILDING — APPROVAL REVISION 2

Open DesertMixedUse_Approval.mp4 for the replacement review video.
Open DesertMixedUse_Approval.blend for the editable model and animated cameras.
The previous v1 approval video was deleted as requested.

REFERENCE MATCHING
The G+3, 24 x 18 m layout is retained. The exterior now follows the generated
concept more closely: broad corner balconies, solid balcony aprons, horizontal
rails and returns, top canopies, window surrounds and hoods, continuous floor
bands, shop piers with bases/capitals, entry surround, roof coping and parapet
piers. Paint studio lighting presents the model in neutral white clay.
No colour textures have been applied. This remains an interpretation of the
concept rather than an exact reconstruction of every image detail.

STRUCTURE CORRECTIONS
Shop stockroom and rear-wall ends now reach the outer wall faces. Interior
room partitions meet the envelope. Stair half-landings extend to the core
walls. Stair treads reach the side walls, and both sides have handrails.
Slabs are 240 mm thick. The only intentional slab opening is inside the
rear stair core. The stair head roof covers that opening at the top.
The outdoor roof terrace is intentionally uncovered.

COVERAGE AUDIT
floor_ceiling_audit.json records BVH ray checks against actual transformed
mesh faces, including floors, ceilings, stair-head roof and shop partitions.
Floor/ceiling probes use a 250 mm grid. Narrow partition junctions receive
additional horizontal probes. A negative control omits one slab only from
an audit copy and verifies that the detector identifies the missing floor.
No slabs are removed from the saved model for this control.
The audit is sampled mesh coverage, not a proof of every possible defect.
It does not replace Unity character-capsule, collider or NavMesh testing.

HOW TO REVIEW
01_exterior.png and 09_front_detail.png show the complete facade.
07_shop_ceiling.png and 08_top_floor_ceiling.png show intact interior ceilings.
02_cutaway.png deliberately hides the street facade and roof for inspection.
All actual roof, ceiling and floor meshes remain in the complete .blend.
Separate collections hold ground, three residential levels and the roof.
Hide upper-level collections to inspect the level below.
The hidden 01_CURRENT_UNITY_COPY collection holds the exported original town
block and the packed generated reference. Merged town meshes were spatially
cropped; source boundary details can be clipped or neighbouring details included.
The complete proposed geometry is in 02_PROPOSED_MIXED_USE.
Walkthrough is frames 1–409 at 12 fps. Exterior_Pan is frames 1–73.

SCOPE
This is the Blender layout approval asset. Unity town geometry has not been
replaced. Unity collision, navigation and gameplay tests follow approval.
Furniture and fixtures remain simple blockouts. Doors are open apertures;
sliding balcony doors have one open leaf. Materials are clay placeholders.

REBUILD
Tools/blender/build_desert_mixeduse_approval.py builds, audits and renders stills.
Tools/blender/render_desert_review.py renders/resumes the saved model's video cameras.
Tools/blender/package_desert_building_review.py encodes and decodes the final movie.
