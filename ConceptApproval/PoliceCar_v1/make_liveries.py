#!/usr/bin/env python3
"""Draws the three police livery concepts as SVG (side and top views). Concept art only.

Colours come from the approved Kesar Crime-Data Station identity (Tools/blender/crime_station_textures.py):
indigo (40,52,92), indigo dark (26,33,62), saffron (222,140,48), saffron soft (240,198,140), teal (46,128,132),
teal soft (164,208,206), on warm white. The emblem is the station's idea (a stepped-arch ring with a sound wave),
drawn fresh here. No brand marks, no real police insignia. Run: python3 make_liveries.py (writes beside itself).
The body outline is a generic four-door saloon at the reviewed cars' size (4.72 m long, about 1.79 m wide,
2.68 m wheelbase); it is not a trace of any model.
"""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
INDIGO, INDIGO_DK = "#28345C", "#1A213E"
SAFFRON, SAFFRON_SOFT = "#DE8C30", "#F0C68C"
TEAL, TEAL_SOFT = "#2E8084", "#A4D0CE"
WARM = "#F4EFE4"
GLASS, TYRE, TRIM = "#2B3640", "#1C1C1E", "#3A3D42"
RED, BLUE = "#E0261C", "#1F5BFF"
FONT = "DejaVu Sans, Verdana, Arial, sans-serif"

# Side view, driver's (right-hand) side, nose to the right. 180 px per metre; ground at y=380.
BODY_SIDE = ("M 80 348 L 78 272 Q 82 258 100 255 L 205 250 L 330 150 Q 340 143 355 143 L 552 141 Q 566 141 576 150 "
             "L 690 238 L 885 254 Q 918 262 925 292 L 922 348 L 826.7 350 A 70 70 0 1 0 699.3 350 "
             "L 344.7 350 A 70 70 0 1 0 217.3 350 Z")
WIN_REAR = "M 268 243 L 340 162 L 463 158 L 463 243 Z"
WIN_FRONT = "M 477 243 L 477 157 L 552 155 Q 560 155 566 161 L 662 243 Z"


def emblem_symbol():
    """Original emblem: a ring, a stepped arch inside it, a sound wave across the arch's opening."""
    return f"""<symbol id="emblem" viewBox="-20 -20 40 40">
  <circle r="18" fill="{INDIGO_DK}" stroke="{SAFFRON}" stroke-width="2.6"/>
  <path fill-rule="evenodd" fill="{WARM}" d="M -12 11 L -12 -1 L -8.5 -1 L -8.5 -6 L -4.5 -6 L -4.5 -10 L 4.5 -10 L 4.5 -6 L 8.5 -6 L 8.5 -1 L 12 -1 L 12 11 Z
     M -5 11 L -5 1 Q 0 -6 5 1 L 5 11 Z"/>
  <path d="M -15 5 q 2.5 -5 5 0 t 5 0 t 5 0 t 5 0 t 5 0 t 5 0" fill="none" stroke="{TEAL_SOFT}" stroke-width="1.6" stroke-linecap="round"/>
</symbol>"""


def wheels_side():
    out = []
    for cx in (281, 763):
        out.append(f'<circle cx="{cx}" cy="321" r="59" fill="{TYRE}"/>'
                   f'<circle cx="{cx}" cy="321" r="36" fill="#9A9EA3"/>'
                   f'<circle cx="{cx}" cy="321" r="9" fill="{TRIM}"/>')
        for k in range(5):
            out.append(f'<line x1="{cx}" y1="321" x2="{cx}" y2="289" stroke="{TRIM}" stroke-width="5" transform="rotate({k*72} {cx} 321)"/>')
    return "\n".join(out)


def lightbar_side():
    # Low-profile bar on the roof over the B pillar: red at the rear half, blue at the front half in this view.
    return (f'<rect x="418" y="128" width="96" height="14" rx="4" fill="{TRIM}"/>'
            f'<rect x="422" y="130" width="42" height="9" rx="2" fill="{RED}"/>'
            f'<rect x="468" y="130" width="42" height="9" rx="2" fill="{BLUE}"/>'
            f'<rect x="440" y="141" width="52" height="3" fill="{TRIM}"/>')


