import sys
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, sys.argv[1])
from components import button, round_button, PALETTE
out, font_path = sys.argv[2], sys.argv[3]
sheet = Image.new('RGBA', (1500, 900), (64, 150, 230, 255))
draw = ImageDraw.Draw(sheet)
font = ImageFont.truetype(font_path, 58)
x, y = 30, 30
for i, name in enumerate(['green', 'blue', 'gold', 'red', 'purple', 'ivory', 'night', 'gray']):
    for j, pressed in enumerate([False, True]):
        img, meta = button(330, 132, name, pressed=pressed)
        px, py = 30 + (i % 4) * 370, 30 + (i // 4) * 400 + j * 190
        sheet.alpha_composite(img, (px, py))
        label = 'PLAY' if name == 'green' else name.upper()
        tx = px + img.width / 2
        ty = py + meta['pad'] + 66 + (meta['lip'] * 0.65 if pressed else 0)
        draw.text((tx, ty), label, font=font, fill='white', anchor='mm', stroke_width=5,
                  stroke_fill=tuple(int(int(PALETTE[name][3][k:k+2], 16)) for k in (1, 3, 5)))
sheet.save(out)
print(out)
