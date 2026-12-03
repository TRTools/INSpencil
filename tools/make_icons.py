# Makes src/icon_white.ico, src/icon_red.ico and src/app.ico.
# Usage: python tools/make_icons.py src/INSpencil   (needs Pillow). Only app.ico is used by INSpencil.
import sys, os
from PIL import Image, ImageDraw
out = sys.argv[1]
S = 256
def glyph(col, tile=None):
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    if tile:
        d.rounded_rectangle([8, 8, S-8, S-8], radius=48, fill=tile)
    # pen body: thick diagonal from top right to lower left
    import math
    x1, y1, x2, y2 = 214, 42, 92, 164
    w = 40
    ang = math.atan2(y2-y1, x2-x1); nx, ny = -math.sin(ang)*w/2, math.cos(ang)*w/2
    body = [(x1+nx, y1+ny), (x2+nx, y2+ny), (x2-nx, y2-ny), (x1-nx, y1-ny)]
    d.polygon(body, fill=col)
    # nib triangle
    tip = (54, 202)
    d.polygon([(x2+nx, y2+ny), tip, (x2-nx, y2-ny)], fill=col)
    # cap gap line
    gx, gy = x1 + (x2-x1)*0.22, y1 + (y2-y1)*0.22
    d.line([(gx+nx*1.3, gy+ny*1.3), (gx-nx*1.3, gy-ny*1.3)], fill=(0, 0, 0, 0) if not tile else tile, width=12)
    # ink stroke under nib
    d.line([(70, 228), (130, 228), (170, 210), (226, 210)], fill=col, width=22, joint='curve')
    return im
def save_ico(im, path, sizes):
    im.save(path, format='ICO', sizes=[(s, s) for s in sizes], bitmap_format='bmp')
white = glyph((255, 255, 255, 255))
act = glyph((240, 90, 40, 255))
app = glyph((255, 255, 255, 255), tile=(240, 90, 40, 255))
tray = [16, 20, 24, 32, 48]
save_ico(white, os.path.join(out, 'icon_white.ico'), tray)
# icon_red is the active tray icon and the exe icon: include large sizes
save_ico(act, os.path.join(out, 'icon_red.ico'), tray)
save_ico(app, os.path.join(out, 'app.ico'), [16, 24, 32, 48, 64, 128, 256])
prev = Image.new('RGBA', (3*140, 140), (45, 45, 45, 255))
for i, g in enumerate([white, act, app]):
    prev.alpha_composite(g.resize((128, 128), Image.LANCZOS), (i*140+6, 6))
small = Image.new('RGBA', (3*40, 40), (45, 45, 45, 255))
for i, g in enumerate([white, act, app]):
    small.alpha_composite(g.resize((16, 16), Image.LANCZOS).resize((32, 32), Image.NEAREST), (i*40+4, 4))
prev.save(os.path.join(out, 'icons_preview.png'))
