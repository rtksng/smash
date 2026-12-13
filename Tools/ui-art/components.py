"""Domino Smash UI components rendered from SDFs: the 'toy plastic' slab used by buttons, plates and tiles."""
import numpy as np
from sdfkit import (Canvas, fill, round_rect, circle, vgrad, blur_alpha, hex_rgba, lighten, darken, SS)

# Palette: (face top, face bottom, lip, outline)
PALETTE = {
    'green':  ('#9BF06A', '#3CC23F', '#278F33', '#18561F'),
    'blue':   ('#7EDBFF', '#2F9EEE', '#1D6DBE', '#123F78'),
    'gold':   ('#FFE873', '#FFB11F', '#D9800A', '#7E4306'),
    'red':    ('#FF9A86', '#F2473E', '#B32A2C', '#6E161C'),
    'purple': ('#CDA6FF', '#8D5CF2', '#6238C6', '#371C7E'),
    'ivory':  ('#FFFFFF', '#F2E8DA', '#CBB79E', '#5E4D40'),
    'night':  ('#5544A8', '#3A2C80', '#241A55', '#160F38'),
    'gray':   ('#E2E2EA', '#B9B9C9', '#8F8FA6', '#55556B'),
}
INK = '#2B1F4F'


def style(name, **kw):
    top, bottom, lip, outline = PALETTE[name]
    s = dict(top=hex_rgba(top), bottom=hex_rgba(bottom), lip=hex_rgba(lip), outline=hex_rgba(outline),
             outline_w=4.0, lip_h=12.0, gloss=0.42, gloss_h=0.42, bevel=0.55, shade=0.22, shadow=0.30, shadow_blur=5.0,
             shadow_dy=6.0)
    s.update(kw)
    return s


def slab(cv, shape, y_top, y_bot, st, pressed=False):
    """Render a raised slab. shape(x, y) -> signed distance of the face at rest."""
    lip = st['lip_h'] * (0.35 if pressed else 1.0)
    drop = st['lip_h'] - lip  # pressed faces sink by the lip they lose
    face_d = shape(cv.x, cv.y - drop)
    lip_d = shape(cv.x, cv.y - drop - lip)
    body_d = np.minimum(face_d, np.maximum(lip_d, np.minimum(face_d, lip_d)))
    body_d = np.minimum(face_d, lip_d)
    # The column between face and lip (straight sides) — union of both plus the band between their centres.
    side = shape(cv.x, np.clip(cv.y, -1e9, None))  # placeholder for clarity
    stack = np.minimum(face_d, lip_d)
    for k in range(1, 6):
        stack = np.minimum(stack, shape(cv.x, cv.y - drop - lip * k / 6.0))

    # 1. soft drop shadow under everything
    if st['shadow'] > 0:
        sh = blur_alpha(cv, fill(shape(cv.x, cv.y - drop - lip - st['shadow_dy'] + 2)), st['shadow_blur'])
        cv.over((0.08, 0.04, 0.16, st['shadow']), sh)
    # 2. outline around face + lip
    cv.over(st['outline'], fill(stack - st['outline_w']))
    # 3. lip (side wall) with a slight vertical darkening
    lip_col = vgrad(cv, y_top + drop, y_bot + drop + lip, lighten(st['lip'], 0.08), darken(st['lip'], 0.12))
    cv.over(lip_col, fill(stack))
    # 4. face gradient
    face_a = fill(face_d)
    cv.over(vgrad(cv, y_top + drop, y_bot + drop, st['top'], st['bottom']), face_a)
    # 5. bevel: bright inner rim on top edges, soft shade on bottom edges (direction from the SDF gradient)
    gy, gx = np.gradient(face_d)
    ny = gy / np.maximum(np.sqrt(gx * gx + gy * gy), 1e-6)
    rim = np.clip(1 - np.abs(face_d + 3.0) / 3.0, 0, 1) * face_a
    up = np.clip(-ny, 0, 1)
    down = np.clip(ny, 0, 1)
    cv.over((1, 1, 1, st['bevel']), rim * up)
    cv.over((0, 0, 0, st['shade']), np.clip(1 - np.abs(face_d + 5.0) / 5.0, 0, 1) * face_a * down)
    # 6. gloss band across the upper face
    if st['gloss'] > 0:
        h = (y_bot - y_top)
        g_top = y_top + drop + 5.0
        g_bot = y_top + drop + h * st['gloss_h']
        inset = face_d + 6.0  # stay inside the rim
        band = fill(np.maximum(inset, cv.y - g_bot - 0.0))
        t = np.clip((cv.y - g_top) / max(g_bot - g_top, 1e-6), 0, 1)
        cv.over((1, 1, 1, 1), band * st['gloss'] * (1 - t) ** 1.4)
    return drop


def button(w, h, color, radius=None, pressed=False, **kw):
    st = style(color, **kw)
    pad = int(st['outline_w'] + st['shadow_blur'] * 2 + 4)
    lip = st['lip_h']
    cw, ch = int(w + pad * 2), int(h + lip + pad * 2 + st['shadow_dy'])
    cv = Canvas(cw, ch)
    r = radius if radius is not None else h * 0.32
    cx, cy = cw / 2.0, pad + h / 2.0

    def shape(x, y):
        qx = np.abs(x - cx) - (w / 2 - r)
        qy = np.abs(y - cy) - (h / 2 - r)
        return np.sqrt(np.maximum(qx, 0) ** 2 + np.maximum(qy, 0) ** 2) + np.minimum(np.maximum(qx, qy), 0) - r
    slab(cv, shape, cy - h / 2, cy + h / 2, st, pressed)
    return cv.image(), dict(pad=pad, lip=lip, radius=r)


def round_button(d, color, pressed=False, **kw):
    return button(d, d, color, radius=d / 2.0, pressed=pressed, **kw)
