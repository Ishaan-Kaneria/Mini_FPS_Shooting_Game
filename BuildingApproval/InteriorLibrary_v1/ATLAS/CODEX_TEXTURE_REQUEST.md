# Texture request for Codex: Kesar shop atlas v2 (2026-12-09, updated for all ten businesses)

From the building-set session. Ishaan approved the shop direction, the palette and atlas approach, and this request.
Deliver painted art to replace the procedural placeholder `ShopAtlas_v2.png`.

**v2 = v1 + the eight other trades.** v1 (1024 x 1024) is now the left half of v2 (2048 x 1024), at the same pixel
rects. If you already started on v1, keep it: paste it into the left half. Ishaan approved all ten businesses and the
single-texture test on 2026-12-09.

**The contract is `ShopAtlas_v2.json`:** the same cell names and pixel rects, so the models need no change. Keep every
cell's content inside its rect, with a 2 px safety margin (mipmaps).

## Format

- One PNG, **2048 x 1024**, sRGB, no alpha. One base map only: no normal map and no roughness map.
  - Phones: ETC2/ASTC in Unity; keep text heavy enough to read at half size (1024 x 512, the low tier).
  - It becomes the top half of a single 2048 x 2048 shop texture (`Tools/blender/shop_single_atlas.py`), so the
    outer 2 px of the sheet also bleed: keep the margin at the sheet edges too.
  - Shared by every shop.
- Flat, printed look, matte: no baked lighting, no shadows, no reflections. The lighting comes from the game.
- Gujarati first, English second, on everything that has text. Correct shaping of conjuncts (we checked Noto Sans
  Gujarati with raqm: e.g. પ્રોવિઝન, મહાલક્ષ્મી, શ્રવણ).
- **Originality: all brands are fictional (list below).**
  - No real brand names, logos, mascots, colour-and-shape trade dress, or packaging layouts recognisable as a real
    product.
  - No real people or real deities' copyrighted art.
  - No QR codes that scan.
  - Prices in plain numbers, no currency symbol needed.
- Setting: the Vara Basin, about the year 2300, in a hearing-first society.
  - Some products and ads carry a small **ear or wave glyph** (sound-readable).
  - Batteries and water tabs are 2300 everyday goods.
  - Otherwise ordinary Gujarati shop print: bright, dense, a little cheap, slightly worn.

## Cells (rows of 128 px; names as in the JSON)

### Rows 0-4: 40 pack faces, 128 x 128 each

A pack face is the front of a box, carton, pouch or packet, or the wrap of a bottle or tin label: it wraps once
around a cylinder, so keep key text in the middle 70 %.

Each face has:
- the brand mark at the top;
- a product illustration or motif in the middle (grain, leaf, drop, flame, and so on);
- the Gujarati product name (large);
- the English product name (small);
- a net weight.

Vary layouts between brands, not only the colours: the shelves must not read as a repeating pattern.

