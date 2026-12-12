"""Shop atlas v2 (2048 x 1024; v1 was the left half): one texture for every printed thing in a Kesar shop (system Python + Pillow with raqm shaping).

    python3 -I Tools/blender/shop_atlas.py BuildingApproval/InteriorLibrary_v1/ATLAS

v1 (ShopAtlas_v1.png/json, 1024) is kept as delivered; v2 keeps every v1 cell at the same pixel rect in its left half.

Interim, procedurally drawn **placeholders** for the Codex texture request (ATLAS/CODEX_TEXTURE_REQUEST.md): the
cell map (ShopAtlas_v1.json) is the contract, so Codex's painted atlas drops in over this file with no model change.
All brands, names and slogans are original and fictional (Vara Basin, ~2300); no real brand, logo or trade dress.

Layout (128 px cells, PIL origin top-left; the JSON gives UV rects with v up, as Blender and Unity read them):
- rows 0-4: 40 pack faces (8 per row): oil, tea, rice, flour, sugar, soap, detergent, biscuits, masala, snacks, matches,
  incense, toothpaste, a 2300 battery cell and a water-tab sachet;
- rows 5-6: 4 shop fascia signs, 512 x 128 each, English only (v5);
- row 7: 2 calendars, 2 advertisement posters, a handwritten kirana rate board (2 cells) and a chai rate board (2 cells).
"""
import json, random, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT = Path(sys.argv[1] if len(sys.argv) > 1 else 'BuildingApproval/InteriorLibrary_v1/ATLAS')
OUT.mkdir(parents=True, exist_ok=True)
NW, N, C = 2048, 1024, 128
# v5 (his brief 2026-12-10): English only; the Gujarati fonts are no longer loaded and no Gujarati text is drawn.
EN = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
ENC = '/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf'
HAND = '/usr/share/fonts/truetype/dejavu/DejaVuSerif-Italic.ttf'


def font(path, size):
    try:
        return ImageFont.truetype(path, size, layout_engine=ImageFont.Layout.RAQM)
    except OSError:
        return ImageFont.truetype(EN, size)


def fit(d, text, path, box_w, size, min_size=8):
    while size > min_size:
        f = font(path, size)
        if d.textlength(text, font=f) <= box_w:
            return f
        size -= 1
    return font(path, min_size)


def centred(d, cx, y, text, path, w, size, fill):
    f = fit(d, text, path, w, size)
    tw = d.textlength(text, font=f)
    d.text((cx - tw / 2, y), text, font=f, fill=fill)


img = Image.new('RGB', (NW, N), (235, 232, 224))
d = ImageDraw.Draw(img)
cells = {}


def cell(name, col, row, w=1, h=1):
    x, y = col * C, row * C
    cells[name] = dict(px=[x, y, w * C, h * C], uv=[x / NW, 1 - (y + h * C) / N, (x + w * C) / NW, 1 - y / N])
    return x, y, w * C, h * C


