DESERT ARENA — PAINTED MIDDLE EASTERN MATERIAL REVIEW

Open DesertMixedUse_Textured.blend for the editable model with packed textures.
The latest art direction is peach and cream painted walls with blue-green
metalwork, based on the user's selected Middle Eastern neighbourhood direction.

EXTERIOR IDENTITY
Peach main body, sun-faded upper paint, cream cornices and balcony aprons,
blue-green shutters, frames and rails. Four individually coloured fictional
Arabic/English shop signs provide distinct retail fronts. The signs use shaped
Arabic text and are original graphics. They do not copy an existing shop brand.
AC units, brackets and conduit provide everyday exterior detail. A photographed
clear-sky environment supplies lighting and glass reflections. A review-only
asphalt road places the storefront against a street rather than an empty sand
plane. The road and lighting are separate from the actual building asset.

INTERIOR SURFACES
Photographic plaster, painted ceilings, ceramic apartment floors, terrazzo shop
floors, worn timber joinery, fabric bedding and concrete stairs/terrace. Shops
have ivory upper walls and distinct coloured lower paint bands. Corridors have
painted lower bands. Furnishings use the project's photo-textured sofa, table,
crate and bottle assets, with repeated geometry shared between copies. Small
props were reduced to approximately 2,600 triangles where practical. Added
finish details include skirting, cabinet panels, worktops, handles and lights.

STRUCTURE AND VALIDATION
The approved walls, slab meshes, rooms, stairs and roof retain the approved layout. Added decoration is separate. Original furniture
blocks replaced by detailed props are hidden. Structural meshes stay visible.
The final floor_ceiling_audit.json records sampled coverage checks against actual
mesh faces. Cutaway cameras are inspection tools; the complete model is intact.

REFERENCES AND MAPS
reference_sources.txt links real building and photographic material references.
Surface scans are existing project assets. Photographs of buildings were used
for art direction, not copied onto wall geometry. All texture images used by the
editable .blend are packed. Material colour, roughness and normal parameters are
recorded in material_manifest.json. Albedo is sRGB; normals/masks are linear.
UV coordinates use physical repeat sizes rather than stretching each wall piece.

SCOPE
This is a Blender material approval version. The Unity town is unchanged.
Unity URP material conversion, batching/LODs, lighting and gameplay integration
remain a later step. Interiors now have material and furnishing detail, but this
is not a final bespoke retail inventory or a fully populated street scene.

WALL-CAP CORRECTION
Coplanar wall caps below upper floors were recessed 220 mm into the slab zone.
All floor vertices and openings are unchanged. The embedded join removes black
bands while keeping walls joined to the ceiling underside. See wall_cap_fix in
material_manifest.json for the exact corrected object list.

DECORATIVE FINISH PASS
The latest version adds original arabesque wallpaper on apartment feature walls,
geometric painted balcony/entry accents and a side-wall feature panel, plus
patterned shop/corridor borders. Plain peach and cream surfaces remain around
the accents. Decorative textures are packed into the model. Floors, ceilings,
openings and the corrected wall-cap joins are unchanged by this pass.
Wallpaper artwork uses built-in ImageGen; the exact prompt is wallpaper_prompt.txt.
Exterior/border artwork is original deterministic geometric design.
