"""Generate the INStools Ink toolbar icons (light theme) from Fluent UI System Icons.

Usage:
    npm i @fluentui/svg-icons            (MIT License, Microsoft)
    pip install cairosvg pillow
    python tools/make_toolbar_icons.py <path to node_modules/@fluentui/svg-icons/icons> [preview.png]

Writes PNG files into src/ (embedded resources) and refreshes the copies in ppInk/
that override the embedded ones at run time. File names and pixel sizes do not change.

Colours must match src/ThemeIcons.cs (the dark theme recolours them at run time):
    GLYPH  #242424   normal glyph
    ACCENT #0067C0   active glyph and the active tile (tile is ACCENT at low alpha)
"""
import io
import os
import sys

import cairosvg
from PIL import Image, ImageChops, ImageDraw

GLYPH = (0x24, 0x24, 0x24)
ACCENT = (0x00, 0x67, 0xC0)
WHITE = (255, 255, 255)
BLACK = (0, 0, 0)
MID = (0x8A, 0x8A, 0x8A)
RED = (0xC4, 0x2B, 0x1C)
GREEN = (0x0F, 0x7B, 0x0F)
AMBER = (0xF7, 0x63, 0x0C)
BRAND = (0xF0, 0x5A, 0x28)
TILE_ALPHA = 46          # about 18 percent
SS = 4                   # supersampling for PIL drawn shapes

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
SRC = os.path.join(ROOT, 'src')
RUN = os.path.join(ROOT, 'ppInk')
ICONS = None


# ---------------------------------------------------------------- helpers
def svg_path(name, style='filled'):
    for size in (24, 20, 28, 32, 48, 16):
        p = os.path.join(ICONS, f'{name}_{size}_{style}.svg')
        if os.path.exists(p):
            return p, size
    raise FileNotFoundError(f'Fluent icon not found: {name} ({style})')


def fluent(name, px, color, style='filled'):
    """Render a Fluent icon to an RGBA image px x px, in one colour."""
    p, _ = svg_path(name, style)
    svg = open(p, encoding='utf-8').read()
    hexc = '#%02x%02x%02x' % color
    svg = svg.replace('<svg ', f'<svg fill="{hexc}" ', 1)
    png = cairosvg.svg2png(bytestring=svg.encode(), output_width=px, output_height=px)
    return Image.open(io.BytesIO(png)).convert('RGBA')


def canvas(w, h):
    return Image.new('RGBA', (w, h), (0, 0, 0, 0))


def tile(w, h):
    """Rounded accent tile that marks an active tool."""
    big = canvas(w * SS, h * SS)
    d = ImageDraw.Draw(big)
    r = int(min(w, h) * 0.22) * SS
    d.rounded_rectangle([SS, SS, w * SS - SS - 1, h * SS - SS - 1], radius=r, fill=ACCENT + (TILE_ALPHA,))
    return big.resize((w, h), Image.LANCZOS)


def place(base, img, cx=None, cy=None):
    w, h = base.size
    cx = w / 2 if cx is None else cx
    cy = h / 2 if cy is None else cy
    base.alpha_composite(img, (int(round(cx - img.width / 2)), int(round(cy - img.height / 2))))
    return base


def glyph_size(w, h, ratio=0.86):
    """The Fluent 24 grid keeps about 2 px padding, so 0.86 gives a glyph near 75 percent of the button."""
    return int(round(min(w, h) * ratio))


def icon(name, w, h, active=False, ratio=0.86, style='filled', color=None):
    im = tile(w, h) if active else canvas(w, h)
    col = color or (ACCENT if active else GLYPH)
    return place(im, fluent(name, glyph_size(w, h, ratio), col, style))


def supersampled(w, h, draw_fn):
    big = canvas(w * SS, h * SS)
    draw_fn(ImageDraw.Draw(big), w * SS, h * SS, big)
    return big.resize((w, h), Image.LANCZOS)


