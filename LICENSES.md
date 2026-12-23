# Licences of downloaded assets

Every file downloaded for this project is listed here with its source and licence. Asset Store packs are covered by the
Unity Asset Store EULA and are not repeated here. Motion-capture tools have their own list in `Docs/MOCAP_LICENSES.md`.

## In the game

| What | Where | Source | Licence |
|---|---|---|---|
| Human body, work suit, boots, hair, eyebrows, eyes, skin (generated in Blender by MPFB 2.0.18; `Tools/blender/human_body.py`) | `Assets/Characters/HumanSoldier/` | https://static.makehumancommunity.org/about/license.html (MakeHuman core and system assets; the add-on, GPL, is not shipped) | CC0 1.0 |
| The town's civilians: bodies, clothes, shoes, hair, skins (generated in Blender by MPFB 2.0.18; `Tools/blender/make_civilians.sh`) | `Assets/Characters/Civilians/` | https://static.makehumancommunity.org/about/license.html | CC0 1.0 |
| Kesar citizens Male A, Male B, Female A, Female B: bodies, clothes, shoes, hair, skins, face keys (MakeHuman assets via MPFB, made by Codex; approval copy `CharacterApproval/KesarCitizens_v1`, only the FBX and 512 maps copied) | `Assets/Characters/KesarCitizens/`, derived wear maps in `Assets/FPSKit_Generated/KesarPeople/` | https://static.makehumancommunity.org/about/license.html (MakeHuman core assets; MPFB, GPL, not shipped) | CC0 1.0 |
| Hand-made cars recoloured for the town: SportCar (its readme: royalty free for games), RealisticMobileCars RMCar26, Touring Car Pack (Asset Store packs; these two have no licence file in the project: check their store pages before release) | `Assets/SportCar`, `Assets/RealisticMobileCars - Pro3DModels`, `Assets/Tourung Car Pack` | Pack authors | See left |
| Town cars, their atlas and sounds (made here: `Tools/blender/make_cars.py`, `Tools/blender/car_atlas.py`, `Tools/generate-car-audio.py`; no brand's shape or badge) | `Assets/Models/Cars/`, `Assets/Resources/Audio/Car*` | This project | Own work |
| World models, their textures, glass textures, horn, glass and prop sounds (made here: `Tools/blender/world_props.py`, `Tools/generate-world-textures.py`, `Tools/generate-glass-textures.py`, `Tools/generate-world-audio.py`) | `Assets/Models/World/`, `Assets/Resources/` | This project | Own work |
| Kesar street materials: asphalt, paving, kerb, tactile, drains, leaves, potholes, repairs, cracks (made for this project by Codex at his request, 2026-12-17; the street generator reads the 15 it uses) | `Assets/Art/Library/` (Asphalt, Street, Drainage, Decal) | This project (`BuildingApproval/KesarStreet_01`) | Own work |
| Models, textures, HDRIs | `Assets/ThirdParty/PolyHaven/` (manifest: `manifest.json`) | https://polyhaven.com | CC0 1.0 (public domain) |
| Kesar UI pixel fonts: Silkscreen Bold (headings), Pixelify Sans (body); licence texts beside them | `Assets/Resources/KesarUI/Fonts/` | https://github.com/google/fonts (ofl/silkscreen, ofl/pixelifysans) | SIL Open Font License 1.1 |
| Kesar UI pixel sprites (drawn in code from pixel maps: `KesarSprites.cs`) | `Assets/Scripts/Runtime/KesarSprites.cs` | This project | Own work |

## Reference photos (not shipped, not in git)

Real photographs the realism audit (`Docs/REALISM_AUDIT_*.md`) compares the arenas against. Kept in `Build/Realism/reference/`
(git-ignored) and used only for side-by-side comparison in the review; not part of any build. Attribution as the licences require:

| File | Photo | Author | Licence | Source |
|---|---|---|---|---|
| ref_01.jpg | Old City Street Scene - Yazd - Central Iran - 01 (7429502826).jpg | Adam Jones from Kelowna, BC, Canada | [CC BY-SA 2.0](https://creativecommons.org/licenses/by-sa/2.0) | https://commons.wikimedia.org/wiki/File:Old_City_Street_Scene_-_Yazd_-_Central_Iran_-_01_(7429502826).jpg |
| ref_02.jpg | Yazd narrow street of old city (2151428895).jpg | Ivan Mlinaric from Slovenia | [CC BY 2.0](https://creativecommons.org/licenses/by/2.0) | https://commons.wikimedia.org/wiki/File:Yazd_narrow_street_of_old_city_(2151428895).jpg |
| ref_03.jpg | Shali (Historic Center of Siwa) 02.JPG | Michael Hermann | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0) | https://commons.wikimedia.org/wiki/File:Shali_(Historic_Center_of_Siwa)_02.JPG |
| ref_04.jpg | Muttrah Souq 2.jpg | Juozas Šalna | [CC BY 2.0](https://creativecommons.org/licenses/by/2.0) | https://commons.wikimedia.org/wiki/File:Muttrah_Souq_2.jpg |
| ref_05.jpg | Aswan Street Shops, Egypt.jpg | Menna.Hassan100 | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0) | https://commons.wikimedia.org/wiki/File:Aswan_Street_Shops,_Egypt.jpg |
| ref_06.jpg | Market, Shopping street, Aswan, Egypt.jpg | Vyacheslav Argenberg | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0) | https://commons.wikimedia.org/wiki/File:Market,_Shopping_street,_Aswan,_Egypt.jpg |
| ref_07.jpg | Street in Jabal Amman.JPG | Ayman Atmeh | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0) | https://commons.wikimedia.org/wiki/File:Street_in_Jabal_Amman.JPG |
| ref_08.jpg | Jabal Amman Second round-about.JPG | Producer (talk) | [CC BY-SA 3.0](http://creativecommons.org/licenses/by-sa/3.0/) | https://commons.wikimedia.org/wiki/File:Jabal_Amman_Second_round-about.JPG |
| ref_09.jpg | Facade in Old City - Yazd - Central Iran - 01 (7429747598) (2).jpg | Adam Jones from Kelowna, BC, Canada | [CC BY-SA 2.0](https://creativecommons.org/licenses/by-sa/2.0) | https://commons.wikimedia.org/wiki/File:Facade_in_Old_City_-_Yazd_-_Central_Iran_-_01_(7429747598)_(2).jpg |
| ref_10.jpg | Ceiling made of date palm trunks.JPG | Michael Hermann | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0) | https://commons.wikimedia.org/wiki/File:Ceiling_made_of_date_palm_trunks.JPG |

The interior lighting pilot (Part B) compares two old-house rooms and a lit shop against these, kept in
`Build/Realism/reference_interiors/` (git-ignored; credits also in its `references.json`):

| File | Photo | Author | Licence | Source |
|---|---|---|---|---|
| int_03.jpg | Kasbah Taourirt Ouarzazate interior DSCF6753.jpg | R Prazeres | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0) | https://commons.wikimedia.org/wiki/File:Kasbah_Taourirt_Ouarzazate_interior_DSCF6753.jpg |
| int_04.jpg | Kasbah Taourirt Ouarzazate interior DSCF6815.jpg | R Prazeres | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0) | https://commons.wikimedia.org/wiki/File:Kasbah_Taourirt_Ouarzazate_interior_DSCF6815.jpg |
| int_07.jpg | Nizwa Fort-Shawi room.JPG | Ji-Elle | [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0) | https://commons.wikimedia.org/wiki/File:Nizwa_Fort-Shawi_room.JPG |
| int_10.jpg | Yazd khane lariha (2).jpg | Shirvanbeigi | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0) | https://commons.wikimedia.org/wiki/File:Yazd_khane_lariha_(2).jpg |
| shop_01.jpg | Grocery store in Medina Rabat 08.jpg | Mounir Neddi | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0) | https://commons.wikimedia.org/wiki/File:Grocery_store_in_Medina_Rabat_08.jpg |
| shop_02.jpg | Grocery store in Medina Rabat 09.jpg | Mounir Neddi | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0) | https://commons.wikimedia.org/wiki/File:Grocery_store_in_Medina_Rabat_09.jpg |
| shop_03.jpg | Fez, Marruecos - panoramio (42).jpg | Pilar Romero Meza | [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0) | https://commons.wikimedia.org/wiki/File:Fez,_Marruecos_-_panoramio_(42).jpg |
| shop_04.jpg | 7anot.jpg | Digoure | [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0) | https://commons.wikimedia.org/wiki/File:7anot.jpg |
- DejaVu Sans fonts (system package fonts-dejavu; Bitstream Vera licence, free to use and redistribute in rendered images): lettering drawn into the Crime-Data Station's sign, terminal and listening-wall textures (Tools/blender/crime_station_textures.py). No font file is shipped.

## Kesar demo audio (in the game from M0, 2026-12-23)

- Kesar demo audio, `Docs/demo/audio/` (37 files, copied to `Assets/Resources/KesarAudio/` for the build): Freesound **CC0** sources
  (IDs and licence check of 2026-12-22 in `Docs/demo/audio/AUDIO.md`) + own processing (`make_demo_audio.py`). No attribution needed,
  nothing paid. Gunfire and voices from the Audio v2 set are not used.
