"""Finish-pass graphics for the Kesar Crime-Data Station (signs, terminal screens and labels, the listening-wall sample
display), drawn with PIL into BuildingApproval/KesarCrimeDataStation_v1/FINISH/. English only. The DejaVu fonts are free
(Bitstream Vera licence); note them in LICENSES.md before production use.

    python3 -I Tools/blender/crime_station_textures.py
"""
import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parents[2] / 'BuildingApproval' / 'KesarCrimeDataStation_v1' / 'FINISH'
OUT.mkdir(parents=True, exist_ok=True)
BOLD, REG, MONO = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', \
    '/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf'

# Kesar civic palette: indigo for the institution, saffron for wayfinding, teal for records, warm white ground
INDIGO, INDIGO_DK = (40, 52, 92), (26, 33, 62)
SAFFRON, SAFFRON_SOFT = (222, 140, 48), (240, 198, 140)
TEAL, TEAL_SOFT = (46, 128, 132), (164, 208, 206)
WARM = (246, 240, 228)


def font(path, size):
    return ImageFont.truetype(path, size)


def centred(d, box, text, f, fill):
    x0, y0, x1, y1 = box
    w, h = d.textbbox((0, 0), text, font=f)[2:]
    d.text((x0 + (x1 - x0 - w) / 2, y0 + (y1 - y0 - h) / 2 - h * 0.1), text, font=f, fill=fill)


