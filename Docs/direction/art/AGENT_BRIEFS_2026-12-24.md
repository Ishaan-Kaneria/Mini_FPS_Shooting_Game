# Art agent briefs from Ishaan, 2026-12-24 (verbatim, agents 3-8)

Keeper note: Ishaan's standing rule is no Blender, Unity, game or heavy benchmark on his laptop. Where these briefs need
Blender, each agent stops at the Blender step until the keeper confirms where Blender may run. Everything without
Blender (audits, plans, specifications, manifests, review pages) goes ahead.

## Agent 3 - Streetlights and urban furniture
Existing streetlight concepts: ConceptApproval/Streetlights_v1/index.html

TASK: Create Kesar's modular streetlight and roadside furniture asset library in Blender.
Assigned folder: EnvironmentApproval/KesarStreetlights_v1/
READ FIRST: ConceptApproval/Streetlights_v1/; ConceptApproval/Atmosphere_v1/; Docs/direction/audit/ATMOSPHERE_CLOCK_LIGHTS.md;
Docs/direction/ROADMAP_V2.md; existing Kesar road and pavement specifications.
OBJECTIVE: Create realistic, efficient streetlight models for a dusty futuristic Indian city. The atmosphere and Unity
sessions independently own the lighting behaviour and placement generator. You own the Blender assets only. Do not modify
WorldSettings.json, road generation, streetlight placement data or Unity shaders.
STREETLIGHT FAMILY: use the existing seven concept designs as references. 1 Main road streetlight. 2 Residential
streetlight. 3 Bazaar streetlight. 4 Old-city wall-mounted lantern. 5 Bridge streetlight. 6 Public square and park light.
7 Industrial streetlight.
FIRST CHECKPOINT: build the first four types. Use the proposed dimensions from the existing concept sheets unless a
physical issue requires an alternative.
STYLE: futuristic but believable; practical manufactured components; weather-resistant metal; warm grey and muted metallic
colours; subtle saffron and teal accents; appropriate traditional Indian influences in old-city fixtures; dust
accumulation and mild surface wear; maintenance access panels; mounting plates and structural connections. Avoid
excessively futuristic decorative shapes that would look out of place in Kesar.
TECHNICAL REQUIREMENTS: base pivot at ground contact; correct mounting orientation; separate emissive lens material; named
light-emitter attachment; named light direction; separate collision proxy; compatible with automated placement; shared
material library and texture atlas. Do not create individual baked lightmaps. Do not rely on a real-time shadow-casting
light for every streetlight.
PROVISIONAL TRIANGLE TARGETS (ordinary light): LOD0 300-800; LOD1 100-300; LOD2 20-80. More complex lamp types may exceed
these targets with justification.
SHOW: unlit daytime appearance; illuminated nighttime appearance; human-scale comparison; dusty atmospheric appearance;
main-road arrangement; residential pavement arrangement; bazaar arrangement; wall-mounted arrangement.
ADDITIONAL ASSETS: after streetlight approval, prepare a proposal for benches, litter bins, bollards, bus-stop shelters,
street-name boards, directional signs, utility cabinets, hydrants, public noticeboards, traffic signals. Do not begin all
additional models before approval.
Deliver an editable Blender library, FBX exports, mounting specifications, JSON asset manifest and Review.html.

## Agent 4 - Civilian clothing and character diversity
Existing clothing proposals: ConceptApproval/Clothing_v1/review.html

TASK: Create a modular Indian civilian clothing library for Kesar.
Assigned folder: CharacterApproval/KesarWardrobe_v1/
READ FIRST: CharacterApproval/KesarCitizens_v1/; CharacterApproval/KesarCitizens_v1/Rig_and_clothing.md;
ConceptApproval/Clothing_v1/; Docs/direction/audit/POPULATION_HOUSEHOLDS.md
OBJECTIVE: Make four existing human body models capable of producing many visually distinct citizens through clothing,
hair, accessories and colour variation. Preserve the existing human skeletons, faces, animation compatibility and body
proportions. Do not rebuild the human characters.
FIRST COLLECTION: four complete outfits: 1 male kurta and pyjama with sandals; 2 male grocery shopkeeper with half-sleeve
shirt, trousers and practical footwear; 3 female salwar kameez with dupatta; 4 female traditional saree with blouse and
footwear. Use the existing approved body models as fitting references.
CLOTHING SYSTEM: each compatible garment should have a stable garment ID; body compatibility list; clothing category;
compatible garment combinations; skin coverage mask; material and colour regions; LOD versions; rig and weight
information. Support future runtime clothing changes and purchases. Avoid creating separate complete characters merely to
change shirt colours. Use the existing shader recolouring strategy where practical.
FUTURE COLLECTION PROPOSAL: designs for dhoti and kurta; lungi and vest; traditional elderly clothing; formal office
clothing; mechanic clothing; delivery worker; shop assistant; hospital staff; teacher; wedding clothing; casual futuristic
streetwear.
ACCESSORIES: inspect the existing Groom collection. Prepare a reusable approach for moustaches, beards, hairstyles,
spectacles, caps, turbans, watches, bags, sandals and shoes.
ANIMATION TESTS: test garments during walking, running, sitting, crouching, driving, talking, cooking, reaching, falling,
getting up. Pay particular attention to saree deformation, dupatta movement, knees, shoulders and elbows. Prefer
economical rigged deformation over expensive runtime cloth physics. Do not promise universal garment compatibility without
testing the actual body combinations.
DELIVERABLE: four complete outfit prototypes and a comparison lineup showing multiple colour variations. Provide
individual asset costs and a compatibility matrix. Stop after the first collection for review.