# ---------------------------------------------------------------------- 40 pack faces (fictional brands)
PACKS = [  # id, brand, product (English), product (Gujarati), ground, band, ink, motif
    ('oil_kesar', 'KESAR GOLD', 'Groundnut Oil', '', (230, 180, 40), (150, 40, 20), (60, 20, 10), 'drop'),
    ('oil_sabar', 'SABAR', 'Cotton Oil', '', (240, 220, 120), (30, 110, 60), (20, 50, 20), 'drop'),
    ('tea_vara', 'VARA CHAI', 'Strong Leaf', '', (150, 30, 30), (230, 190, 60), (250, 240, 220), 'leaf'),
    ('tea_himra', 'HIMRA', 'Mountain Tea', '', (30, 80, 50), (200, 170, 80), (240, 240, 220), 'leaf'),
    ('rice_narmada', 'NARMADA', 'Kolam Rice', '', (245, 245, 235), (40, 90, 160), (30, 50, 100), 'grain'),
    ('atta_sabar', 'SABAR', 'Chakki Atta', '', (240, 210, 150), (170, 90, 30), (90, 40, 10), 'grain'),
    ('sugar_tovan', 'TOVAN', 'Sugar 1 kg', '', (250, 250, 250), (200, 40, 50), (120, 20, 30), 'cube'),
    ('salt_ran', 'RAN', 'Sea Salt', '', (230, 240, 250), (30, 100, 180), (20, 60, 120), 'cube'),
    ('soap_luma', 'LUMA', 'Neem Soap', '', (60, 150, 80), (240, 240, 230), (20, 60, 30), 'circle'),
    ('soap_aroha', 'AROHA', 'Rose Bar', '', (230, 120, 150), (250, 240, 240), (110, 30, 60), 'circle'),
    ('det_shubh', 'SHUBH', 'Wash Powder', '', (40, 90, 200), (250, 210, 40), (250, 250, 250), 'burst'),
    ('det_nila', 'NILA', 'Blue Liquid', '', (90, 60, 170), (200, 230, 250), (250, 250, 250), 'burst'),
    ('bisc_mohan', 'MOHAN', 'Glucose Biscuit', '', (250, 220, 90), (190, 30, 30), (120, 20, 20), 'rect'),
    ('bisc_luma', 'LUMA', 'Cream Bite', '', (90, 50, 30), (240, 200, 140), (250, 230, 200), 'rect'),
    ('rusk_khari', 'KHARI HOUSE', 'Butter Khari', '', (240, 200, 110), (120, 70, 30), (80, 40, 10), 'rect'),
    ('masala_tovan', 'TOVAN', 'Garam Masala', '', (170, 40, 30), (240, 160, 40), (250, 230, 200), 'star'),
    ('masala_haldi', 'TOVAN', 'Haldi', '', (240, 180, 20), (170, 40, 30), (100, 30, 10), 'star'),
    ('chilli_lal', 'LAL', 'Chilli Powder', '', (200, 30, 20), (250, 220, 200), (250, 240, 230), 'star'),
    ('snack_chevdo', 'KESAR', 'Chevdo', '', (250, 140, 30), (40, 120, 60), (60, 30, 10), 'burst'),
    ('snack_gathiya', 'BHAVNA', 'Gathiya', '', (250, 210, 60), (200, 60, 30), (90, 30, 10), 'burst'),
    ('match_dipak', 'DIPAK', 'Safety Matches', '', (200, 40, 40), (250, 210, 60), (250, 250, 240), 'flame'),
    ('agarbatti', 'SUGANDH', 'Incense', '', (110, 40, 120), (240, 190, 80), (250, 240, 220), 'flame'),
    ('paste_danta', 'DANTA', 'Herbal Paste', '', (250, 250, 250), (40, 150, 120), (20, 80, 60), 'circle'),
    ('cell_ura', 'URA CELL', 'Solar Cell 4h', '', (30, 35, 40), (40, 200, 190), (220, 250, 250), 'bolt'),
    ('watertab', 'NIRMAL', 'Water Tabs', '', (200, 235, 250), (30, 130, 200), (20, 70, 120), 'drop'),
    ('milk_dhenu', 'DHENU', 'Milk Powder', '', (240, 245, 250), (40, 80, 170), (30, 50, 120), 'drop'),
    ('ghee_shuddh', 'SHUDDH', 'Desi Ghee', '', (240, 200, 90), (40, 110, 50), (60, 40, 10), 'drop'),
    ('dal_toor', 'NARMADA', 'Toor Dal', '', (250, 230, 160), (190, 120, 30), (90, 50, 10), 'grain'),
    ('poha', 'SABAR', 'Poha', '', (245, 240, 220), (220, 110, 30), (110, 50, 10), 'grain'),
    ('noodle_vroom', 'VROOM', '2-Min Noodles', '', (250, 200, 30), (200, 30, 30), (120, 20, 10), 'burst'),
    ('cola_basin', 'BASIN FIZZ', 'Cola', '', (120, 20, 20), (250, 250, 250), (250, 250, 250), 'circle'),
    ('lemon_nimbu', 'NIMBU', 'Lemon Soda', '', (200, 230, 60), (40, 120, 40), (30, 70, 20), 'circle'),
    ('shampoo_kesh', 'KESH', 'Shampoo', '', (40, 60, 130), (200, 180, 250), (250, 250, 250), 'drop'),
    ('oil_hair', 'NAVYA', 'Coconut Hair Oil', '', (250, 250, 245), (40, 140, 90), (30, 80, 50), 'drop'),
    ('candle_jyot', 'JYOT', 'Candles', '', (250, 245, 230), (200, 60, 40), (120, 30, 20), 'flame'),
    ('jaggery', 'GAAM', 'Jaggery', '', (150, 90, 40), (240, 200, 120), (250, 240, 220), 'cube'),
    ('besan', 'SABAR', 'Besan', '', (250, 220, 80), (150, 60, 20), (90, 40, 10), 'grain'),
    ('papad', 'SAKHI', 'Papad', '', (240, 230, 200), (180, 30, 30), (110, 20, 20), 'circle'),
    ('pickle', 'BA NU', 'Mango Pickle', '', (220, 120, 20), (60, 120, 40), (60, 30, 10), 'star'),
    ('cell_ura2', 'URA CELL', 'Hearing Aid Cell', '', (240, 240, 245), (40, 200, 190), (30, 60, 70), 'bolt'),
]
assert len(PACKS) == 40
for i, (pid, brand, prod, gu, ground, band, ink, motif) in enumerate(PACKS):
    x, y, w, h = cell(f'pack_{pid}', i % 8, i // 8)
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=ground)
    d.rectangle((x, y + 4, x + w - 1, y + 34), fill=band)                        # brand band
    lum = lambda c: 0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2]
    centred(d, x + w / 2, y + 8, brand, ENC, w - 10, 20, (255, 255, 255) if lum(band) < 140 else (25, 20, 15))
    cx, cy = x + w / 2, y + 66
    if motif == 'drop':
        d.ellipse((cx - 14, cy - 6, cx + 14, cy + 22), fill=band); d.polygon([(cx - 12, cy + 2), (cx + 12, cy + 2), (cx, cy - 22)], fill=band)
    elif motif == 'leaf':
        d.ellipse((cx - 24, cy - 12, cx + 24, cy + 12), fill=band); d.line((cx - 24, cy, cx + 24, cy), fill=ground, width=2)
    elif motif == 'grain':
        for k in range(5):
            d.ellipse((cx - 30 + k * 12, cy - 8 + (k % 2) * 6, cx - 22 + k * 12, cy + 8 + (k % 2) * 6), fill=band)
    elif motif == 'cube':
        d.polygon([(cx, cy - 20), (cx + 20, cy - 8), (cx, cy + 4), (cx - 20, cy - 8)], fill=band)
        d.polygon([(cx - 20, cy - 8), (cx, cy + 4), (cx, cy + 24), (cx - 20, cy + 12)], fill=ink)
    elif motif == 'circle':
        d.ellipse((cx - 20, cy - 20, cx + 20, cy + 20), fill=band); d.ellipse((cx - 10, cy - 10, cx + 10, cy + 10), fill=ground)
    elif motif == 'burst':
        pts = []
        for k in range(16):
            r = 26 if k % 2 == 0 else 14
            a = k * 3.14159 / 8
            pts.append((cx + r * __import__('math').cos(a), cy + r * __import__('math').sin(a)))
        d.polygon(pts, fill=band)
    elif motif == 'star':
        d.regular_polygon((cx, cy, 22), 5, fill=band)
    elif motif == 'flame':
        d.ellipse((cx - 10, cy - 4, cx + 10, cy + 22), fill=band); d.polygon([(cx - 9, cy + 6), (cx + 9, cy + 6), (cx, cy - 22)], fill=band)
    elif motif == 'bolt':
        d.polygon([(cx + 6, cy - 24), (cx - 12, cy + 4), (cx, cy + 4), (cx - 6, cy + 24), (cx + 12, cy - 4), (cx, cy - 4)], fill=band)
    else:
        d.rectangle((cx - 22, cy - 14, cx + 22, cy + 14), fill=band)
    centred(d, x + w / 2, y + 92, prod, EN, w - 8, 16, ink)                       # v5: English only (his brief)
    d.rectangle((x, y, x + w - 1, y + h - 1), outline=tuple(max(0, c - 40) for c in ground))

