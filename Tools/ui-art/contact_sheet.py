"""Lays every sprite in a folder out on one sheet for review. Run: python -I contact_sheet.py <sprite_dir> <out.png> [filter]"""
import os
import sys

from PIL import Image, ImageDraw

src, out = sys.argv[1], sys.argv[2]
flt = sys.argv[3] if len(sys.argv) > 3 else ''
names = sorted(n for n in os.listdir(src) if n.endswith('.png') and flt in n)
cell, cols, scale = 300, 6, 0.5
rows = (len(names) + cols - 1) // cols
sheet = Image.new('RGBA', (cols * cell, rows * cell), (64, 148, 226, 255))
draw = ImageDraw.Draw(sheet)
for i, n in enumerate(names):
    img = Image.open(os.path.join(src, n)).convert('RGBA')
    w, h = img.size
    f = min(scale, (cell - 30) / max(w, 1), (cell - 40) / max(h, 1))
    img = img.resize((max(1, int(w * f)), max(1, int(h * f))), Image.LANCZOS)
    x, y = (i % cols) * cell, (i // cols) * cell
    if (i // cols + i % cols) % 2:
        draw.rectangle([x, y, x + cell, y + cell], fill=(54, 132, 210, 255))
    sheet.alpha_composite(img, (x + (cell - img.width) // 2, y + 8 + (cell - 40 - img.height) // 2))
    draw.text((x + 6, y + cell - 22), n[:-4], fill=(255, 255, 255, 255))
sheet.save(out)
print(len(names), 'sprites ->', out)
