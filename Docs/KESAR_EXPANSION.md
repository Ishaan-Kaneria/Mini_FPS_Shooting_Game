# Growing the playable part of Kesar: proposal only

Asked for by Ishaan 2026-12-16. **Nothing here is built or approved.** It waits until he has played the 22 buildings and says yes.
Pictures and numbers: `Tools/worldmap/wm_city_map.py` writes `Build/KesarTrial/city-map.png`, `expansion.png` and `expansion.json` from the frozen map.

## The choices

| | Tiles | Area | Old Bridge | Highway Bridge and its underpass | New land to build on (beyond today's) |
|---|---|---|---|---|---|
| Now | 9 | 59 ha | 59 % of it | no | - |
| **12**: one column east | 9 + 3 | 79 ha | whole, 156 m of road past its east end | no | park and ghats 7.6 ha, societies 7.6 ha, mall edge 0.8 ha |
| 16 as a 4 x 4 square | 9 + 7 | 105 ha | whole | **no: it stops 58 m short of the Highway** | more old town, little that is new |
| **16 as an L**: the 12 plus 2 x 2 north | 9 + 7 | 105 ha | whole | **whole, with 80 m of road west, 172 m east, and the underpass** | park 9.8 ha, mall district 9.6 ha, societies 7.6 ha |
| 25: 5 x 5 | 9 + 16 | 164 ha | whole | no, also misses it | old town, pol quarter 18.7 ha |
| 49: 7 x 7 | 9 + 40 | 321 ha | whole | whole | four more districts |

So the plain 4 x 4 does not do what was asked. The same sixteen tiles in an L do.

## What it costs

| | Work | Triangles in view | Memory | Loading |
|---|---|---|---|---|
| 12 | 3 tiles, the bridge, the east bank | like today; the far bank adds a skyline | like today: only the tiles near the player are loaded (six in the walk test) | the same tile loads as today |
| 16 in an L | 7 tiles, two bridges, the underpass, the mall edge | highest on the Highway Bridge, which sees both banks | like today, more where towers stand | the same |
| 25 | 16 tiles; most need the pol quarter's designs | like today | like today | the same |
| 49 | 40 tiles, five districts, most designs missing | towers and mall together need a measured tower budget | like today | the same |

A loaded tile takes roughly 60 to 110 MB (measured in the walk, software graphics). Growing costs disk space and building work far more
than frame rate. None of these frames has been measured; each step would be, before the next.

## The opposite bank

- **Riverfront:** stone ghat steps, then the East Riverfront Park with the promenade and the tram line.
- **Behind it, south and middle:** residential societies, 7 to 14 floors.
- **North, by the Highway:** the edge of the mall district, 3 to 8 floors.

**Designs that do not exist yet**

| For 12 tiles | Also for 16 |
|---|---|
| Old Bridge | Highway Bridge |
| east bank ghat steps | the underpass on the ghat path |
| park pavilion, kiosk, benches and rails | mall-district commercial buildings, 3 to 8 floors (two or three) |
| society towers, 7 to 14 floors (two or three) | |
| tram track and stop, bus stop | |

Until a design is approved its plots stay fenced and empty, or carry a plain stand-in (WORLD-006).

## Recommendation

**12 first, then the L.** Twelve finishes the bridge he can already walk onto and proves towers and the far bank on three tiles. The four
northern tiles then add the second bridge and the underpass. 5 x 5 adds many tiles and neither the Highway Bridge nor anything new to see.
