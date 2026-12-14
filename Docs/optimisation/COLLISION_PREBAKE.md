# Collision prebaking (his decision 2026-12-14, G3b final decisions item 3)

**Changed:** `ProjectSettings/ProjectSettings.asset` line `bakeCollisionMeshes`: **0 -> 1** (Player Settings > Other >
Prebake Collision Meshes), committed with the G3b corrections.

**Why:** the world's buildings use the approved exports' `COL_*` meshes as mesh colliders. Those meshes are imported
non-readable, so a player can only cook them if the collision data is prebaked into the build. Without prebaking, every
mesh collider needs a readable (CPU) copy of its mesh.

**Rollback (one command):**
`sed -i 's/bakeCollisionMeshes: 1/bakeCollisionMeshes: 0/' ProjectSettings/ProjectSettings.asset`

**CPU mesh copies:** none are dropped yet. Street, terrain, plinth and cut-ground meshes are made in code and stay
readable. Dropping their CPU copies waits until every system that reads them has been verified: navmesh baking, the
G2/G3a checks, the streaming patch and save/placement checks.

**Measured in the D Shop-House pilot** (two development builds, the same content, the setting off then on): build time,
build size, loading time, memory, collision correctness and compatibility with generated meshes. The results go in
`Docs/D_PILOT_REPORT.md`.