# ---------------------------------------------------------------------- shop signs (English only (v5))
SIGNS = [
    ('sign_kirana_a', '', 'PATEL PROVISION STORE', 'Est. 2241  ·  Kesar, Vara Basin', (180, 35, 25), (250, 205, 50), (250, 245, 230)),
    ('sign_kirana_b', '', 'SHREE MAHALAXMI GENERAL STORE', 'Sound-Pay  ·  Home delivery', (30, 70, 150), (250, 250, 250), (250, 210, 60)),
    ('sign_chai_a', '', 'RAMESH TEA STALL', 'Masala Chai · Khari · Bun Maska', (240, 195, 40), (170, 30, 20), (60, 30, 10)),
    ('sign_chai_b', '', 'GUJARAT CHAI CORNER', 'Since 2289  ·  Kulhad & Cutting', (245, 245, 240), (30, 70, 150), (200, 40, 40)),
]
for i, (sid, gu, en, sub, ground, ink, sub_ink) in enumerate(SIGNS):
    x, y, w, h = cell(sid, (i % 2) * 4, 5 + i // 2, 4, 1)
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=ground)
    d.rectangle((x + 4, y + 4, x + w - 5, y + h - 5), outline=ink, width=3)
    centred(d, x + w / 2, y + 22, en, EN, w - 40, 44, ink)                        # v5: English only, the name fills the board
    centred(d, x + w / 2, y + 90, sub, EN, w - 60, 16, sub_ink)