| Cell | Brand | Product |
|---|---|---|
| pack_oil_kesar | KESAR GOLD | Groundnut oil (સીંગ તેલ) |
| pack_oil_sabar | SABAR | Cotton-seed oil (કપાસિયા તેલ) |
| pack_tea_vara | VARA CHAI | Strong leaf tea (ચા) |
| pack_tea_himra | HIMRA | Mountain tea (પહાડી ચા) |
| pack_rice_narmada | NARMADA | Kolam rice (ચોખા) |
| pack_atta_sabar | SABAR | Chakki atta (ઘઉંનો લોટ) |
| pack_sugar_tovan | TOVAN | Sugar (ખાંડ) |
| pack_salt_ran | RAN | Sea salt (મીઠું) |
| pack_soap_luma | LUMA | Neem soap (સાબુ) |
| pack_soap_aroha | AROHA | Rose soap (ગુલાબ સાબુ) |
| pack_det_shubh | SHUBH | Washing powder (ધોલાઈ પાઉડર) |
| pack_det_nila | NILA | Fabric blue (નીલ) |
| pack_bisc_mohan | MOHAN | Glucose biscuits (બિસ્કિટ) |
| pack_bisc_luma | LUMA | Cream biscuits (ક્રીમ બિસ્કિટ) |
| pack_rusk_khari | KHARI HOUSE | Butter khari (ખારી) |
| pack_masala_tovan | TOVAN | Garam masala (ગરમ મસાલો) |
| pack_masala_haldi | TOVAN | Turmeric (હળદર) |
| pack_chilli_lal | LAL | Chilli powder (મરચું) |
| pack_snack_chevdo | KESAR | Chevdo (ચેવડો) |
| pack_snack_gathiya | BHAVNA | Gathiya (ગાંઠિયા) |
| pack_match_dipak | DIPAK | Matches (દીવાસળી) |
| pack_agarbatti | SUGANDH | Incense (અગરબત્તી) |
| pack_paste_danta | DANTA | Herbal tooth powder (દંતમંજન) |
| pack_cell_ura | URA CELL | Solar cell, 4 h (બેટરી), 2300 |
| pack_watertab | NIRMAL | Water-purifying tabs (પાણી ગોળી), 2300 |
| pack_milk_dhenu | DHENU | Milk powder (દૂધ પાઉડર) |
| pack_ghee_shuddh | SHUDDH | Desi ghee (ઘી) |
| pack_dal_toor | NARMADA | Toor dal (તુવેર દાળ) |
| pack_poha | SABAR | Poha (પૌંઆ) |
| pack_noodle_vroom | VROOM | 2-minute noodles (નૂડલ્સ) |
| pack_cola_basin | BASIN FIZZ | Cola (bottle wrap) |
| pack_lemon_nimbu | NIMBU | Lemon soda (bottle wrap) |
| pack_shampoo_kesh | KESH | Shampoo (bottle wrap) |
| pack_oil_hair | NAVYA | Coconut hair oil (bottle wrap) |
| pack_candle_jyot | JYOT | Candles (મીણબત્તી) |
| pack_jaggery | GAAM | Jaggery (ગોળ) |
| pack_besan | SABAR | Gram flour (ચણાનો લોટ) |
| pack_papad | SAKHI | Papad (પાપડ) |
| pack_pickle | BA NU | Mango pickle (અથાણું) |
| pack_cell_ura2 | URA CELL | Hearing-aid cell (શ્રવણ બેટરી), 2300 |

### Rows 5-6: four fascia signs, 512 x 128 each (shown 3.0 x 0.6 m)

Painted tin or flex boards: Gujarati name large over the English name, a strap line, a thin border. Slight fading on the
older shops.

| Cell | Owner | Gujarati | Feel |
|---|---|---|---|
| sign_kirana_a | Patel Provision Store, est. 2241 | પટેલ પ્રોવિઝન સ્ટોર | red ground, yellow letters, sun-faded, hand-painted |
| sign_kirana_b | Shree Mahalaxmi General Store | શ્રી મહાલક્ષ્મી જનરલ સ્ટોર | blue flex print, white letters, "Sound-Pay · Home delivery" |
| sign_chai_a | Ramesh Tea Stall | રમેશ ટી સ્ટોલ | yellow ground, red letters, hand-painted, a kettle drawing |
| sign_chai_b | Gujarat Chai Corner, since 2289 | ગુજરાત ચા કોર્નર | white flex print, blue letters, a kulhad drawing |

### Row 7: wall prints

| Cell | Size | Content |
|---|---|---|
| calendar_0, calendar_1 | 128 x 128 (shown 0.3 x 0.42 m) | Shop-giveaway wall calendars, month ભાદરવો 2301. Upper half an original illustration (landscape of the basin, or an original folk-art motif, not a copyrighted deity print). Lower half the date grid, Sundays red, the giving shop's name at the bottom. |
| ad_ura, ad_vara | 128 x 128 (shown 0.3 x 0.3 m) | Tin-sign adverts: URA CELL "Sunlight in your pocket / સૂરજ ખિસ્સામાં", VARA CHAI "Wake the basin / ચા એટલે વરા". |
| board_kirana | 256 x 128 (shown 0.9 x 0.45 m) | **Handwritten** chalk on slate, kirana rates: ચોખા 48/kg, તુવેર દાળ 132/kg, ખાંડ 44/kg, સીંગ તેલ 190/L, ઘઉં 36/kg. Uneven chalk, a smudge. |
| board_chai | 256 x 128 | Handwritten chai rates: ચા 12, મસાલા ચા 18, ખારી 5, બન મસ્કા 25, પાણી free. |

## v2 additions: columns 8-15 (the right half)

### Rows 0-2: 24 more pack faces, 128 x 128 (same rules as the 40 above)

