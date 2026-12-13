"""Before/after comparisons of maps A-D (deliverable F of the M4 refinement, 2026-12-13).

Usage: Tools/worldmap/.venv/bin/python Tools/worldmap/wm_compare.py <before dir> [<after dir>]
Writes <after dir>/compare/*.jpg: each map side by side, plus close-ups of the same area at full resolution.
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
MAPS = ["A_world_map", "B_kesar_plan", "C_neighbourhood_plan", "D1_world_satellite", "D2_kesar_satellite", "D3_neighbourhood_satellite"]
# close-ups: (map, name, box as fractions of the image: x0, y0, x1, y1)
CROPS = [("C_neighbourhood_plan", "C_pol_quarter", (0.05, 0.10, 0.45, 0.50)),
         ("D3_neighbourhood_satellite", "D3_pol_quarter", (0.02, 0.05, 0.42, 0.45)),
         ("B_kesar_plan", "B_old_city_west", (0.10, 0.20, 0.55, 0.65)),
         ("D2_kesar_satellite", "D2_east_bank", (0.45, 0.25, 0.90, 0.70)),
         ("A_world_map", "A_kesar_region", (0.20, 0.25, 0.55, 0.60))]


def font(size):
    for f in ("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf"):
        if Path(f).exists():
            return ImageFont.truetype(f, size)
    return ImageFont.load_default()


def pair(a, b, title, out, width=3200):
    h = int(min(a.height * (width / 2) / a.width, b.height * (width / 2) / b.width))
    a2 = a.resize((int(a.width * h / a.height), h), Image.LANCZOS)
    b2 = b.resize((int(b.width * h / b.height), h), Image.LANCZOS)
    img = Image.new("RGB", (a2.width + b2.width + 30, h + 70), (24, 25, 28))
    img.paste(a2, (0, 70))
    img.paste(b2, (a2.width + 30, 70))
    d = ImageDraw.Draw(img)
    f = font(30)
    d.text((14, 18), f"BEFORE (a51049b0): {title}", fill=(230, 160, 150), font=f)
    d.text((a2.width + 44, 18), f"AFTER (refinement): {title}", fill=(160, 230, 160), font=f)
    img.save(out, quality=88)


def main():
    before = Path(sys.argv[1])
    after = Path(sys.argv[2]) if len(sys.argv) > 2 else ROOT / "Build" / "WorldPlan"
    out = after / "compare"
    out.mkdir(parents=True, exist_ok=True)
    made = []
    for m in MAPS:
        a, b = before / f"{m}.png", after / f"{m}.png"
        if a.exists() and b.exists():
            pair(Image.open(a).convert("RGB"), Image.open(b).convert("RGB"), m.replace("_", " "), out / f"{m}.jpg")
            made.append(out / f"{m}.jpg")
    for m, name, (x0, y0, x1, y1) in CROPS:
        a, b = before / f"{m}.png", after / f"{m}.png"
        if not (a.exists() and b.exists()):
            continue
        A, B = Image.open(a).convert("RGB"), Image.open(b).convert("RGB")
        ca = A.crop((int(x0 * A.width), int(y0 * A.height), int(x1 * A.width), int(y1 * A.height)))
        cb = B.crop((int(x0 * B.width), int(y0 * B.height), int(x1 * B.width), int(y1 * B.height)))
        pair(ca, cb, name.replace("_", " ") + " (close-up)", out / f"zoom_{name}.jpg")
        made.append(out / f"zoom_{name}.jpg")
    for p in made:
        print(p)


if __name__ == "__main__":
    main()