# ------------------------------------------------------- custom shapes
def shape_poly(kind, W, H):
    """Shape outline points (or ellipse box) inside a W x H supersampled box, with margin."""
    m = 0.20
    x0, y0, x1, y1 = W * m, H * m, W * (1 - m), H * (1 - m)
    if kind == 'rect':
        return ('rect', [x0, y0 + H * 0.05, x1, y1 - H * 0.05])
    if kind == 'oval':
        return ('oval', [x0, y0 + H * 0.06, x1, y1 - H * 0.06])
    if kind == 'mlines':
        c = (x1 - x0) * 0.32
        return ('poly', [(x0 + c, y0), (x1, y0), (x1, y1 - c), (x1 - c, y1), (x0, y1), (x0, y0 + c)])
    if kind == 'hand':
        import math
        pts = []
        cx, cy = W / 2, H / 2
        for i in range(48):
            a = 2 * math.pi * i / 48
            r = 0.30 + 0.06 * math.sin(3 * a + 0.6) + 0.03 * math.sin(5 * a)
            pts.append((cx + math.cos(a) * W * r, cy + math.sin(a) * H * r * 0.82))
        return ('poly', pts)
    raise ValueError(kind)


def draw_shape(d, spec, outline=None, fill=None, width=0, dash=False):
    kind, pts = spec
    if dash:
        # dashed outline: draw short segments along the path
        import math
        if kind == 'rect':
            x0, y0, x1, y1 = pts
            path = [(x0, y0), (x1, y0), (x1, y1), (x0, y1), (x0, y0)]
        elif kind == 'oval':
            x0, y0, x1, y1 = pts
            cx, cy, rx, ry = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2
            path = [(cx + rx * math.cos(2 * math.pi * i / 64), cy + ry * math.sin(2 * math.pi * i / 64)) for i in range(65)]
        else:
            path = list(pts) + [pts[0]]
        seg = width * 2.2
        on = True
        acc = 0.0
        for (ax, ay), (bx, by) in zip(path, path[1:]):
            L = math.hypot(bx - ax, by - ay)
            t = 0.0
            while t < L:
                step = min(seg - acc, L - t)
                if on:
                    p0 = (ax + (bx - ax) * t / L, ay + (by - ay) * t / L)
                    p1 = (ax + (bx - ax) * (t + step) / L, ay + (by - ay) * (t + step) / L)
                    d.line([p0, p1], fill=outline, width=int(width))
                t += step
                acc += step
                if acc >= seg - 1e-6:
                    acc = 0.0
                    on = not on
        return
    if kind == 'rect':
        d.rounded_rectangle(pts, radius=width * 0.8, outline=outline, fill=fill, width=int(width))
    elif kind == 'oval':
        d.ellipse(pts, outline=outline, fill=fill, width=int(width))
    else:
        if fill:
            d.polygon(pts, fill=fill)
        if outline:
            d.line(list(pts) + [pts[0], pts[1]], fill=outline, width=int(width), joint='curve')


def shape_icon(kind, w, h, variant):
    """variant: plain, act, filledB, filledC, filledW, out."""
    base = canvas(w, h) if variant == 'plain' else tile(w, h)

    def fn(d, W, H, big):
        spec = shape_poly(kind, W, H)
        sw = max(W * 0.075, SS * 2)
        if variant == 'plain':
            draw_shape(d, spec, outline=GLYPH + (255,), width=sw)
        elif variant == 'act':
            draw_shape(d, spec, outline=ACCENT + (255,), width=sw)
        elif variant == 'filledB':
            draw_shape(d, spec, fill=BLACK + (255,), outline=ACCENT + (255,), width=sw)
        elif variant == 'filledC':
            draw_shape(d, spec, fill=ACCENT + (255,), outline=ACCENT + (255,), width=sw)
        elif variant == 'filledW':
            draw_shape(d, spec, fill=WHITE + (255,), outline=ACCENT + (255,), width=sw)
        elif variant == 'out':
            draw_shape(d, spec, outline=ACCENT + (255,), width=sw * 0.8, dash=True)
    base.alpha_composite(supersampled(w, h, fn))
    if variant == 'out':
        place(base, fluent('cut', int(min(w, h) * 0.50), ACCENT), w * 0.62, h * 0.62)
    return base