## Agent 5 - Household furniture and interactive objects
(Particularly important for the future G grab, F throw and household storage systems.)
TASK: Build a reusable interactive household asset library for Kesar.
Assigned folder: BuildingApproval/KesarHouseholdProps_v1/
READ FIRST: BuildingApproval/InteriorLibrary_v1/; BuildingApproval/INTERIOR_LIBRARY_PROPOSAL.md;
BuildingApproval/PhysicsProto_v1/; BuildingApproval/PHYSICS_INTERIORS_PROPOSAL.md; BuildingApproval/PatelKirana_01_Review/;
Docs/OBJECT_INTERACTION_AND_STORAGE.md; existing approved Kesar house interiors.
OBJECTIVE: Create realistic low-poly furniture and household objects that can later participate in physical interaction,
storage and NPC activities. Audit existing objects first. Reuse suitable assets and avoid duplicates.
FIRST COLLECTION: create or improve television; television remote; television cabinet; sofa; plastic chair; wooden chair;
dining table; bed; wardrobe; bedside cabinet; household refrigerator; ceiling fan; water bottle; steel drinking glass;
cooking pot; wall clock. Prioritise the living room and bedroom first.
INTERACTION REQUIREMENTS: grab anchors; carry orientation; placement surfaces; door pivots; drawer pivots or travel axes;
storage volumes; sitting anchors; sleeping anchors; interaction points; simple collision proxies. Refrigerator and cupboard
interiors must physically exist. A closed refrigerator should visually and physically enclose its contents. Separate
working components such as refrigerator doors, wardrobe doors, drawers, fan blades, television screen, cabinet doors. Do
not bake these into a single immovable mesh.
NPC ACTIVITY SUPPORT: anchors for sitting on a sofa, watching television, sitting at a table, sleeping, standing at a
wardrobe, opening a refrigerator, cooking, using a chair. Use the existing citizens as scale references.
PHYSICAL OBJECT CATEGORIES: document whether each object is fixed, movable, grabbable, throwable, openable,
storage-capable, electrical, breakable in a future version. Provide estimated dimensions and descriptive mass categories
for later Unity configuration. Do not implement gameplay or physics scripts.
STYLE: realistic Indian household interiors with moderate futuristic influences. Avoid making every object luxurious or
identical.
DELIVERABLE: a furnished demonstration room in Blender using the library. Show an adult citizen sitting on the sofa,
watching the television, using a chair and accessing storage through static test poses. Provide individual FBX exports,
interaction-anchor specifications, asset manifest and approval gallery. Stop after the first room and collection for
review.

## Agent 6 - Shop equipment, products and checkout counters
TASK: Develop an interactive Indian retail asset collection for Kesar's physical shopping system.
Assigned folder: BuildingApproval/KesarRetailProps_v1/
READ FIRST: BuildingApproval/PatelKirana_01_Review/; BuildingApproval/PhysicsProto_v1/; Docs/demo/jobs/;
Docs/OBJECT_INTERACTION_AND_STORAGE.md; existing Mehta Sweets and pharmacy building data.
OBJECTIVE: Make shopping visually believable and prepare products for physical pickup, carrying, checkout, delivery and
storage. First focus on Mehta Sweets.
MAIN ASSETS: commercial refrigerated display counter; working glass doors; interior trays; sweet boxes; shopping basket;
checkout counter; electronic weighing scale; billing terminal; payment scanner; receipt printer; delivery parcel;
packaging station; shopkeeper standing anchor.
SWEET PRODUCTS: original low-poly representations of kaju katli, laddoo, barfi, jalebi, peda, rasgulla containers,
assorted sweet boxes. Provide open display versions and packaged versions. Do not model every individual sweet at high
detail when a simple mesh and texture can communicate it.
REFRIGERATOR: the products must be physically placed within the display counter. Provide correct glass thickness
representation; opening mechanism; pivot or sliding direction; interior storage zones; shelf capacities; grab positions;
customer-facing side; shopkeeper-facing side; simple collision proxies. Avoid overlapping transparent surfaces and
unnecessary expensive glass layers.
CHECKOUT: prepare a counter layout where an NPC can stand behind the counter, a customer can approach, products can be
placed, a parcel can be transferred, and the receipt and payment terminal are visible. Use original fictional branding.
FUTURE COLLECTION: after approval, plan modular products for Patel Kirana, pharmacy, stationery shop, electronics shop,
chai stall. Keep product IDs stable and separate from individual object instances. Use shared texture atlases compatible
with future inventory icons.
Deliver the Mehta Sweets asset collection and complete Blender demonstration first. Stop for his approval before producing
the remaining retail collections.