def common_side_details():
    return (f'<path d="{WIN_REAR}" fill="{GLASS}"/><path d="{WIN_FRONT}" fill="{GLASS}"/>'
            f'<rect x="463" y="150" width="14" height="196" fill="{TRIM}"/>'                      # B pillar
            f'<path d="M 470 246 L 470 346 M 680 246 L 684 346 M 282 250 L 286 346" stroke="#00000055" stroke-width="2" fill="none"/>'  # door cuts
            f'<path d="M 664 236 l 18 -2 l 4 14 l -20 2 z" fill="{TRIM}"/>'                        # mirror
            f'<path d="M 890 262 L 918 268 L 920 282 L 895 279 Z" fill="#DDE6EE" stroke="{TRIM}" stroke-width="2"/>'  # headlamp
            f'<path d="M 79 262 L 100 258 L 100 280 L 79 282 Z" fill="#B3221A"/>'                  # tail lamp
            f'<rect x="590" y="300" width="22" height="5" rx="2" fill="{TRIM}"/>'
            f'<rect x="380" y="300" width="22" height="5" rx="2" fill="{TRIM}"/>'                  # handles
            f'<rect x="896" y="320" width="26" height="18" fill="{WARM}" stroke="{TRIM}" stroke-width="1.5"/>')


# Top view, nose to the right; the car's right (driver's) side is at the bottom of the picture.
TOP_W = 161  # half width in px (1.79 m / 2 * 180)
CY = 600


def body_top():
    return (f"M 80 {CY-TOP_W+30} Q 82 {CY-TOP_W} 130 {CY-TOP_W} L 860 {CY-TOP_W+4} Q 925 {CY-TOP_W+20} 925 {CY-60} "
            f"L 925 {CY+60} Q 925 {CY+TOP_W-20} 860 {CY+TOP_W-4} L 130 {CY+TOP_W} Q 82 {CY+TOP_W} 80 {CY+TOP_W-30} Z")


def top_glass_and_bar(number, number_fill):
    g = []
    g.append(f'<path d="M 560 {CY-128} L 690 {CY-140} L 690 {CY+140} L 560 {CY+128} Z" fill="{GLASS}"/>')  # windscreen
    g.append(f'<path d="M 205 {CY-140} L 330 {CY-128} L 330 {CY+128} L 205 {CY+140} Z" fill="{GLASS}"/>')  # rear screen
    g.append(f'<text x="395" y="{CY+38}" font-family="{FONT}" font-weight="bold" font-size="110" fill="{number_fill}" '
             f'text-anchor="middle" transform="rotate(-90 395 {CY})">{number}</text>')                     # roof number
    # Light bar across the roof, over the B pillar.
    g.append(f'<rect x="452" y="{CY-118}" width="30" height="236" rx="6" fill="{TRIM}"/>')
    g.append(f'<rect x="456" y="{CY-112}" width="22" height="108" rx="3" fill="{RED}"/>')
    g.append(f'<rect x="456" y="{CY+4}" width="22" height="108" rx="3" fill="{BLUE}"/>')
    # Mirrors, and the steering wheel marked on the right (driver's) side: right-hand drive.
    g.append(f'<rect x="672" y="{CY-TOP_W-14}" width="16" height="16" fill="{TRIM}"/><rect x="672" y="{CY+TOP_W-2}" width="16" height="16" fill="{TRIM}"/>')
    g.append(f'<circle cx="610" cy="{CY+72}" r="22" fill="none" stroke="{SAFFRON_SOFT}" stroke-width="4"/>'
             f'<text x="640" y="{CY+78}" font-family="{FONT}" font-weight="bold" font-size="14" fill="{SAFFRON_SOFT}">RHD</text>')
    return "\n".join(g)


def labels(title, sub, notes):
    t = [f'<text x="40" y="44" font-family="{FONT}" font-weight="bold" font-size="26" fill="{INDIGO_DK}">{title}</text>',
         f'<text x="40" y="72" font-family="{FONT}" font-size="15" fill="#444">{sub}</text>',
         f'<text x="40" y="112" font-family="{FONT}" font-size="13" fill="#666">SIDE (driver\'s side, right-hand drive, nose right)</text>',
         f'<text x="40" y="420" font-family="{FONT}" font-size="13" fill="#666">TOP (nose right; driver\'s seat on the lower side; roof number for drones and cameras)</text>']
    for i, n in enumerate(notes):
        t.append(f'<text x="40" y="{800 + i*20}" font-family="{FONT}" font-size="13" fill="#333">{n}</text>')
    t.append(f'<text x="40" y="{800 + len(notes)*20 + 14}" font-family="{FONT}" font-size="12" fill="#A33">CONCEPT ONLY, NOT APPROVED. Fictional force; original emblem; no brand marks; no real insignia.</text>')
    return "\n".join(t)