def line_icon(w, h, active):
    base = tile(w, h) if active else canvas(w, h)

    def fn(d, W, H, big):
        sw = W * 0.09
        d.line([(W * 0.24, H * 0.76), (W * 0.76, H * 0.24)], fill=(ACCENT if active else GLYPH) + (255,), width=int(sw))
        r = sw / 2
        for (x, y) in [(W * 0.24, H * 0.76), (W * 0.76, H * 0.24)]:
            d.ellipse([x - r, y - r, x + r, y + r], fill=(ACCENT if active else GLYPH) + (255,))
    base.alpha_composite(supersampled(w, h, fn))
    return base


def number_icon(w, h, variant):
    """tool_numb variants: plain, act, fillB, fillW, fillC."""
    base = canvas(w, h) if variant == 'plain' else tile(w, h)
    gs = glyph_size(w, h)
    if variant == 'plain':
        return place(base, fluent('number_circle_1', gs, GLYPH))
    if variant == 'act':
        return place(base, fluent('number_circle_1', gs, ACCENT))
    disc_fill, ring, num = {'fillB': (BLACK, ACCENT, WHITE), 'fillW': (WHITE, ACCENT, BLACK), 'fillC': (ACCENT, ACCENT, WHITE)}[variant]

    def fn(d, W, H, big):
        r = W * 0.34
        cx, cy = W / 2, H / 2
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=disc_fill + (255,), outline=ring + (255,), width=int(W * 0.05))
    base.alpha_composite(supersampled(w, h, fn))
    one = fluent('number_circle_1', gs, num, 'regular')
    # keep only the digit: remove the ring of the regular icon with a circular mask
    mask = Image.new('L', one.size, 0)
    md = ImageDraw.Draw(mask)
    rr = one.width * 0.30
    md.ellipse([one.width / 2 - rr, one.height / 2 - rr, one.width / 2 + rr, one.height / 2 + rr], fill=255)
    one.putalpha(ImageChops.multiply(one.split()[3], mask))
    return place(base, one)


def magnet_icon(w, h, active):
    base = tile(w, h) if active else canvas(w, h)
    col = (ACCENT if active else GLYPH) + (255,)

    def fn(d, W, H, big):
        cx = W / 2
        R = W * 0.30
        t = W * 0.13
        top = H * 0.20
        # U shape: two legs and a half ring at the bottom
        d.pieslice([cx - R, H * 0.78 - 2 * R, cx + R, H * 0.78], 0, 180, fill=col)
        d.pieslice([cx - R + t, H * 0.78 - 2 * R + t, cx + R - t, H * 0.78 - t], 0, 180, fill=(0, 0, 0, 0))
        legy = H * 0.78 - R
        d.rectangle([cx - R, top, cx - R + t, legy], fill=col)
        d.rectangle([cx + R - t, top, cx + R, legy], fill=col)
        # pole caps
        cap = (MID if not active else ACCENT) + (255,)
        d.rectangle([cx - R, top, cx - R + t, top + H * 0.10], fill=cap)
        d.rectangle([cx + R - t, top, cx + R, top + H * 0.10], fill=cap)
    base.alpha_composite(supersampled(w, h, fn))
    return base


def video_icon(w, h, kind):
    """Video recorder states: base camera glyph plus a status badge."""
    base = canvas(w, h)
    gs = glyph_size(w, h, 0.80)
    cam_col = MID if kind in ('dead', 'unk') else GLYPH
    place(base, fluent('video', gs, cam_col), w * 0.46, h * 0.46)
    bd = int(w * 0.46)
    badge_col, sym = {
        'record': (RED, None),
        'stop': (GREEN, 'stop'),
        'pause': (AMBER, 'pause'),
        'broadcast': (RED, 'live'),
        'dead': (RED, 'dismiss'),
        'unk': (AMBER, 'question'),
    }[kind]

    def fn(d, W, H, big):
        r = bd * SS / 2
        cx, cy = W * 0.74, H * 0.74
        d.ellipse([cx - r - SS * 2, cy - r - SS * 2, cx + r + SS * 2, cy + r + SS * 2], fill=WHITE + (255,))
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=badge_col + (255,))
        if sym is None:
            rr = r * 0.42
            d.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=WHITE + (255,))
    base.alpha_composite(supersampled(w, h, fn))
    if sym:
        place(base, fluent(sym, int(bd * 0.72), WHITE), w * 0.74, h * 0.74)
    return base