def emblem(d, cx, cy, r, ring, fill):
    """The station emblem: a stepped-arch shield with a sound wave inside (hearing-first policing)."""
    d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=ring, width=max(2, r // 9))
    for k in range(3):
        rr = r * (0.28 + 0.2 * k)
        d.arc((cx - rr, cy - rr, cx + rr, cy + rr), 200, 340, fill=fill, width=max(2, r // 14))
    d.ellipse((cx - r * 0.1, cy - r * 0.1, cx + r * 0.1, cy + r * 0.1), fill=fill)


# 1. fascia sign over the portico (10 m x 1 m on the balcony parapet): 4096 x 410
W, H = 4096, 410
im = Image.new('RGB', (W, H), INDIGO); d = ImageDraw.Draw(im)
d.rectangle((0, H - 34, W, H), fill=SAFFRON)
emblem(d, 230, H // 2 - 14, 150, SAFFRON, WARM)
d.text((440, 40), 'KESAR POLICE', font=font(BOLD, 190), fill=WARM)
d.text((440, 250), 'CRIME-DATA STATION', font=font(BOLD, 96), fill=SAFFRON_SOFT)
d.text((2350, 270), 'Station Road  .  Open to the public', font=font(REG, 72), fill=WARM)
im.save(OUT / 'Sign_Fascia.png')

# 2. pylon sign on the bazaar side of the forecourt (0.9 m x 2.4 m face): 512 x 1365
W, H = 512, 1365
im = Image.new('RGB', (W, H), INDIGO); d = ImageDraw.Draw(im)
d.rectangle((0, 0, W, 60), fill=SAFFRON)
emblem(d, W // 2, 300, 170, SAFFRON, WARM)
for i, (t, s, c) in enumerate((('KESAR', 120, WARM), ('POLICE', 120, WARM), ('CRIME-DATA', 70, SAFFRON_SOFT), ('STATION', 70, SAFFRON_SOFT))):
    centred(d, (0, 520 + i * 150, W, 520 + i * 150 + 140), t, font(BOLD, s), c)
centred(d, (0, 1150, W, 1230), 'Reception  >', font(REG, 54), WARM)
centred(d, (0, 1230, W, 1310), 'Fines & Records  >', font(REG, 46), WARM)
im.save(OUT / 'Sign_Pylon.png')


# 3. terminal header labels and screens
def terminal(name, label, accent, soft, icon, lines):
    hw, hh = 600, 200                                       # header (0.6 x 0.2 m)
    hd = Image.new('RGB', (hw, hh), accent); d = ImageDraw.Draw(hd)
    icon(d, 95, hh // 2, 62, WARM)
    d.text((175, 52), label, font=font(BOLD, 74), fill=WARM)
    hd.save(OUT / f'Terminal_{name}_Header.png')
    sw, sh = 512, 380                                       # screen
    sc = Image.new('RGB', (sw, sh), (18, 22, 30)); d = ImageDraw.Draw(sc)
    d.rectangle((0, 0, sw, 70), fill=accent)
    d.text((22, 12), label, font=font(BOLD, 44), fill=WARM)
    for i, t in enumerate(lines):
        y = 100 + i * 62
        d.rounded_rectangle((22, y, sw - 22, y + 50), radius=10, fill=(36, 42, 56), outline=soft, width=2)
        d.text((40, y + 9), t, font=font(REG, 28), fill=WARM)
    sc.save(OUT / f'Terminal_{name}_Screen.png')


def coin_icon(d, cx, cy, r, c):
    for k in range(3):
        y = cy + r * 0.45 - k * r * 0.35
        d.ellipse((cx - r * 0.75, y - r * 0.28, cx + r * 0.75, y + r * 0.28), outline=c, width=7)


def doc_icon(d, cx, cy, r, c):
    d.rectangle((cx - r * 0.6, cy - r * 0.85, cx + r * 0.6, cy + r * 0.85), outline=c, width=7)
    for k in range(4):
        y = cy - r * 0.5 + k * r * 0.33
        d.line((cx - r * 0.38, y, cx + r * 0.38, y), fill=c, width=6)


terminal('Fines', 'FINES', SAFFRON, SAFFRON_SOFT, coin_icon,
         ['Pay a fine by reference', 'Pay a shop balance owed', 'Receipts and refunds', 'Speak to an officer'])
terminal('Records', 'RECORDS', TEAL, TEAL_SOFT, doc_icon,
         ['See my record', 'Request a certificate', 'Report a lost item', 'Speak to an officer'])

# floor pads in front of each terminal (0.8 x 0.8 m): accent ring on a warm ground with the icon
for name, accent, icon in (('Fines', SAFFRON, coin_icon), ('Records', TEAL, doc_icon)):
    pad = Image.new('RGB', (512, 512), WARM); d = ImageDraw.Draw(pad)
    d.rounded_rectangle((20, 20, 492, 492), radius=60, outline=accent, width=26)
    icon(d, 256, 256, 150, accent)
    pad.save(OUT / f'Pad_{name}.png')

# 4. listening wall: the district map with location markers (left), the event panel and waveform (right)
random.seed(7)
W, H = 2048, 680
mp = Image.new('RGB', (W, H), (14, 20, 30)); d = ImageDraw.Draw(mp)
d.rectangle((0, 0, W, 64), fill=INDIGO_DK)
d.text((24, 10), 'KESAR DISTRICT  .  LIVE SOUND MAP', font=font(BOLD, 40), fill=WARM)
d.text((W - 520, 14), 'Heard in the last 5 min', font=font(REG, 30), fill=(170, 180, 200))
for k in range(-2, 30):                                     # blocks and streets
    x = 80 + k * 76 + random.randint(-6, 6)
    d.line((x, 70, x + random.randint(-60, 60), H), fill=(42, 54, 72), width=4)
for k in range(9):
    y = 110 + k * 66 + random.randint(-6, 6)
    d.line((0, y, W, y + random.randint(-30, 30)), fill=(42, 54, 72), width=4)
d.line((0, 420, W, 380), fill=(80, 96, 124), width=14)          # Station Road
d.text((40, 430), 'STATION ROAD', font=font(BOLD, 26), fill=(150, 165, 190))
d.line((980, 70, 940, H), fill=(80, 96, 124), width=10)         # Bazaar Lane
d.text((955, 120), 'BAZAAR LANE', font=font(BOLD, 24), fill=(150, 165, 190))
d.ellipse((1500, 450, 1620, 560), outline=(66, 110, 150), width=5)  # the old stepwell
d.text((1470, 570), 'OLD STEPWELL', font=font(REG, 22), fill=(120, 140, 170))
d.rectangle((1160, 360, 1260, 440), outline=SAFFRON_SOFT, width=4)  # this station
d.text((1150, 445), 'STATION', font=font(BOLD, 22), fill=SAFFRON_SOFT)
for (x, y, r, c, t) in ((958, 400, 56, SAFFRON, 'CRASH  0:42'), (620, 220, 30, (170, 180, 200), 'raised voices  3:10'),
                        (1780, 250, 26, (170, 180, 200), 'horn  4:05')):
    for k in range(3):                                         # pulse rings round each heard location
        rr = r * (1 + 0.55 * k)
        d.ellipse((x - rr, y - rr, x + rr, y + rr), outline=c, width=max(2, 6 - 2 * k))
    d.ellipse((x - 9, y - 9, x + 9, y + 9), fill=c)
    d.text((x + r + 14, y - 18), t, font=font(BOLD, 30), fill=c)
mp.save(OUT / 'ListeningWall_Map.png')

ev = Image.new('RGB', (W, H), (14, 20, 30)); d = ImageDraw.Draw(ev)
d.rectangle((0, 0, W, 64), fill=SAFFRON)
d.text((24, 10), 'SOUND EVENT 0417  .  PRIORITY: ATTEND', font=font(BOLD, 40), fill=INDIGO_DK)
rows = [('EVENT', 'Vehicle crash (impact, glass, horn)'), ('LOCATION', 'Station Road x Bazaar Lane  (heard by 3 mics)'),
        ('HEARD', '0:42 ago  .  confidence 0.86'), ('OFFENDER', 'NOT IDENTIFIED  -  needs a witness, report or camera'),
        ('ACTION', 'Patrol 2 sent to the location')]
for i, (k, v) in enumerate(rows):
    y = 96 + i * 74
    d.text((40, y), k, font=font(BOLD, 34), fill=SAFFRON_SOFT if k != 'OFFENDER' else (240, 120, 110))
    d.text((360, y), v, font=font(REG, 36), fill=WARM)
wy = 520                                                        # the waveform that triggered it
pts = []
for x in range(40, W - 40, 4):
    t = (x - 40) / (W - 80)
    amp = 22 + 120 * math.exp(-((t - 0.62) / 0.035) ** 2) + 50 * math.exp(-((t - 0.66) / 0.06) ** 2)
    pts.append((x, wy + amp * math.sin(x * 0.31) * (0.6 + 0.4 * random.random())))
d.line(pts, fill=TEAL_SOFT, width=3)
d.line((40 + 0.62 * (W - 80), wy - 150, 40 + 0.62 * (W - 80), wy + 150), fill=SAFFRON, width=3)
d.text((40, H - 50), 'Sound gives a place to look, never a name.', font=font(REG, 30), fill=(150, 165, 190))
ev.save(OUT / 'ListeningWall_Event.png')
print('wrote', sorted(p.name for p in OUT.glob('*.png')))