# ---------------------------------------------------------------------- calendars, ads, handwritten boards
for k, (title, art) in enumerate((('2301', (40, 120, 160)), ('2301', (190, 80, 40)))):
    x, y, w, h = cell(f'calendar_{k}', k, 7)
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=(248, 246, 240))
    d.rectangle((x + 6, y + 6, x + w - 7, y + 62), fill=art)
    d.ellipse((x + 40, y + 14, x + 88, y + 58), fill=(250, 210, 80))           # a sun over the basin (deity prints: texture job)
    centred(d, x + w / 2, y + 64, f'SEPTEMBER  {title}', EN, w - 10, 14, (150, 30, 30))
    for r in range(4):
        for c in range(7):
            d.rectangle((x + 8 + c * 16, y + 84 + r * 10, x + 20 + c * 16, y + 91 + r * 10), fill=(120, 120, 120) if (r * 7 + c) % 6 else (200, 40, 40))
ADS = [('ad_ura', 'URA CELL', 'Sunlight in your pocket', '', (20, 25, 30), (40, 210, 200)),
       ('ad_vara', 'VARA CHAI', 'Wake the basin', '', (150, 25, 25), (240, 200, 60))]
for k, (aid, brand, line, gu, ground, ink) in enumerate(ADS):
    x, y, w, h = cell(aid, 2 + k, 7)
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=ground)
    d.ellipse((x + 34, y + 8, x + 94, y + 60), fill=ink)
    centred(d, x + w / 2, y + 64, brand, ENC, w - 10, 20, ink)
    centred(d, x + w / 2, y + 94, line, EN, w - 10, 13, (230, 230, 230))
BOARDS = [('board_kirana', [('', 'Rice', '48/kg'), ('', 'Toor', '132/kg'), ('', 'Sugar', '44/kg'), ('', 'Oil', '190/L'), ('', 'Wheat', '36/kg')],
           (40, 55, 45)),
          ('board_chai', [('', 'Cutting', '12'), ('', 'Masala', '18'), ('', 'Khari', '5'), ('', 'Bun Maska', '25'), ('', 'Water', 'free')],
           (30, 35, 40))]