def chevron_icon(name, w, h):
    # the chevron glyph is narrow, so render it from the long side and crop to the canvas
    gs = int(max(w, h) * 0.70)
    g = fluent(name, gs, GLYPH)
    left, top = (gs - w) // 2, (gs - h) // 2
    return g.crop((left, top, left + w, top + h))


def orient_icon(direction, w, h):
    """toolbar2Up/Down/Left/Right: a short toolbar bar and an arrow in the growth direction."""
    base = canvas(w, h)

    def fn(d, W, H, big):
        t = W * 0.10
        L = W * 0.56
        col = MID + (255,)
        if direction in ('Left', 'Right'):
            x = W * 0.16 if direction == 'Right' else W * 0.84 - t
            d.rounded_rectangle([x, H / 2 - L / 2, x + t, H / 2 + L / 2], radius=t / 2, fill=col)
        else:
            y = H * 0.16 if direction == 'Down' else H * 0.84 - t
            d.rounded_rectangle([W / 2 - L / 2, y, W / 2 + L / 2, y + t], radius=t / 2, fill=col)
    base.alpha_composite(supersampled(w, h, fn))
    off = {'Right': (0.60, 0.5), 'Left': (0.40, 0.5), 'Down': (0.5, 0.60), 'Up': (0.5, 0.40)}[direction]
    place(base, fluent('arrow_' + direction.lower(), int(w * 0.62), GLYPH), w * off[0], h * off[1])
    return base


def picker_icon(w, h):
    """Colour picker preview: tinted at run time (white parts take the colour)."""
    gs = glyph_size(w, h)
    base = canvas(w, h)
    place(base, fluent('eyedropper', gs, WHITE))
    place(base, fluent('eyedropper', gs, GLYPH, 'regular'))
    return base


def floating_icon(w, h):
    """Same picture as the app icon (src/app.ico, made by tools/make_icons.py)."""
    ico = Image.open(os.path.join(SRC, 'app.ico'))
    ico.size = max(ico.info['sizes'])
    return ico.convert('RGBA').resize((w, h), Image.LANCZOS)


# ------------------------------------------------------------- pens
PEN_GLYPH = {'pen': 'pen', 'PRpen': 'paint_brush', 'Lpen': 'highlight'}


def pen_layers(kind, sel, w=64, h=64):
    """Return (bg, col) for the pen button. col is white and is tinted with the pen colour at run time."""
    bg = tile(w, h) if sel else canvas(w, h)
    gcol = ACCENT if sel else GLYPH
    g = fluent(PEN_GLYPH[kind], int(w * 0.66), gcol)
    place(bg, g, w * 0.38, h * 0.36)
    # colour bar: outline in the bg layer so a white pen stays visible
    bx0, by0, bx1, by1 = 0.10, 0.80, 0.78, 0.93

    def outline(d, W, H, big):
        d.rounded_rectangle([W * bx0, H * by0, W * bx1, H * by1], radius=H * 0.05, outline=MID + (255,), width=SS * 1)
    bg.alpha_composite(supersampled(w, h, outline))

    def fill(d, W, H, big):
        i = SS * 1
        d.rounded_rectangle([W * bx0 + i, H * by0 + i, W * bx1 - i, H * by1 - i], radius=H * 0.04, fill=WHITE + (255,))
    col = supersampled(w, h, fill)
    return bg, col