## Agent 7 - Basketball court and sports equipment
TASK: Design and create Kesar's first playable basketball court asset collection in Blender.
Assigned folder: BuildingApproval/KesarBasketball_v1/
READ FIRST: Docs/direction/audit/UI_AUDIO_VENUES.md; WorldPlan/export/m4_map.json; existing Kesar building and urban design
standards. Inspect the proposed playground slot SLT-001624 near the family home. The audit identifies it as approximately
18 x 12 m. Do not change the placement registry or permanently occupy the slot.
OBJECTIVE: Design a compact neighbourhood basketball activity suitable for Kesar's existing urban environment. Create an
original single-hoop recreational court rather than forcing a full-sized regulation court into insufficient space.
FIRST CHECKPOINT: a measured top-down plan showing court dimensions; hoop position; player movement space; throwing
positions; safety clearance; entrance; spectator area; fence and surrounding pavement. Then prepare a provisional Blender
model.
ASSETS: basketball court surface; accurate painted markings suitable for the available dimensions; basketball hoop;
backboard; supporting pole; rim; optimised net; basketball; boundary fence; entry gate; benches; optional scoreboard. Use
the original streetlight and furniture concepts as references. Do not duplicate another agent's final furniture assets.
Use clearly labelled placeholders where appropriate.
GAMEPLAY PREPARATION: ball centre and real-world scale; hoop centre; scoring detection anchor; ball return location;
player starting position; optional challenge positions; collision specifications; interaction position. The ball and hoop
must have compatible dimensions. Ensure future Unity physics can distinguish rim, backboard and basket scoring.
VISUAL STYLE: a believable neighbourhood basketball court, with warm dusty surfaces, realistic wear and subtle Kesar
identity. Provide day and night-time previews.
Deliver the Blender scene and modular exports. Do not implement Unity gameplay or modify the existing city. Stop for
approval.

## Agent 8 - Gaming club and arcade machines
TASK: Design Kesar's first gaming club and arcade machine collection in Blender.
Assigned folder: BuildingApproval/KesarGamingClub_v1/
READ FIRST: Docs/direction/audit/UI_AUDIO_VENUES.md; WorldPlan/export/m4_map.json; BuildingApproval/CONVENTIONS.md;
BuildingApproval/KesarFinishes_v1/; existing approved Kesar commercial designs.
OBJECTIVE: Create a believable futuristic Indian gaming club that the player can enter and eventually play original 2D
mini-games inside. Do not modify frozen plots, roads or the permanent map registry.
FIRST CHECKPOINT - ARCHITECTURAL PLAN: survey suitable vacant or repurposable plots. Present three candidate locations with
permanent placement ID; dimensions; current reserved purpose; street access; distance from home; nearby buildings;
advantages and disadvantages; any required game-rule approval. Wait for his plot selection before building the final
structure. Meanwhile, independently create a reusable prototype arcade cabinet.
CLUB INTERIOR: plan entrance and signage; reception counter; arcade machines; waiting benches; gaming desks; small
refreshment area; electrical and equipment storage; appropriate circulation space; ventilation; emergency exit where
practical; toilets if the selected footprint allows.
ARCADE MACHINES: modular cabinets suitable for an original zombie-survival mini-game, an original racing mini-game, a
simple puzzle game and future original arcade games. Do not reproduce copyrighted game characters, protected game assets
or existing arcade artwork. Use original fictional cabinet branding and placeholder screen artwork. Provide separate screen
mesh; screen UVs suitable for Unity RenderTexture; joystick; buttons; control panel; coin or digital payment terminal;
emissive strips; interaction anchor; player standing location; camera alignment anchor. The player should eventually
approach the cabinet, press E and transition into an interactive game. Do not implement the actual mini-game in this task.
OPTIMISATION: reuse a common arcade cabinet frame. Create variation through materials, decals, colours and interchangeable
panels. Avoid an independent real-time light or rendering camera for every arcade machine.
DELIVERABLE: site comparison; measured provisional floor plan; editable modular arcade cabinet; day and night appearance;
player-scale comparison; interaction specifications; estimated full-club performance budget; Review.html. Stop at the site
and arcade prototype approval checkpoint.
