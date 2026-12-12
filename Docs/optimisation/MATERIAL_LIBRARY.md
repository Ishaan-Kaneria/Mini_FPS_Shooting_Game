# Master material library: specification for Codex (M1.25)

Status: **specification, nothing built yet** (2026-12-06). Codex makes the textures; Claude Code imports them, builds
the materials and wires them into the builders. Asks Codex for nothing until Ishaan approves this sheet.

## Why

The audit found 1,020 textures in a build (805 MB on Android), with many near-identical surfaces imported several
times (the same Poly Haven set in `ThirdParty/PolyHaven`, `Art/DesertMixedUse/Source` and `Fairground/ThirdParty`).
The goal is a small shared set: **about 40-60 surface sets for a whole district**, reused across every building
through UVs, tint and modular geometry, instead of a new texture per building.

## Families and first variants (about 36 sets)

| Family | Variants (first pass) | Colour |
|---|---|---|
| Concrete | cast smooth, cast weathered, precast panel | neutral (tinted) |
| Plaster | smooth painted, rough stucco, damaged/patched | neutral (tinted) |
| Brick | red, sand/desert, painted over | full colour |
| Metal | painted sheet, corrugated, galvanised, brushed steel | neutral painted; natural steel |
| Rust | light streaks (overlay), heavy | full colour |
| Wood | planks weathered, painted planks, beams | full colour; painted neutral |
| Glass | clear, dirty, frosted | shader; one 256 smudge/dirt mask |
| Asphalt | new, worn, cracked/patched | full colour |
| Roofing | clay tile, corrugated sheet, flat membrane | full colour |
| Stone | sandstone blocks, rubble wall, paving slabs | full colour |
| Sand / ground | fine, rippled, packed/tracked | full colour |
| Futuristic (2300) | composite panel, ceramic coat, carbon weave, emissive strip trim | neutral (tinted); emissive mask |

Plus, shared by all families: **two trim sheets** (one traditional, one futuristic) and **one grime/decal atlas**.

## Maps per surface set (three textures, never more)

| Map | File suffix | Content | Colour space | Notes |
|---|---|---|---|---|
| Base colour | `_BaseColor` | albedo, **no baked light, shadow or AO** | sRGB | RGB; alpha only for glass, foliage, decals (else white). PBR range: darkest about sRGB 30, brightest about 240. |
| Normal | `_Normal` | tangent space, **OpenGL (+Y up)** | linear | 8-bit fine; 16-bit source accepted. |
| Mask | `_Mask` | **R metallic, G ambient occlusion, B detail/height mask, A smoothness** (= 1 - roughness) | linear | The HDRP mask-map packing. It also works in stock URP Lit: the same file goes in Metallic (reads R, A) and Occlusion (reads G). |

No separate roughness, AO, height, displacement or specular files. Height goes in Mask B (used for blending and
parallax-free detail only); displacement maps are not used at runtime.

## Sizes

- **Source (delivered): 2048 x 2048**, power of two, PNG (8-bit; normal 16-bit allowed). Sources are never resized in
  place; budgets are import settings.
- Runtime budgets (import overrides, `ASSET_OPTIMIZATION.md`): Android **512** for ordinary tiling surfaces, **1024**
  for hero facades and the trim sheets; PC 1024 / 2048. Decal atlas: 1024 source, Android 512.
- Futuristic emissive strips: emissive is a **mask in the trim sheet's base-colour alpha**, coloured on the material
  (one texture, any colour, day/night switchable).

## Tiling, texel density and UVs

- All tiling surfaces are **seamless in both directions**, with no visible large features (no single big stain, crack or
  logo) so repetition is not seen at 20 m.
- **World scale: one UV unit = 2 m** for walls, roofs, metal, wood; **4 m** for ground, sand, asphalt. That gives about
  256 px/m on Android at 512 (walls) and 1,024 px/m on PC at 2048.
- Modular geometry (built by Claude Code's generators) uses a **0.5 m grid**, 3.0 m storey height, wall pieces 1, 2 and 4 m wide;
  UV0 is world-aligned per face (box-projected), so any piece takes any tiling set and seams line up across pieces.
- **UV1 is reserved** (lightmaps when baking); Codex's textures never rely on it.
- **Trim sheet** (2048 x 2048): horizontal strips that tile in U, at fixed V rows with power-of-two heights
  (256, 128, 64, 32 px), 8 px padding between rows filled with each row's edge colour (mip bleed). Rows:
  cornice, window frame, door frame, skirting/kerb, sill, pipe, cable bundle, railing, panel seam, emissive strip.
  Claude Code publishes the row table (V ranges) with the first sheet; geometry maps edges to rows by name.
- **Grime/decal atlas** (1024 x 1024, 4 x 4 cells of 256): leaks, soot, dust drift, cracks, posters, scorch, footprints,
  oil; alpha-cut edges, base colour + normal + mask of its own.

## Colour variation without new textures

- Neutral families are authored **desaturated, mid-grey value** and tinted by the material (`_BaseColor`): up to
  **four tinted material variants per set** (a district's palette), which keeps the SRP Batcher working.
- Per-building variation comes from: tint variant, trim choice, vertex colour on modular pieces (R = dirt amount from the
  grime atlas, G = edge wear), and decals. **No MaterialPropertyBlocks** for colour (they break the SRP Batcher).
- Rule kept from CLAUDE.md: generated textures are grayscale and colour stays on the material.

## Naming and delivery

`Assets/Art/Library/<Family>/Lib_<Family>_<Variant>_<Map>.png`, for example
`Lib_Brick_Desert_BaseColor.png`, `Lib_Brick_Desert_Normal.png`, `Lib_Brick_Desert_Mask.png`.
Trim sheets: `Lib_Trim_Traditional_*`, `Lib_Trim_Future_*`. Decals: `Lib_Decal_Grime_*`.
Each delivery lists, per set: source (made by Codex, or a CC0 source with its URL for `LICENSES.md`), and a
reference photo or swatch.

## What Claude Code does with a delivery

1. Imports with the policy (sRGB per map, OpenGL normal, mask linear, Android/PC overrides, mipmaps, aniso 4 for ground).
2. One URP Lit material per set and tint variant (`Assets/FPSKit_Generated/Library/`), shared by every building.
3. Runs the asset audit and a studio shot per set (close and 10 m, the pilot's camera rules) for Codex's review.
4. Maps the old per-building materials onto the library in the generators (not in the scenes), in a measured pilot.

## Open questions for Ishaan / Codex

- The 2300 look: how far the futuristic family replaces the traditional one in Kesar (Codex's visual direction).
- Whether the first pass should be 36 sets or a smaller 12-set pilot (one per family).