def ls_tag(style, w=128, h=128):
    """Line style tag drawn over the pen button, between the glyph and the colour bar."""
    base = canvas(w, h)
    if style == 'Stroke':
        return base

    def fn(d, W, H, big):
        y = H * 0.715
        x0, x1 = W * 0.10, W * 0.78
        t = H * 0.035
        col = GLYPH + (255,)
        patterns = {
            'Solid': [1.0],
            'Dash': [0.16, 0.08],
            'Dot': [0.04, 0.06],
            'DashDot': [0.16, 0.06, 0.04, 0.06],
            'DashDotDot': [0.14, 0.05, 0.035, 0.05, 0.035, 0.05],
        }[style]
        L = x1 - x0
        x = x0
        i = 0
        while x < x1:
            seg = patterns[i % len(patterns)] * L if len(patterns) > 1 else L
            if i % 2 == 0:
                d.rounded_rectangle([x, y - t / 2, min(x + seg, x1), y + t / 2], radius=t / 2, fill=col)
            x += seg
            i += 1
    base.alpha_composite(supersampled(w, h, fn))
    return base


def fading_tag(w=128, h=128):
    base = canvas(w, h)
    place(base, fluent('timer', int(w * 0.24), RED), w * 0.90, h * 0.89)
    return base


# ----------------------------------------------------------- the map
def build_all():
    out = {}   # file name relative to src -> image

    def size_of(rel):
        return Image.open(os.path.join(SRC, rel)).size

    def add(rel, fn):
        if not os.path.exists(os.path.join(SRC, rel)):
            return  # only replace icons that exist in the original set
        w, h = size_of(rel)
        out[rel] = fn(w, h)

    simple = {
        'pointer.png': ('cursor', False), 'pointer_act.png': ('cursor', True),
        'pan.png': ('hand_left', False), 'pan_act.png': ('hand_left', True),
        'pan1_act.png': ('arrow_move', True), 'pan_copy.png': ('copy', True),
        'eraser.png': ('eraser', False), 'eraseract.png': ('eraser', True),
        'exit.png': ('dismiss', False), 'garbage.png': ('delete', False),
        'undo.png': ('arrow_undo', False), 'snap.png': ('camera', False),
        'save.png': ('save', False), 'Open.png': ('folder_open', False),
        'visible.png': ('eye', False), 'visible_not.png': ('eye_off', False),
        'pinned.png': ('pin', True), 'unpinned.png': ('pin', False),
        'Zoom.png': ('zoom_in', False), 'Zoom_act.png': ('zoom_in', True), 'ZoomWin_act.png': ('zoom_fit', True),
        'blackboard.png': ('whiteboard', False), 'flashLight.png': ('flashlight', False),
        'lasso.png': ('lasso', False), 'lasso_act.png': ('lasso', True),
        'scale.png': ('arrow_maximize', False), 'scale_act.png': ('arrow_maximize', True),
        'rotate_act.png': ('arrow_rotate_clockwise', True),
        'tool_edit.png': ('select_object', False), 'tool_edit_act.png': ('select_object', True),
        'tool_clipart.png': ('image', False), 'tool_clipart_act.png': ('image', True),
        'tool_StAr.png': ('arrow_down_left', False), 'tool_StAr_act.png': ('arrow_down_left', True),
        'tool_enAr.png': ('arrow_up_right', False), 'tool_enAr_act.png': ('arrow_up_right', True),
        'tool_txtL.png': ('text_t', False), 'tool_txtL_act.png': ('text_t', True),
        'tool_txtR.png': ('text_align_right', False), 'tool_txtR_act.png': ('text_align_right', True),
        'tool_picker.png': ('eyedropper', False), 'eyedropper.png': ('eyedropper', False),
        'penwidth.png': ('line_thickness', False),
        'unknown.png': ('question_circle', False),
        'PageNext.png': ('document_arrow_right', False), 'PagePrev.png': ('document_arrow_left', False),
    }
    for rel, (name, act) in simple.items():
        add(rel, lambda w, h, n=name, a=act: icon(n, w, h, a))

    for kind in ('rect', 'oval', 'mlines', 'hand'):
        add(f'tool_{kind}.png', lambda w, h, k=kind: shape_icon(k, w, h, 'plain'))
        add(f'tool_{kind}_act.png', lambda w, h, k=kind: shape_icon(k, w, h, 'act'))
        add(f'tool_{kind}_out.png', lambda w, h, k=kind: shape_icon(k, w, h, 'out'))
        for v in 'BCW':
            add(f'tool_{kind}_filled{v}.png', lambda w, h, k=kind, v=v: shape_icon(k, w, h, 'filled' + v))
    add('tool_line.png', lambda w, h: line_icon(w, h, False))
    add('tool_line_act.png', lambda w, h: line_icon(w, h, True))
    add('tool_numb.png', lambda w, h: number_icon(w, h, 'plain'))
    add('tool_numb_act.png', lambda w, h: number_icon(w, h, 'act'))
    for v in 'BCW':
        add(f'tool_numb_fill{v}.png', lambda w, h, v=v: number_icon(w, h, 'fill' + v))
    add('Magnetic.png', lambda w, h: magnet_icon(w, h, False))
    add('Magnetic_act.png', lambda w, h: magnet_icon(w, h, True))
    for f, k in [('VidRecord', 'record'), ('VidStop', 'stop'), ('VidPause', 'pause'),
                 ('VidBroadcast', 'broadcast'), ('VidDead', 'dead'), ('VidUnk', 'unk')]:
        add(f + '.png', lambda w, h, k=k: video_icon(w, h, k))
    add('dock.png', lambda w, h: chevron_icon('chevron_right', w, h))
    add('dockback.png', lambda w, h: chevron_icon('chevron_left', w, h))
    add('dockV.png', lambda w, h: chevron_icon('chevron_down', w, h))
    add('dockbackV.png', lambda w, h: chevron_icon('chevron_up', w, h))
    for dname in ('Up', 'Down', 'Left', 'Right'):
        add(f'toolbar2{dname}.png', lambda w, h, dn=dname: orient_icon(dn, w, h))
    add('picker.png', picker_icon)
    add('FloatingCall.png', floating_icon)

    for kind in ('pen', 'PRpen', 'Lpen'):
        for sel in (False, True):
            bg, col = pen_layers(kind, sel)
            stem = kind + ('S' if sel else '')
            out[f'Resources/{stem}_bg.png'] = bg
            out[f'Resources/{stem}_col.png'] = col
    for st in ('Solid', 'Dash', 'Dot', 'DashDot', 'DashDotDot', 'Stroke'):
        out[f'{st}LSTag.png'] = ls_tag(st)
    out['fadingTag.png'] = fading_tag()
    return out


def main():
    global ICONS
    ICONS = sys.argv[1]
    preview = sys.argv[2] if len(sys.argv) > 2 else None
    out = build_all()
    for rel, im in out.items():
        im.save(os.path.join(SRC, rel))
        # refresh run time copies (they override the embedded resources)
        run = os.path.join(RUN, os.path.basename(rel))
        if os.path.exists(run):
            im.save(run)
    print(f'{len(out)} icons written')
    if preview:
        make_preview(out, preview)


def make_preview(out, path):
    from PIL import ImageDraw as D
    names = sorted(out)
    cols = 10
    cw, ch = 92, 84
    rows = (len(names) + cols - 1) // cols
    sheet = Image.new('RGBA', (cols * cw, rows * ch), (243, 243, 243, 255))
    d = D.Draw(sheet)
    for i, n in enumerate(names):
        im = out[n].copy()
        im.thumbnail((56, 56))
        x, y = (i % cols) * cw, (i // cols) * ch
        sheet.alpha_composite(im, (x + (cw - im.width) // 2, y + 4 + (56 - im.height) // 2))
        d.text((x + 2, y + 64), os.path.basename(n)[:-4][:15], fill=(60, 60, 60, 255))
    sheet.save(path)


if __name__ == '__main__':
    main()