| Trade | Cells (name: brand, product, Gujarati) |
|---|---|
| Pharmacy (8) | ph_para SHEETAL Fever Tabs 500 તાવની ગોળી; ph_cough KANTH Cough Syrup ખાંસીની દવા; ph_ors JALJEEVAN ORS Orange; ph_bandage SURAKSHA Bandage Roll પાટો; ph_vit URJA Vitamin D3; ph_balm THANDAK Pain Balm બામ; ph_eye NAYAN Eye Drops; ph_ear SHRUTI Ear Care Kit (with the ear glyph) |
| Stationery (6) | st_note_long VIDYA Long Book 200p; st_note_small VIDYA Rough Book; st_pens LEKHAN Blue Pens x10; st_pencils LEKHAN Pencils HB; st_geometry KONA Geometry Box; st_glue JODO Paper Glue |
| Hardware (5) | hw_paint_red RANGOLI Enamel Red; hw_paint_white RANGOLI Wall White; hw_nails MAJBOOT Wire Nails 2"; hw_adhesive JODO Wood Adhesive લાકડાનો ગુંદર (not a real adhesive brand's name or look); hw_bulb PRAKASH LED Bulb 9W |
| Electronics (5) | el_phone VANI Talk Phone 5; el_charger VANI Fast Charger; el_hearplus HEAR+ Ear Link Buds; el_cable TAAR Data Cable 1m; el_soundmod URA Sound Module |

Medicine packs: plain and clinical (white ground, one colour band), never a real pharma company's livery; no real
drug brand names (generic words only). Phones: no real phone maker's shape, logo or wordmark.

### Rows 3-6: eight fascia signs, 512 x 128 (shown 3.0 x 0.6 m)

| Cell | Gujarati | English | Line 3 | Ground / ink |
|---|---|---|---|---|
| sign_cloth | શ્રી અંબિકા ક્લોથ સ્ટોર | SHREE AMBIKA CLOTH STORE | Sarees · Dress material · Bandhani | maroon / gold |
| sign_hardware | મજબૂત હાર્ડવેર | MAJBOOT HARDWARE & PAINTS | Tools · Pipes · Paints · Solar fittings | charcoal / yellow |
| sign_pharmacy | સંજીવની મેડિકલ સ્ટોર | SANJEEVANI MEDICAL STORE | 24 hr · Hearing-aid cells · Sound-Pay | white / green, with a plain green cross (not a Red Cross emblem: green, square-ended) |
| sign_electronics | વાણી મોબાઈલ રિપેરિંગ | VANI MOBILE & EAR-LINK REPAIR | Phones · Ear links · Sound modules | night blue / teal |
| sign_sweets | જલારામ સ્વીટ માર્ટ | JALARAM SWEET MART | Pure ghee sweets · Farsan · Since 2262 | saffron / deep red |
| sign_tailor | કારીગર ટેલર્સ | KARIGAR TAILORS | Gents · Ladies · Alterations in 1 day | off-white / navy |
| sign_stationery | વિદ્યા સ્ટેશનરી | VIDYA STATIONERY & PRINT-COPY (never "Xerox": a trademark) | Books · Print-copy · School supplies | blue / white |
| sign_closed | ભાડે આપવાની છે | SHOP TO LET | Contact: Patel, upstairs | faded cream / red, sun-bleached, the old sign's ghost lettering showing through |

### Row 7, columns 8-15: notices, prints and boards

| Cell | Size | Content |
|---|---|---|
| notice_to_let | 128 x 128 | A handwritten TO LET / ભાડે paper notice, taped, a little torn. |
| sweets_box | 128 x 128 | The Jalaram sweet-box lid print (shown framed on the sweet shop wall). |
| green_cross | 128 x 128 | The pharmacy's lit green cross panel. |
| ad_hear | 128 x 128 | HEAR+ ear-link tin ad: "સાંભળો સાફ" (hear clearly), the sound-wave glyph. |
| board_tailor | 256 x 128 | Handwritten chalk rates: શર્ટ Shirt 450, પેન્ટ Pant 500, બ્લાઉઝ Blouse 350, ઓલ્ટર Alter 80, ફોલ Fall 40. |
| board_copy | 256 x 128 | Handwritten: કોપી Copy 2, કલર Colour 10, પ્રિન્ટ Print 5, લેમિનેશન Laminate 30, સ્પાઈરલ Spiral 40. |

Pixel rects for every cell are in `ShopAtlas_v2.json` (`px` = x, y, w, h from the top left).

## Later, same format (not now)

- Price-strip labels for shelf edges (a 2048 x 64 strip).
- A street atlas of shopfront cards (the far LOD), made by our renderer, not by hand.

## Acceptance

- Drop-in: same size, same cell rects. The building-set session re-renders the twelve shops (both the
  4-material and the single-texture builds) and checks:
  - the Gujarati shaping;
  - legibility at 512;
  - no real-brand resemblance;
  - no repetition across the 64 faces.
