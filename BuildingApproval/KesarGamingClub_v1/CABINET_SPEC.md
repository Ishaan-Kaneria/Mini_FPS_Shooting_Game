# Arcade cabinet specification: common frame VAW-1

The data is in `tools/cabinet.py` and the drawings are `svg/cabinet_frame.svg` and `svg/cabinet_variants.svg`. The
cabinet is independent of the plot choice. It is a prototype spec only: no Blender has been run.

## Frame and orientation

- **Pivot:** at the floor centre of the body footprint. Width runs along x, the back faces **+y**, the player stands on
  **-y**, z is up, units are metres, scale is 1. This is the interior-library convention in
  `BuildingApproval/CONVENTIONS.md`.
- **Body:** 0.70 wide x 0.85 deep x 1.80 high. The mesh never leaves this box. Its collision proxy `COL_Cabinet` is the
  same box.
- **Row pitch:** 0.78 m (an 0.08 gap). Back-to-back islands share the +y faces.
- **Side profile, measured back from the control-panel lip:**

  | Part | Back from the lip (d) | Height |
  |---|---|---|
  | Toe-kick plinth | 0.15-0.18 | 0.08 |
  | Body front | 0.15 | up to 0.82 |
  | Panel lip | 0.00 | 0.86-0.94 |
  | Panel deck | rises 0.96 to 1.02 | 0.95 at the hands |
  | Screen glass | 0.35 to 0.42, tilted back 11.6 degrees | 1.18-1.52 |
  | Bezel top | | 1.56 |
  | Marquee face | 0.26, overhanging to shade the screen | 1.60-1.80 |

## Parts and object names (Blender, exported to FBX as named)

| Object | What | Material | Notes |
|---|---|---|---|
| `CAB_Frame_LOD0/1/2` | sides, back, top, plinth, panel deck, bezel surround, marquee box, coin/maintenance door, vents, speaker grilles | `M_Arcade_Body` | side panels with T-molding edges. The maintenance door is a separate hinged object (`HINGE_ServiceDoor` + `CAB_ServiceDoor`), shut in daily use |
| `CAB_Screen` | **separate mesh**: one flat quad (2 triangles) on the glass plane | `M_Arcade_Screen` | UVs below |
| `CAB_Emissive` | the 2 side edge strips, the strip under the panel lip, the marquee face | `M_Arcade_Emissive` | one mesh, so one draw for every cabinet's glow |
| `CAB_Marquee_<variant>` | marquee panel at `SOCKET_Marquee` | atlas | swappable |
| `CAB_SideArt_L/R` | side decal panels at `SOCKET_SideArt_L/R` (0.001 proud, no z-fighting) | atlas | swappable |
| `CTRL_Stick6` / `CTRL_Stick2` / `CTRL_Wheel` | control modules at `SOCKET_ControlModule`: a ball-top joystick with dust boot, 6 or 2 buttons on a 3 x 2 grid at 0.07 m pitch, or a steering wheel with 2 buttons | body + emissive (button rings) | one module per variant |
| `PAY_Terminal` | a tap and QR pad (0.10 x 0.10 m) on the panel's right corner, with a status light | body + emissive | fictional, unbranded. The **token slot** sits on the service door |
| `COL_Cabinet` | one box 0.70 x 0.85 x 1.80 | none | not rendered. A NavMesh obstacle in Unity |

## Screen mesh and RenderTexture UVs

- **Geometry:** `CAB_Screen` is a single quad covering the visible area, 0.62 x 0.35 m (16:9, about 28 inch). It sits
  0.002 m in front of the bezel recess and has no thickness.
- **UV0:** the full 0-1 square on the visible area. U runs to the player's right and V runs up, with (0, 0) at the
  bottom-left as seen by the player. There is no padding or flip. A Unity RenderTexture or UI texture of any 16:9 size
  maps 1:1 (the 320 x 180 game at 1x, 2x or 3x).