for k, (bid, rows, slate) in enumerate(BOARDS):
    x, y, w, h = cell(bid, 4 + 2 * k, 7, 2, 1)
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=(120, 80, 45))
    d.rectangle((x + 6, y + 6, x + w - 7, y + h - 7), fill=slate)
    rng = random.Random(k)
    for r, (gu, en, price) in enumerate(rows):
        yy = y + 10 + r * 22
        d.text((x + 14 + rng.randint(-2, 2), yy), en, font=font(HAND, 16), fill=(245, 245, 235))   # v5: English only
        d.text((x + 196 + rng.randint(-2, 2), yy), price, font=font(HAND, 15), fill=(250, 220, 90))

# ====================================================================== v2: the right half, the eight other trades
import math as _m
PACKS2 = [  # pharmacy (8)
    ('ph_para', 'SHEETAL', 'Fever Tabs 500', '', (250, 250, 250), (30, 130, 90), (20, 70, 50), 'circle'),
    ('ph_cough', 'KANTH', 'Cough Syrup', '', (230, 120, 40), (250, 240, 220), (90, 40, 10), 'drop'),
    ('ph_ors', 'JALJEEVAN', 'ORS Orange', '', (250, 160, 40), (40, 110, 180), (250, 250, 250), 'drop'),
    ('ph_bandage', 'SURAKSHA', 'Bandage Roll', '', (240, 240, 245), (200, 40, 50), (120, 20, 30), 'rect'),
    ('ph_vit', 'URJA', 'Vitamin D3', '', (250, 210, 60), (200, 80, 30), (90, 40, 10), 'star'),
    ('ph_balm', 'THANDAK', 'Pain Balm', '', (40, 120, 70), (240, 220, 80), (250, 250, 230), 'circle'),
    ('ph_eye', 'NAYAN', 'Eye Drops', '', (210, 230, 250), (40, 90, 170), (20, 50, 110), 'drop'),
    ('ph_ear', 'SHRUTI', 'Ear Care Kit', '', (240, 240, 250), (40, 200, 190), (30, 70, 80), 'bolt'),
    # stationery (6)
    ('st_note_long', 'VIDYA', 'Long Book 200p', '', (40, 90, 170), (250, 210, 60), (250, 250, 250), 'rect'),
    ('st_note_small', 'VIDYA', 'Rough Book', '', (200, 60, 60), (250, 240, 200), (250, 250, 250), 'rect'),
    ('st_pens', 'LEKHAN', 'Blue Pens x10', '', (250, 250, 250), (30, 70, 160), (20, 40, 100), 'bolt'),
    ('st_pencils', 'LEKHAN', 'Pencils HB', '', (250, 220, 40), (40, 40, 40), (40, 30, 10), 'bolt'),
    ('st_geometry', 'KONA', 'Geometry Box', '', (60, 160, 200), (250, 250, 250), (20, 60, 90), 'star'),
    ('st_glue', 'JODO', 'Paper Glue', '', (250, 250, 245), (240, 130, 30), (120, 60, 10), 'drop'),
    # hardware (5)
    ('hw_paint_red', 'RANGOLI', 'Enamel Red', '', (200, 40, 30), (250, 250, 250), (250, 250, 250), 'drop'),
    ('hw_paint_white', 'RANGOLI', 'Wall White', '', (245, 245, 240), (40, 90, 170), (30, 50, 110), 'drop'),
    ('hw_nails', 'MAJBOOT', 'Wire Nails 2"', '', (120, 125, 130), (250, 200, 40), (30, 30, 30), 'star'),
    ('hw_adhesive', 'JODO', 'Wood Adhesive', '', (250, 250, 250), (40, 130, 60), (20, 70, 30), 'circle'),
    ('hw_bulb', 'PRAKASH', 'LED Bulb 9W', '', (40, 60, 120), (250, 220, 60), (250, 250, 250), 'flame'),
    # electronics (5)
    ('el_phone', 'VANI', 'Talk Phone 5', '', (30, 30, 35), (40, 200, 190), (240, 250, 250), 'rect'),
    ('el_charger', 'VANI', 'Fast Charger', '', (245, 245, 245), (40, 200, 190), (30, 60, 70), 'bolt'),
    ('el_hearplus', 'HEAR+', 'Ear Link Buds', '', (20, 25, 30), (250, 160, 40), (250, 240, 220), 'circle'),
    ('el_cable', 'TAAR', 'Data Cable 1m', '', (250, 250, 250), (200, 40, 40), (100, 20, 20), 'bolt'),
    ('el_soundmod', 'URA', 'Sound Module', '', (30, 35, 40), (40, 200, 190), (220, 250, 250), 'bolt'),
]