def legend(y=760):
    items = [("Warm white", WARM), ("Police indigo", INDIGO), ("Saffron", SAFFRON), ("Teal", TEAL), ("Lamp red", RED), ("Lamp blue", BLUE)]
    out = []
    for i, (n, c) in enumerate(items):
        x = 40 + i * 150
        out.append(f'<rect x="{x}" y="{y}" width="18" height="18" fill="{c}" stroke="#888"/><text x="{x+24}" y="{y+14}" font-family="{FONT}" font-size="13" fill="#333">{n}</text>')
    return "\n".join(out)


def svg(name, title, sub, side_paint, top_paint, number, number_fill, notes):
    h = 800 + len(notes) * 20 + 40
    doc = f"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1000 {h}" width="1000" height="{h}">
<title>{title}</title>
<defs>
{emblem_symbol()}
<clipPath id="side"><path d="{BODY_SIDE}"/></clipPath>
<clipPath id="top"><path d="{body_top()}"/></clipPath>
</defs>
<rect width="1000" height="{h}" fill="#FBFAF7"/>
{labels(title, sub, notes)}
<line x1="40" y1="380" x2="960" y2="380" stroke="#BBB" stroke-width="2"/>
<path d="{BODY_SIDE}" fill="{WARM}"/>
<g clip-path="url(#side)">
{side_paint}
</g>
<path d="{BODY_SIDE}" fill="none" stroke="{TRIM}" stroke-width="2.5"/>
{common_side_details()}
{lightbar_side()}
{wheels_side()}
<path d="{body_top()}" fill="{WARM}"/>
<g clip-path="url(#top)">
{top_paint}
</g>
<path d="{body_top()}" fill="none" stroke="{TRIM}" stroke-width="2.5"/>
{top_glass_and_bar(number, number_fill)}
{legend()}
</svg>
"""
    with open(os.path.join(HERE, name), "w") as f:
        f.write(doc)


def door_text(x, y, size, fill, text="KESAR POLICE"):
    return f'<text x="{x}" y="{y}" font-family="{FONT}" font-weight="bold" font-size="{size}" fill="{fill}" text-anchor="middle" letter-spacing="2">{text}</text>'


# ---- A: Indigo waist band -------------------------------------------------------------------------------------------
a_side = "\n".join([
    f'<rect x="0" y="268" width="1000" height="6" fill="{SAFFRON}"/>',
    f'<rect x="0" y="274" width="1000" height="44" fill="{INDIGO}"/>',
    f'<rect x="0" y="318" width="1000" height="4" fill="{TEAL}"/>',
    door_text(478, 305, 26, WARM),
    f'<use href="#emblem" x="700" y="270" width="52" height="52"/>',
    f'<text x="150" y="304" font-family="{FONT}" font-weight="bold" font-size="24" fill="{SAFFRON_SOFT}" text-anchor="middle">KP 07</text>',
    f'<rect x="0" y="336" width="1000" height="14" fill="{INDIGO_DK}"/>',
])
a_top = "\n".join([
    f'<rect x="690" y="{CY-200}" width="240" height="400" fill="{INDIGO}"/>',                  # indigo bonnet
    f'<rect x="684" y="{CY-200}" width="6" height="400" fill="{SAFFRON}"/>',
    f'<use href="#emblem" x="760" y="{CY-45}" width="90" height="90"/>',
    f'<rect x="0" y="{CY-TOP_W}" width="1000" height="14" fill="{INDIGO}"/><rect x="0" y="{CY+TOP_W-14}" width="1000" height="14" fill="{INDIGO}"/>',
])
svg("Livery_A_IndigoBand.svg", "Livery A: Indigo waist band",
    "Warm white body; indigo band on the doors edged saffron above and teal below; indigo bonnet with the emblem.",
    a_side, a_top, "07", INDIGO,
    ["Reads at distance: one dark band on a light car, legible in the haze and at night under streetlights.",
     "Cheapest to carry down the LODs: the band is a paint split along the existing belt line, the lettering one atlas strip.",
     "Unit number KP 07 on the rear wing and 07 on the roof; each car gets its own number from data, never typed into code."])

# ---- B: Indigo upper, sound-wave stripe -----------------------------------------------------------------------------
wave = "M 60 300 " + " ".join(f"q 25 -14 50 0 t 50 0" for _ in range(10))
b_side = "\n".join([
    f'<rect x="0" y="100" width="1000" height="150" fill="{INDIGO}"/>',                        # roof, pillars, upper body
    f'<rect x="690" y="100" width="300" height="160" fill="{INDIGO}"/>',
    f'<path d="M 690 238 L 885 254 L 925 260 L 925 100 L 690 100 Z" fill="{INDIGO}"/>',
    f'<rect x="0" y="246" width="1000" height="5" fill="{SAFFRON}"/>',
    f'<path d="{wave}" fill="none" stroke="{SAFFRON}" stroke-width="7"/>',
    f'<path d="{wave}" fill="none" stroke="{TEAL}" stroke-width="2.5" transform="translate(0 12)"/>',
    door_text(380, 288, 22, INDIGO_DK, "KESAR"),
    door_text(580, 288, 22, INDIGO_DK, "POLICE"),
    f'<use href="#emblem" x="735" y="282" width="46" height="46"/>',
    f'<text x="150" y="330" font-family="{FONT}" font-weight="bold" font-size="22" fill="{INDIGO}" text-anchor="middle">KP 12</text>',
])
b_top = "\n".join([
    f'<rect x="190" y="0" width="520" height="1200" fill="{INDIGO}"/>',                          # roof and pillars
    f'<rect x="690" y="0" width="300" height="1200" fill="{INDIGO}"/>',                          # bonnet
    f'<rect x="0" y="0" width="200" height="1200" fill="{INDIGO}"/>',                            # boot lid
    f'<rect x="184" y="0" width="6" height="1200" fill="{SAFFRON}"/><rect x="690" y="0" width="6" height="1200" fill="{SAFFRON}"/>',
    f'<use href="#emblem" x="770" y="{CY-45}" width="90" height="90"/>',
])
svg("Livery_B_SoundWave.svg", "Livery B: Indigo upper, sound-wave stripe",
    "Indigo roof, pillars, bonnet and boot over a warm white lower body; a saffron and teal sound-wave line along the doors.",
    b_side, b_top, "12", WARM,
    ["Ties the car to the station's hearing-first idea: the stripe is the emblem's wave, stretched along the car.",
     "The dark top hides roof wear and reads clearly from above (the roof number is warm white on indigo).",
     "Costs more atlas: the wave must be drawn per door so it lines up when doors are shut; check every LOD keeps it."])

# ---- C: Stepped arch on the rear quarter ------------------------------------------------------------------------------
steps = "".join(f'<rect x="{90 + i*34}" y="{350 - (i+1)*18}" width="34" height="{(i+1)*18}" fill="{c}"/>'
                for i, c in enumerate([SAFFRON, SAFFRON, TEAL, TEAL, INDIGO, INDIGO]))
c_side = "\n".join([
    steps,
    f'<rect x="0" y="335" width="1000" height="15" fill="{INDIGO}"/>',
    f'<rect x="300" y="262" width="620" height="3" fill="{TEAL}"/>',
    door_text(575, 312, 30, INDIGO, "KESAR POLICE"),
    f'<use href="#emblem" x="790" y="268" width="48" height="48"/>',
    f'<text x="575" y="332" font-family="{FONT}" font-size="12" fill="{TEAL}" text-anchor="middle" letter-spacing="1">CRIME-DATA RESPONSE</text>',
    f'<text x="140" y="250" font-family="{FONT}" font-weight="bold" font-size="22" fill="{INDIGO}" text-anchor="middle">KP 23</text>',
])
c_top = "\n".join([
    f'<rect x="690" y="0" width="300" height="1200" fill="{INDIGO}"/>',
    f'<rect x="0" y="0" width="205" height="1200" fill="{INDIGO}"/>',
    f'<use href="#emblem" x="770" y="{CY-45}" width="90" height="90"/>',
    f'<rect x="210" y="{CY-TOP_W}" width="480" height="10" fill="{TEAL}"/><rect x="210" y="{CY+TOP_W-10}" width="480" height="10" fill="{TEAL}"/>',
])
svg("Livery_C_SteppedArch.svg", "Livery C: Warm white, stepped arch",
    "Mostly warm white with an indigo bonnet, boot and sill; the stepped arch climbs the rear quarter in saffron, teal and indigo.",
    c_side, c_top, "23", INDIGO,
    ["The most 'civic' and least aggressive: fits a life-sim town where police are also a public service (fines, records).",
     "Big lettering on the doors; the step motif is the emblem's arch, so the car and the station read as one family.",
     "Least contrast at night and in dust: relies on the light bar and lettering; the white needs the dirt pass to look used."])

print("wrote", [n for n in os.listdir(HERE) if n.endswith(".svg")])