- **No UV1 and no lightmap:** the screen is unlit and emissive.
- **Attract mode (idle):** the shader takes `_AttractRect` (offset and scale per instance) into a shared 512 x 512 screen
  atlas. It holds 6 tiles of 256 x 144: 4 attract frames, "TOKEN / TAP" and "OUT OF ORDER", plus a slow scanline scroll.
  No camera and no per-cabinet texture.
- **While playing:** the club controller sets the single shared game texture on that one cabinet only, through a
  MaterialPropertyBlock. If the framework draws the 2D game as full-screen UI (the audit's proposal), the cabinet keeps
  its attract tile and nothing changes.

## Anchors (empties, exported as named nodes)

| Name | Position (x, y, z) | Facing | Use |
|---|---|---|---|
| `ANCHOR_Stand` | (0, -0.875, 0) | +y | the player's standing point, 0.45 m in front of the lip. A 0.30 m capsule clears the lip by 0.15 m |
| `ANCHOR_Camera` | (0, -0.800, 1.48) | at `ANCHOR_ScreenCentre`, 9.7 degrees down | the camera alignment when docked. The eye is 1.48 m (capsule 1.63 minus 0.15). The screen is 0.77 m away and nearly square to the sight line (1.9 degrees off). A vertical FOV of 28 degrees frames the screen and bezel |
| `ANCHOR_ScreenCentre` | (0, -0.040, 1.35) | screen normal | the aim point |
| `ANCHOR_Interact` | (0, -0.265, 0.98) | | the point the interaction resolver tests (seen and in reach). Its prompt reads "Play <title>" |
| `ANCHOR_Payment` | (0.27, -0.300, 1.05) | | the tap pad, used for the payment prompt and sound |
| `ANCHOR_TokenSlot` | (0, -0.280, 0.58) | | the token slot on the service door |
| `ANCHOR_Speaker` | (0, -0.010, 1.55) | | the pooled audio source position |
| `SOCKET_*` | see `tools/cabinet.py` | | the mounts for the marquee, bezel, control module, side art and payment |

## Interaction (specification only; no code in this task)

1. The cabinet offers a `Play` candidate when `ANCHOR_Interact` is seen and in reach, through the existing
   `KesarInteract` resolver. That needs one new `Kind`, which belongs to the framework session.
2. If a token or fee rule applies, an unavailable candidate shows the reason ("1 token needed", "Out of order").
3. **E** (or the touch/pad equivalent; never a hold) enters. The framework stores the return pose and blends the player
   to `ANCHOR_Stand` facing +y over about 0.35 s. **The player camera itself** moves to `ANCHOR_Camera` and aims at
   `ANCHOR_ScreenCentre`. Then the game's own input and display take over.
4. **Esc** steps back: the in-game pause first, then leave. The blend reverses and the player is back at the stored
   pose. One press closes one thing (the `OverlayPanel` rule).
5. In co-op, one player per cabinet, and the host decides (`NetSession.IsAuthority`).

## Triangle budget

| Part | LOD0 | LOD1 | LOD2 |
|---|---:|---:|---:|
| Frame | 760 | 300 | 48 |
| Control module CTRL_Stick6 | 270 | 60 | 0 |
| Payment terminal and token plate | 90 | 24 | 0 |
| Emissive strips | 48 | 24 | 8 |
| Screen | 2 | 2 | 2 |
| Side art and T-molding | 60 | 12 | 0 |
| **Total (CTRL_Stick6)** | **1,230** | **422** | **58** |
| **Cap** | **1,500** | **450** | **60** |

- **Other control modules:** CTRL_Wheel adds +420 / 120 to LOD0 / LOD1, against the stick it replaces. CTRL_Stick2 is
  156 / 40. The racing cabinet is the one variant that may reach about 1,400 at LOD0, inside the cap.
- **LOD distances:** LOD0 to 6 m, LOD1 to 15 m, LOD2 to 40 m, then culled (the interior is hidden beyond 28 m of the
  entrance anyway).
- **Justification:** the cabinet sits between the library's chair (500) and sofa (2,000) budgets. It is a close-up
  object that the player stands at, and 10 of them stay under 15,000 even at LOD0.

## Materials, atlas and variation

- **Three materials for all cabinets:** `M_Arcade_Body`, `M_Arcade_Emissive` and `M_Arcade_Screen`. They are GPU
  instanced (or SRP-batched), so a whole room of cabinets costs about 3 draws.
- **Body atlas, 512 x 512:**

  | Region (pixels) | Holds |
  |---|---|
  | Left half (256 x 512) | 4 rows of side art at 256 x 128 |
  | Right top (256 x 256) | 4 marquees at 256 x 64 |
  | Right middle, left (128 x 128) | 4 control-panel decals |
  | Right middle, right (128 x 128) | trim swatches: graphite, warm grey, teal, rose, saffron metal, rubber, brushed steel |
  | Right bottom (256 x 128) | service-door, vent, grille and label details |

  - The mask channels carry metal, roughness, and dust and wear.
  - The emission mask lights the strips, the marquee and the button rings.
  - Atlas edges are clamped inside by half a texel (the Building 1 lesson).
- **Variation per instance:** `_Variant` (the atlas row 0-3), `_Accent` colour, `_Wear` 0-1, and `_Glow` (day low,
  night high, set by the clock, not per cabinet). Panels and modules swap at their sockets. **One frame mesh serves every
  variant.**
- **Style:**
  - warm grey powder-coated steel sides with muted metallic trim;
  - saffron and teal accents;
  - dust on the plinth and panel corners;
  - worn edges where hands rest;
  - scratches around the token slot and the tap pad;
  - rust only at the plinth fixings.
  - Futuristic but believable: a sealed tap pad, a status LED strip and a slim bezel, on a classic upright silhouette.

## Original branding and placeholder screen art (no existing games, characters or artwork)

| Id | Marquee | Game (a working idea; the mini-games are not in this task) | Controls | Art direction |
|---|---|---|---|---|
| `cab.sannata` | SANNATA ("silence") | top-down zombie survival: the dead hunt by sound, so the player stays quiet (the audit's outline) | stick + 6 buttons | a lamp and expanding sound rings, indigo and saffron. No figures |
| `cab.dhool-dash` | DHOOL DASH ("dust dash") | top-down racing on a dusty road, overtaking autos and carts | wheel + 2 buttons | ochre road chevrons and dust bands, teal |
| `cab.rangoli-link` | RANGOLI LINK | puzzle: link dots into symmetric rangoli patterns before time runs out | stick + 2 buttons | a dot grid with linked strokes, teal and rose |
| `cab.agla-khel` | AGLA KHEL ("next game") | the blank frame for future original games | stick + 6 buttons | the Lattoo club logo only |

Placeholder screen art is abstract and geometric: rings, chevrons, dot grids and the top logo, in a pixel style at
320 x 180. Every name, logo and image is original to this project. Before a name is final, the keeper should run a
quick check that it does not clash with an existing title.

## Day, night and dust (what the renders will show after approval)

- **Day:** strips at low glow and screens dimmed by the room light. Dust reads on the plinths.
- **Night:** the strips, marquee and button rings glow, with no light cast beyond bloom.
- `svg/cabinet_frame.svg` shows both states as flat colour, which is not a render.

## Checks for the Blender model (after approval)

- The mesh stays inside the 0.70 x 0.85 x 1.80 box.
- Nothing floats, the scale is 1, and there are no inward faces.
- Triangle counts per LOD are written to `stats.json` from the **reopened** file.
- `CAB_Screen` UVs cover exactly 0-1 at 16:9.
- Every anchor and socket exists with the names above.
- A check fails on any material without its picture, as the Building 1 trap requires.
- The service door opens 100 degrees without entering a neighbouring cabinet at the 0.78 m pitch.