def draw_pack(name, col, row, brand, prod, gu, ground, band, ink, motif):
    x, y, w, h = cell(name, col, row)
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=ground)
    d.rectangle((x, y + 4, x + w - 1, y + 34), fill=band)
    lum = lambda c: 0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2]
    centred(d, x + w / 2, y + 8, brand, ENC, w - 10, 20, (255, 255, 255) if lum(band) < 140 else (25, 20, 15))
    cx, cy = x + w / 2, y + 66
    if motif == 'drop':
        d.ellipse((cx - 14, cy - 6, cx + 14, cy + 22), fill=band); d.polygon([(cx - 12, cy + 2), (cx + 12, cy + 2), (cx, cy - 22)], fill=band)
    elif motif == 'circle':
        d.ellipse((cx - 20, cy - 20, cx + 20, cy + 20), fill=band); d.ellipse((cx - 10, cy - 10, cx + 10, cy + 10), fill=ground)
    elif motif == 'star':
        d.regular_polygon((cx, cy, 22), 5, fill=band)
    elif motif == 'flame':
        d.ellipse((cx - 10, cy - 4, cx + 10, cy + 22), fill=band); d.polygon([(cx - 9, cy + 6), (cx + 9, cy + 6), (cx, cy - 22)], fill=band)
    elif motif == 'bolt':
        d.polygon([(cx + 6, cy - 24), (cx - 12, cy + 4), (cx, cy + 4), (cx - 6, cy + 24), (cx + 12, cy - 4), (cx, cy - 4)], fill=band)
    else:
        d.rectangle((cx - 22, cy - 14, cx + 22, cy + 14), fill=band)
    centred(d, x + w / 2, y + 92, prod, EN, w - 8, 16, ink)                       # v5: English only (his brief)


