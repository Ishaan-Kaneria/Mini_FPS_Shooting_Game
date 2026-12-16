"""python3 sheet.py <out.png> <columns> <pictures...>"""
import sys; from PIL import Image
o, c, f = sys.argv[1], int(sys.argv[2]), sys.argv[3:]; im = [Image.open(x).convert('RGB') for x in f]; w, h = 620, 420; s = Image.new('RGB', (c * w, (len(im) + c - 1) // c * h))
for i, x in enumerate(im): x.thumbnail((w, h)); s.paste(x, (i % c * w, i // c * h))
s.save(o)