for i, (pid, *rest) in enumerate(PACKS2):
    draw_pack(f'pack_{pid}', 8 + i % 8, i // 8, *rest)
SIGNS2 = [
    ('sign_cloth', '', 'SHREE AMBIKA CLOTH STORE', 'Sarees · Dress material · Bandhani', (120, 20, 60), (250, 220, 120), (250, 240, 230)),
    ('sign_hardware', '', 'MAJBOOT HARDWARE & PAINTS', 'Tools · Pipes · Paints · Solar fittings', (40, 40, 45), (250, 200, 40), (230, 230, 230)),
    ('sign_pharmacy', '', 'SANJEEVANI MEDICAL STORE', '24 hr · Hearing-aid cells · Sound-Pay', (240, 250, 245), (30, 130, 80), (40, 90, 170)),
    ('sign_electronics', '', 'VANI MOBILE & EAR-LINK REPAIR', 'Phones · Ear links · Sound modules', (25, 30, 40), (40, 210, 200), (250, 200, 60)),
    ('sign_sweets', '', 'JALARAM SWEET MART', 'Pure ghee sweets · Farsan · Since 2262', (250, 160, 30), (150, 20, 20), (90, 30, 10)),
    ('sign_tailor', '', 'KARIGAR TAILORS', 'Gents · Ladies · Alterations in 1 day', (230, 230, 220), (40, 60, 120), (150, 40, 40)),
    ('sign_stationery', '', 'VIDYA STATIONERY & PRINT-COPY', 'Books · Print-copy · School supplies', (40, 90, 170), (250, 250, 250), (250, 210, 60)),
    ('sign_closed', '', 'SHOP TO LET', 'Contact: Patel, upstairs', (230, 225, 215), (160, 30, 30), (60, 60, 60)),
]
for i, (sid, gu, en, sub, ground, ink, sub_ink) in enumerate(SIGNS2):
    x, y, w, h = cell(sid, 8 + (i % 2) * 4, 3 + i // 2, 4, 1)
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=ground)
    d.rectangle((x + 4, y + 4, x + w - 5, y + h - 5), outline=ink, width=3)
    centred(d, x + w / 2, y + 22, en, EN, w - 40, 44, ink)                        # v5: English only, the name fills the board
    centred(d, x + w / 2, y + 90, sub, EN, w - 60, 16, sub_ink)
# row 7 right: to-let notice, sweets box lid, green cross, hearing poster, tailor rate board (2), copy rate board (2)
x, y, w, h = cell('notice_to_let', 8, 7)
d.rectangle((x, y, x + w - 1, y + h - 1), fill=(250, 248, 240)); centred(d, x + 64, y + 14, 'SHOP', EN, 110, 34, (170, 30, 30))
centred(d, x + 64, y + 66, 'TO LET', EN, 110, 24, (40, 40, 40)); centred(d, x + 64, y + 100, 'ask upstairs', HAND, 110, 13, (60, 60, 60))
x, y, w, h = cell('sweets_box', 9, 7)
d.rectangle((x, y, x + w - 1, y + h - 1), fill=(250, 200, 60)); d.ellipse((x + 24, y + 14, x + 104, y + 94), outline=(170, 30, 30), width=6)
centred(d, x + 64, y + 36, 'JALARAM', ENC, 100, 20, (150, 20, 20)); centred(d, x + 64, y + 100, 'SWEET MART', ENC, 110, 14, (150, 20, 20))
x, y, w, h = cell('green_cross', 10, 7)
d.rectangle((x, y, x + w - 1, y + h - 1), fill=(240, 250, 245)); d.rectangle((x + 50, y + 16, x + 78, y + 112), fill=(30, 160, 80)); d.rectangle((x + 16, y + 50, x + 112, y + 78), fill=(30, 160, 80))
x, y, w, h = cell('ad_hear', 11, 7)
d.rectangle((x, y, x + w - 1, y + h - 1), fill=(20, 25, 30))
for r in (14, 26, 38):
    d.arc((x + 64 - r, y + 44 - r, x + 64 + r, y + 44 + r), 300, 60, fill=(40, 210, 200), width=4)
centred(d, x + 64, y + 84, 'HEAR+', ENC, 110, 20, (250, 160, 40)); centred(d, x + 64, y + 108, 'Hear it clearly', EN, 110, 12, (240, 240, 240))
for k, (bid, rows, slate) in enumerate((
        ('board_tailor', [('', 'Shirt', '450'), ('', 'Pant', '500'), ('', 'Blouse', '350'), ('', 'Alter', '80'), ('', 'Fall', '40')], (30, 35, 40)),
        ('board_copy', [('', 'Copy', '2'), ('', 'Colour', '10'), ('', 'Print', '5'), ('', 'Laminate', '30'), ('', 'Spiral', '40')], (40, 55, 45)))):
    x, y, w, h = cell(bid, 12 + 2 * k, 7, 2, 1)
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=(120, 80, 45)); d.rectangle((x + 6, y + 6, x + w - 7, y + h - 7), fill=slate)
    rng = random.Random(10 + k)
    for r, (gu, en, price) in enumerate(rows):
        yy = y + 10 + r * 22
        d.text((x + 14 + rng.randint(-2, 2), yy), en, font=font(HAND, 16), fill=(245, 245, 235))   # v5: English only
        d.text((x + 196 + rng.randint(-2, 2), yy), price, font=font(HAND, 15), fill=(250, 220, 90))

img.save(OUT / 'ShopAtlas_v2.png')
(OUT / 'ShopAtlas_v2.json').write_text(json.dumps(dict(size=[NW, N], cell=C, note='placeholder art (procedural); Codex replaces the PNG, the cell map stays. '
                                                       'v2 = v1 (left half, same pixel rects) + the eight trades (right half)',
                                                       packs=[p[0] for p in PACKS] + [p[0] for p in PACKS2], cells=cells), indent=1))
print('atlas', OUT / 'ShopAtlas_v2.png', len(cells), 'cells')
