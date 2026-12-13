"""Builds every Domino Smash UI sprite. Run: python -I art.py <out_dir> <LilitaOne.ttf> [scale]

All art is original and procedural (signed distance fields, supersampled). Each sprite is written as PNG, and
slice.json records the 9-slice borders (in texture pixels) for the stretchable ones.
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # `python -I` leaves the script folder off the path
from sdfkit import Canvas, fill, circle, segment, polygon, star_points, vgrad, blur_alpha, hex_rgba, lighten, darken, SS
from components import style

S = 2.0  # texture pixels per reference pixel (set from argv)
SLICES = {}
BODIES = {}
OUT = '.'


def save(img, name, slice_lrtb=None, body=None):
    """body = (left, top, right, bottom) insets in texture px from the image edge to the visible body (face plus lip,
    without the drop shadow), so the UI can size elements by what the player sees."""
    img.save(os.path.join(OUT, name + '.png'), optimize=True)
    if slice_lrtb:
        SLICES[name] = dict(zip(['left', 'right', 'top', 'bottom'], [int(v) for v in slice_lrtb]))
    if body:
        BODIES[name] = [round(float(v), 1) for v in body]
    return img


def rr(x, y, cx, cy, hw, hh, r):
    qx = np.abs(x - cx) - (hw - r)
    qy = np.abs(y - cy) - (hh - r)
    return np.sqrt(np.maximum(qx, 0) ** 2 + np.maximum(qy, 0) ** 2) + np.minimum(np.maximum(qx, qy), 0) - r


def ring_band(d, center, half):
    """1 on a thin band at distance `center` inside the shape (negative = inside), fading over `half`."""
    return np.clip(1 - np.abs(d + center) / half, 0, 1)


def shade_layers(cv, face_d, y0, y1, top, bottom, gloss=0.4, gloss_h=0.45, bevel=0.5, shade=0.2, inner_line=None):
    k = S
    a = fill(face_d)
    cv.over(vgrad(cv, y0, y1, top, bottom), a)
    gy, gx = np.gradient(face_d)
    ny = gy / np.maximum(np.sqrt(gx * gx + gy * gy), 1e-6)
    if bevel > 0:
        cv.over((1, 1, 1, bevel), ring_band(face_d, 3.0 * k, 3.0 * k) * a * np.clip(-ny, 0, 1))
    if shade > 0:
        cv.over((0, 0, 0, shade), ring_band(face_d, 7.0 * k, 7.0 * k) * a * np.clip(ny, 0, 1))
    if inner_line is not None:
        cv.over(inner_line, ring_band(face_d, 9.0 * k, 1.2 * k) * a)
    if gloss > 0:
        g0 = y0 + 4 * k
        g1 = y0 + (y1 - y0) * gloss_h
        band = fill(np.maximum(face_d + 6.0 * k, cv.y - g1))
        t = np.clip((cv.y - g0) / max(g1 - g0, 1e-6), 0, 1)
        cv.over((1, 1, 1, 1), band * gloss * (1 - t) ** 1.5)
    return a


def drop_shadow(cv, d, dy, blur, alpha=0.30):
    shifted = np.roll(d, int(dy * SS), axis=0)
    cv.over((0.07, 0.04, 0.16, alpha), blur_alpha(cv, fill(shifted), blur))


def stacked(shape_at, lip, steps=8):
    out = shape_at(0.0)
    for i in range(1, steps + 1):
        out = np.minimum(out, shape_at(lip * i / steps))
    return out


# --------------------------------------------------------------------------------------------- slabs

def slab_sprite(name, color, h, radius_frac=0.32, width_mult=2.2, pressed=False, lip_frac=0.11):
    st = style(color)
    k = S
    hh = h * k
    full_lip = max(8 * k, hh * lip_frac)
    lip = full_lip * (0.35 if pressed else 1.0)
    sink = full_lip - lip
    ow, blur = 4.0 * k, 5.0 * k
    pad = int(ow + blur * 2 + 2)
    r = hh * radius_frac
    w = max(hh * width_mult, 2 * r + 24 * k)
    W, H = int(w + 2 * pad), int(hh + full_lip + 2 * pad + 6 * k)
    cv = Canvas(W, H)
    cx, cy = W / 2.0, pad + hh / 2.0 + sink
    face = rr(cv.x, cv.y, cx, cy, w / 2, hh / 2, r)
    stack = stacked(lambda o: rr(cv.x, cv.y - o, cx, cy, w / 2, hh / 2, r), lip)
    drop_shadow(cv, stack, 6 * k, blur / k)
    cv.over(st['outline'], fill(stack - ow))
    cv.over(vgrad(cv, cy - hh / 2, cy + hh / 2 + lip, lighten(st['lip'], 0.06), darken(st['lip'], 0.14)), fill(stack))
    top = darken(st['top'], 0.06) if pressed else st['top']
    bottom = darken(st['bottom'], 0.06) if pressed else st['bottom']
    shade_layers(cv, face, cy - hh / 2, cy + hh / 2, top, bottom, gloss=0.26 if pressed else 0.38, gloss_h=0.46, bevel=0.55, shade=0.12)
    # 9-slice: corners (with shadow, outline and lip) stay fixed; the straight middle of the face stretches both ways,
    # so one sprite serves any width and any height above about two corner radii, with a constant lip depth.
    left = right = int(pad + r + 4 * k)
    top_s = int(pad + sink + r + 2 * k)
    bottom_s = int(H - (pad + sink + hh - r - 2 * k))
    side = (W - w) / 2.0
    return save(cv.image(), name, (left, right, top_s, bottom_s), body=(side, pad, side, H - pad - hh - full_lip))


def round_sprite(name, color, d, pressed=False, lip_frac=0.11):
    st = style(color)
    k = S
    dd = d * k
    full_lip = max(8 * k, dd * lip_frac)
    lip = full_lip * (0.35 if pressed else 1.0)
    sink = full_lip - lip
    ow, blur = 4.0 * k, 5.0 * k
    pad = int(ow + blur * 2 + 2)
    W, H = int(dd + 2 * pad), int(dd + full_lip + 2 * pad + 6 * k)
    cv = Canvas(W, H)
    cx, cy, r = W / 2.0, pad + dd / 2.0 + sink, dd / 2.0
    face = circle(cv, cx, cy, r)
    stack = stacked(lambda o: np.sqrt((cv.x - cx) ** 2 + (cv.y - o - cy) ** 2) - r, lip)
    drop_shadow(cv, stack, 6 * k, blur / k)
    cv.over(st['outline'], fill(stack - ow))
    cv.over(vgrad(cv, cy - r, cy + r + lip, lighten(st['lip'], 0.06), darken(st['lip'], 0.14)), fill(stack))
    top = darken(st['top'], 0.06) if pressed else st['top']
    bottom = darken(st['bottom'], 0.06) if pressed else st['bottom']
    shade_layers(cv, face, cy - r, cy + r, top, bottom, gloss=0.36, gloss_h=0.5, bevel=0.55, shade=0.12)
    side = (W - dd) / 2.0
    return save(cv.image(), name, body=(side, pad, side, H - pad - dd - full_lip))


def panel_sprite(name, face_top, face_bottom, rim, outline, radius, lip, inner_line=None, ow=5.0, gloss=0.0):
    k = S
    r, lip, ow, blur = radius * k, lip * k, ow * k, 7.0 * k
    pad = int(ow + blur * 2 + 2)
    size = int(2 * r + 40 * k)
    W, H = size + 2 * pad, size + 2 * pad + int(lip) + int(8 * k)
    cv = Canvas(W, H)
    cx, cy, hw = W / 2.0, pad + size / 2.0, size / 2.0
    face = rr(cv.x, cv.y, cx, cy, hw, hw, r)
    stack = stacked(lambda o: rr(cv.x, cv.y - o, cx, cy, hw, hw, r), lip) if lip > 0 else face
    drop_shadow(cv, stack, 8 * k, blur / k, 0.32)
    cv.over(hex_rgba(outline), fill(stack - ow))
    cv.over(hex_rgba(rim), fill(stack))
    shade_layers(cv, face, cy - hw, cy + hw, hex_rgba(face_top), hex_rgba(face_bottom), gloss=gloss, bevel=0.6, shade=0.08,
                 inner_line=hex_rgba(inner_line[0], inner_line[1]) if inner_line else None)
    edge = int(pad + r + 14 * k)
    bottom_edge = int(H - (pad + size - r - 14 * k))
    return save(cv.image(), name, (edge, edge, edge, bottom_edge), body=(pad, pad, pad, H - pad - size - lip))


# --------------------------------------------------------------------------------------------- ribbon

def ribbon_sprite(name, color, h=120):
    st = style(color)
    k = S
    hh, ow = h * k, 5 * k
    tail, body_w = hh * 0.75, hh * 4.0
    pad = int(ow + 14 * k)
    W, H = int(body_w + 2 * tail + 2 * pad), int(hh * 1.35 + 2 * pad)
    cv = Canvas(W, H)
    cx, top = W / 2.0, pad + 2 * k
    ty0, ty1 = top + hh * 0.32, top + hh * 1.32
    lt = [(pad, ty0), (pad + tail + 10 * k, ty0), (pad + tail + 10 * k, ty1), (pad, ty1), (pad + tail * 0.42, (ty0 + ty1) / 2)]
    rt = [(W - x, y) for (x, y) in lt][::-1]
    tails = np.minimum(polygon(cv, lt), polygon(cv, rt))
    fold_l = polygon(cv, [(pad + tail - 4 * k, ty0 + hh * 0.68), (pad + tail + 12 * k, ty0 + hh * 0.68), (pad + tail + 12 * k, ty1)])
    fold_r = polygon(cv, [(W - pad - tail - 12 * k, ty1), (W - pad - tail - 12 * k, ty0 + hh * 0.68), (W - pad - tail + 4 * k, ty0 + hh * 0.68)])
    band = rr(cv.x, cv.y, cx, top + hh * 0.5, body_w / 2 + 6 * k, hh / 2, 14 * k)
    sil = np.minimum(np.minimum(tails, band), np.minimum(fold_l, fold_r))
    drop_shadow(cv, sil, 7 * k, 5)
    cv.over(st['outline'], fill(sil - ow))
    cv.over(vgrad(cv, ty0, ty1, darken(st['bottom'], 0.10), darken(st['lip'], 0.10)), fill(tails))
    cv.over(darken(st['lip'], 0.35), fill(np.minimum(fold_l, fold_r)))
    shade_layers(cv, band, top, top + hh, st['top'], st['bottom'], gloss=0.32, gloss_h=0.48, bevel=0.5, shade=0.14)
    edge = int(pad + tail + 40 * k)
    return save(cv.image(), name, (edge, edge, int(H / 2) - 1, H - int(H / 2) - 1), body=(pad, top, pad, H - ty1))


# --------------------------------------------------------------------------------------------- domino tiles

TILE_COLORS = {
    'open': ('#FFFFFF', '#F3EADB', '#CDB89D', '#5E4D40'),
    'done': ('#FFFDF3', '#FFEFC2', '#E0B562', '#6E4A12'),
    'current': ('#B9FF8E', '#56D24B', '#2F9A35', '#18561F'),
    'locked': ('#C9C6D6', '#A9A5BC', '#7E7A96', '#4B4763'),
}


def domino_sprite(name, variant):
    k = S
    w, h, ow, lip, blur = 150 * k, 196 * k, 5 * k, 14 * k, 5 * k
    pad = int(ow + blur * 2 + 10 * k)
    W, H = int(w + 2 * pad), int(h + lip + 2 * pad + 6 * k)
    cv = Canvas(W, H)
    cx, cy, r = W / 2.0, pad + h / 2, 28 * k
    face = rr(cv.x, cv.y, cx, cy, w / 2, h / 2, r)
    stack = stacked(lambda o: rr(cv.x, cv.y - o, cx, cy, w / 2, h / 2, r), lip)
    if variant == 'current':
        cv.over(hex_rgba('#FFF27A', 0.95), blur_alpha(cv, fill(stack - 10 * k), 8))
    drop_shadow(cv, stack, 6 * k, blur / k, 0.28)
    top, bottom, lipc, outline = [hex_rgba(c) for c in TILE_COLORS[variant]]
    cv.over(outline, fill(stack - ow))
    cv.over(vgrad(cv, cy - h / 2, cy + h / 2 + lip, lighten(lipc, 0.05), darken(lipc, 0.12)), fill(stack))
    shade_layers(cv, face, cy - h / 2, cy + h / 2, top, bottom, gloss=0.30, gloss_h=0.4, bevel=0.6, shade=0.10)
    bar = rr(cv.x, cv.y, cx, cy + h * 0.10, w * 0.36, 3.2 * k, 3.2 * k)
    cv.over(darken(lipc, 0.1 if variant == 'current' else 0.25), fill(bar))
    cv.over((1, 1, 1, 0.55), fill(rr(cv.x, cv.y - 4 * k, cx, cy + h * 0.10, w * 0.36, 1.2 * k, 1.2 * k)))
    side = (W - w) / 2.0
    return save(cv.image(), name, body=(side, pad, side, H - pad - h - lip))


# --------------------------------------------------------------------------------------------- icons

def badge(cv, d, top, bottom, outline, ow, y0, y1, gloss=0.45, shadow=True):
    k = S
    if shadow:
        drop_shadow(cv, d - ow, 5 * k, 3, 0.35)
    cv.over(hex_rgba(outline), fill(d - ow))
    return shade_layers(cv, d, y0, y1, hex_rgba(top), hex_rgba(bottom), gloss=gloss, gloss_h=0.5, bevel=0.55, shade=0.2)


def icon_canvas(size):
    n = int(size * S)
    return Canvas(n, n), n / 2.0, n / 2.0, S


def star_icon(name, size=128, empty=False):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.43
    d = polygon(cv, star_points(cx, cy + R * 0.06, R - 7 * k, (R - 7 * k) * 0.5, 5)) - 7 * k
    if empty:
        cv.over(hex_rgba('#1B1340', 0.55), fill(d))
        cv.over((1, 1, 1, 0.22), ring_band(d, 2.5 * k, 2.5 * k) * fill(d) * (cv.y < cy).astype(np.float32))
        return save(cv.image(), name)
    badge(cv, d, '#FFF27A', '#FFB300', '#9A5300', 5 * k, cy - R, cy + R, gloss=0.5)
    inner = polygon(cv, star_points(cx, cy + R * 0.06, R * 0.55, R * 0.27, 5))
    cv.over((1, 1, 1, 0.22), fill(inner) * (cv.y < cy + R * 0.05).astype(np.float32))
    return save(cv.image(), name)


def coin_icon(name, size=128):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.42
    badge(cv, circle(cv, cx, cy, R), '#FFE36A', '#F0A111', '#8A4B00', 5 * k, cy - R, cy + R, gloss=0.0)
    inner = circle(cv, cx, cy, R * 0.74)
    cv.over(hex_rgba('#D98A0C'), np.clip(fill(inner - 2.5 * k) - fill(inner), 0, 1))
    shade_layers(cv, inner, cy - R * 0.74, cy + R * 0.74, hex_rgba('#FFD54A'), hex_rgba('#F7B21E'), gloss=0.0, bevel=0.0, shade=0.25)
    # embossed domino tile: a raised ivory-gold tile with a dividing bar and one pip per half
    tile = rr(cv.x, cv.y, cx, cy, R * 0.30, R * 0.48, R * 0.12)
    cv.over(hex_rgba('#A65A00', 0.85), fill(np.roll(tile, int(3 * k * SS), axis=0)))
    cv.over(vgrad(cv, cy - R * 0.48, cy + R * 0.48, hex_rgba('#FFF6C4'), hex_rgba('#FFD452')), fill(tile))
    marks = np.minimum(rr(cv.x, cv.y, cx, cy, R * 0.20, R * 0.04, R * 0.04),
                       np.minimum(circle(cv, cx, cy - R * 0.24, R * 0.09), circle(cv, cx, cy + R * 0.24, R * 0.09)))
    cv.over(hex_rgba('#C4790A'), fill(marks))
    gl = fill(np.maximum(circle(cv, cx, cy, R - 6 * k), cv.y - (cy - R * 0.2)))
    cv.over((1, 1, 1, 0.40), gl * np.clip((cy - cv.y) / R, 0, 1))
    return save(cv.image(), name)


def crystal_icon(name, size=128):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.44
    pts = [(cx, cy - R), (cx + R * 0.62, cy - R * 0.28), (cx + R * 0.42, cy + R * 0.86), (cx - R * 0.42, cy + R * 0.86), (cx - R * 0.62, cy - R * 0.28)]
    d = polygon(cv, pts) - 3 * k
    badge(cv, d, '#FF9BD0', '#F0287A', '#7C0E3E', 5 * k, cy - R, cy + R, gloss=0.0)
    facet = polygon(cv, [(cx, cy - R + 8 * k), (cx + R * 0.30, cy - R * 0.2), (cx, cy + R * 0.7), (cx - R * 0.30, cy - R * 0.2)])
    cv.over((1, 1, 1, 0.35), fill(facet))
    left = polygon(cv, [(cx - R * 0.55, cy - R * 0.24), (cx - R * 0.30, cy - R * 0.2), (cx, cy + R * 0.7), (cx - R * 0.36, cy + R * 0.8)])
    cv.over((0.5, 0, 0.2, 0.25), fill(left))
    return save(cv.image(), name)


def vase_icon(name, size=128):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.44
    body = circle(cv, cx, cy + R * 0.22, R * 0.58)
    neck = rr(cv.x, cv.y, cx, cy - R * 0.48, R * 0.22, R * 0.34, R * 0.08)
    lip = rr(cv.x, cv.y, cx, cy - R * 0.82, R * 0.40, R * 0.12, R * 0.1)
    foot = rr(cv.x, cv.y, cx, cy + R * 0.82, R * 0.34, R * 0.1, R * 0.06)
    d = np.minimum(np.minimum(body, neck), np.minimum(lip, foot))
    badge(cv, d, '#9CC8FF', '#2F6BE8', '#122C77', 5 * k, cy - R, cy + R, gloss=0.4)
    band = np.maximum(body, np.abs(cv.y - (cy + R * 0.24)) - R * 0.09)
    cv.over(hex_rgba('#FFFFFF', 0.85), fill(band + 3 * k))
    return save(cv.image(), name)


def ball_icon(name, size=128, color='#5C6B85', light='#D9E2F2', two=False):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * (0.30 if two else 0.40)
    centers = [(cx - R * 0.62, cy + R * 0.42), (cx + R * 0.62, cy - R * 0.36)] if two else [(cx, cy)]
    for (bx, by) in centers:
        d = circle(cv, bx, by, R)
        drop_shadow(cv, d - 4 * k, 5 * k, 3, 0.35)
        cv.over(hex_rgba('#1A2133'), fill(d - 5 * k))
        dist = np.sqrt((cv.x - (bx - R * 0.35)) ** 2 + (cv.y - (by - R * 0.4)) ** 2) / (R * 1.6)
        t = np.clip(dist, 0, 1)[..., None]
        a = np.array(hex_rgba(light)[:3], np.float32)[None, None, :]
        b = np.array(hex_rgba(color)[:3], np.float32)[None, None, :]
        cv.over(a + (b - a) * t, fill(d))
        cv.over((1, 1, 1, 0.8), fill(circle(cv, bx - R * 0.38, by - R * 0.42, R * 0.17)))
    return save(cv.image(), name)


def chain_icon(name, size=128):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.44

    def link(ax, ay, bx, by, rad, th):
        outer = segment(cv, ax, ay, bx, by, rad)
        return np.maximum(outer, -(outer + th))
    for d in (link(cx - R * 0.55, cy + R * 0.25, cx - R * 0.05, cy - R * 0.25, R * 0.30, R * 0.2),
              link(cx + R * 0.05, cy + R * 0.25, cx + R * 0.55, cy - R * 0.25, R * 0.30, R * 0.2)):
        badge(cv, d, '#FFE08A', '#F29A12', '#7A4300', 4 * k, cy - R, cy + R, gloss=0.3)
    return save(cv.image(), name)


def lock_icon(name, size=128):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.44
    ring = circle(cv, cx, cy - R * 0.18, R * 0.42)
    shackle = np.maximum(np.maximum(ring, -(ring + R * 0.16)), cv.y - (cy - R * 0.05))
    body = rr(cv.x, cv.y, cx, cy + R * 0.38, R * 0.6, R * 0.5, R * 0.16)
    badge(cv, shackle, '#E9EDF5', '#9AA6BD', '#3B4458', 4 * k, cy - R, cy, gloss=0.2)
    badge(cv, body, '#FFE36A', '#F0A111', '#7E4306', 5 * k, cy - R * 0.12, cy + R * 0.88, gloss=0.35)
    hole = np.minimum(circle(cv, cx, cy + R * 0.3, R * 0.12), rr(cv.x, cv.y, cx, cy + R * 0.52, R * 0.05, R * 0.16, R * 0.04))
    cv.over(hex_rgba('#6B3A00'), fill(hole))
    return save(cv.image(), name)


def domino_icon(name, size=128):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.44
    d = rr(cv.x, cv.y, cx, cy, R * 0.52, R * 0.92, R * 0.2)
    badge(cv, d, '#FFFFFF', '#E6DCCB', '#3A2F55', 5 * k, cy - R, cy + R, gloss=0.3)
    cv.over(hex_rgba('#3A2F55'), fill(rr(cv.x, cv.y, cx, cy, R * 0.38, 2.5 * k, 2.5 * k)))
    for (px, py) in [(cx, cy - R * 0.46), (cx - R * 0.22, cy + R * 0.3), (cx + R * 0.22, cy + R * 0.62)]:
        cv.over(hex_rgba('#3A2F55'), fill(circle(cv, px, py, R * 0.11)))
    return save(cv.image(), name)


def gift_icon(name, size=128):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.44
    box = rr(cv.x, cv.y, cx, cy + R * 0.3, R * 0.78, R * 0.58, R * 0.12)
    lid = rr(cv.x, cv.y, cx, cy - R * 0.32, R * 0.9, R * 0.2, R * 0.1)
    badge(cv, box, '#FF9AD5', '#E8338C', '#6E0F3F', 5 * k, cy - R * 0.3, cy + R * 0.9, gloss=0.2)
    badge(cv, lid, '#FFB6E0', '#F04D9E', '#6E0F3F', 5 * k, cy - R * 0.52, cy - R * 0.12, gloss=0.4)
    rib = np.minimum(rr(cv.x, cv.y, cx, cy + R * 0.18, R * 0.14, R * 0.72, 2 * k), rr(cv.x, cv.y, cx, cy - R * 0.32, R * 0.9, R * 0.08, 2 * k))
    cv.over(hex_rgba('#FFE36A'), fill(rib))
    bow = np.minimum(circle(cv, cx - R * 0.26, cy - R * 0.66, R * 0.2), circle(cv, cx + R * 0.26, cy - R * 0.66, R * 0.2))
    badge(cv, bow, '#FFF08A', '#FFB300', '#7E4306', 4 * k, cy - R * 0.9, cy - R * 0.45, gloss=0.3, shadow=False)
    return save(cv.image(), name)


def trophy_icon(name, size=128):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.44
    cup = np.maximum(circle(cv, cx, cy - R * 0.38, R * 0.62), cv.y - (cy + R * 0.12))
    cup = np.minimum(cup, rr(cv.x, cv.y, cx, cy - R * 0.62, R * 0.62, R * 0.24, R * 0.06))
    hl = circle(cv, cx - R * 0.62, cy - R * 0.4, R * 0.28)
    hr = circle(cv, cx + R * 0.62, cy - R * 0.4, R * 0.28)
    handles = np.minimum(np.maximum(hl, -(hl + R * 0.14)), np.maximum(hr, -(hr + R * 0.14)))
    stem = rr(cv.x, cv.y, cx, cy + R * 0.36, R * 0.12, R * 0.26, 2 * k)
    base = rr(cv.x, cv.y, cx, cy + R * 0.74, R * 0.5, R * 0.16, R * 0.06)
    d = np.minimum(np.minimum(cup, handles), np.minimum(stem, base))
    badge(cv, d, '#FFF27A', '#FFAE1A', '#7E4306', 5 * k, cy - R, cy + R, gloss=0.45)
    return save(cv.image(), name)


def bulb_icon(name, size=128):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.44
    glass = np.minimum(circle(cv, cx, cy - R * 0.2, R * 0.6), rr(cv.x, cv.y, cx, cy + R * 0.38, R * 0.3, R * 0.24, R * 0.08))
    badge(cv, glass, '#FFFBC2', '#FFD23F', '#7E4306', 5 * k, cy - R * 0.8, cy + R * 0.6, gloss=0.5)
    cap = rr(cv.x, cv.y, cx, cy + R * 0.72, R * 0.3, R * 0.16, R * 0.08)
    badge(cv, cap, '#D7DEEA', '#8E9AB2', '#3B4458', 4 * k, cy + R * 0.56, cy + R * 0.9, gloss=0.2, shadow=False)
    return save(cv.image(), name)


def world_emblem(name, world, size=220):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.44
    if world == 1:  # Toy Workshop: three toppling dominoes
        for i, ang in enumerate([-24, -10, 0]):
            a = math.radians(ang)
            ox = cx + (i - 1) * R * 0.55
            pts = []
            for (px, py) in [(-0.2, -0.62), (0.2, -0.62), (0.2, 0.62), (-0.2, 0.62)]:
                x, y = px * R, py * R
                pts.append((ox + x * math.cos(a) - y * math.sin(a), cy + R * 0.18 + x * math.sin(a) + y * math.cos(a)))
            badge(cv, polygon(cv, pts) - 4 * k, '#FFFFFF', '#E6DCCB', '#3A2F55', 4 * k, cy - R, cy + R, gloss=0.25)
            pip_x = ox - math.sin(a) * (-R * 0.3)
            pip_y = cy + R * 0.18 + math.cos(a) * (-R * 0.3)
            cv.over(hex_rgba('#3A2F55'), fill(circle(cv, pip_x, pip_y, R * 0.07)))
    elif world == 2:  # Frost Peaks: ice block with a snowflake
        badge(cv, rr(cv.x, cv.y, cx, cy, R * 0.8, R * 0.8, R * 0.18), '#E6FAFF', '#7FD6F7', '#1E6E9C', 5 * k, cy - R, cy + R, gloss=0.5)
        flake = None
        for i in range(3):
            a = math.radians(90 + i * 60)
            s = segment(cv, cx - math.cos(a) * R * 0.5, cy - math.sin(a) * R * 0.5, cx + math.cos(a) * R * 0.5, cy + math.sin(a) * R * 0.5, R * 0.06)
            flake = s if flake is None else np.minimum(flake, s)
        cv.over(hex_rgba('#1E6E9C', 0.45), fill(flake - 2.5 * k))
        cv.over(hex_rgba('#FFFFFF'), fill(flake))
    elif world == 3:  # Clockwork Garden: gear
        ang = np.arctan2(cv.y - cy, cv.x - cx)
        rad = np.sqrt((cv.x - cx) ** 2 + (cv.y - cy) ** 2)
        teeth = R * (0.66 + 0.13 * np.clip(np.cos(ang * 8) * 3, -1, 1))
        d = np.maximum(rad - teeth, -(rad - R * 0.24))
        badge(cv, d, '#C9F59A', '#56C24F', '#1F5E22', 5 * k, cy - R, cy + R, gloss=0.35)
    elif world == 4:  # Sunset Canyon: sun over a mesa
        badge(cv, circle(cv, cx, cy - R * 0.1, R * 0.55), '#FFE070', '#FF7B2E', '#7A2A06', 5 * k, cy - R * 0.7, cy + R * 0.5, gloss=0.3)
        mesa = polygon(cv, [(cx - R, cy + R * 0.85), (cx - R * 0.55, cy + R * 0.2), (cx + R * 0.15, cy + R * 0.2), (cx + R * 0.35, cy + R * 0.45),
                            (cx + R, cy + R * 0.45), (cx + R, cy + R * 0.85)]) - 3 * k
        badge(cv, mesa, '#E0855A', '#A8462A', '#4E1A0C', 5 * k, cy + R * 0.2, cy + R * 0.85, gloss=0.15)
    elif world == 5:  # Rope Harbor: anchor
        ring = circle(cv, cx, cy - R * 0.62, R * 0.18)
        ring = np.maximum(ring, -(ring + R * 0.09))
        shaft = rr(cv.x, cv.y, cx, cy + R * 0.05, R * 0.08, R * 0.6, R * 0.04)
        bar = rr(cv.x, cv.y, cx, cy - R * 0.28, R * 0.36, R * 0.07, R * 0.05)
        arc = circle(cv, cx, cy + R * 0.05, R * 0.72)
        arc = np.maximum(np.maximum(arc, -(arc + R * 0.14)), -(cv.y - (cy + R * 0.2)))
        badge(cv, np.minimum(np.minimum(ring, shaft), np.minimum(bar, arc)), '#9FE6FF', '#2D8FD1', '#0E3A66', 5 * k, cy - R, cy + R, gloss=0.3)
    elif world == 6:  # Spring Factory: coil spring between plates
        d = None
        for i in range(4):
            y = cy - R * 0.55 + i * R * 0.36
            s = segment(cv, cx - R * 0.55, y + R * 0.12, cx + R * 0.55, y - R * 0.12, R * 0.11)
            d = s if d is None else np.minimum(d, s)
        plate = np.minimum(rr(cv.x, cv.y, cx, cy - R * 0.82, R * 0.7, R * 0.1, R * 0.05), rr(cv.x, cv.y, cx, cy + R * 0.82, R * 0.7, R * 0.1, R * 0.05))
        badge(cv, d, '#FFE08A', '#F29A12', '#6E3B00', 4 * k, cy - R, cy + R, gloss=0.3)
        badge(cv, plate, '#D7DEEA', '#7F8BA6', '#2E3548', 4 * k, cy - R, cy + R, gloss=0.25)
    elif world == 7:  # Magnet Lab: horseshoe magnet
        outer = circle(cv, cx, cy - R * 0.05, R * 0.72)
        horse = np.maximum(np.maximum(outer, -(outer + R * 0.32)), cv.y - (cy + R * 0.35))
        legs = np.minimum(rr(cv.x, cv.y, cx - R * 0.56, cy + R * 0.5, R * 0.16, R * 0.3, R * 0.03), rr(cv.x, cv.y, cx + R * 0.56, cy + R * 0.5, R * 0.16, R * 0.3, R * 0.03))
        badge(cv, np.minimum(horse, legs), '#FF8A80', '#E8333C', '#6E0F16', 5 * k, cy - R, cy + R, gloss=0.35)
        tips = np.minimum(rr(cv.x, cv.y, cx - R * 0.56, cy + R * 0.7, R * 0.16, R * 0.12, R * 0.03), rr(cv.x, cv.y, cx + R * 0.56, cy + R * 0.7, R * 0.16, R * 0.12, R * 0.03))
        cv.over(hex_rgba('#E9EDF5'), fill(tips))
    else:  # Pop Festival: balloon
        bal = circle(cv, cx, cy - R * 0.18, R * 0.62)
        knot = polygon(cv, [(cx - R * 0.1, cy + R * 0.55), (cx + R * 0.1, cy + R * 0.55), (cx, cy + R * 0.42)])
        badge(cv, np.minimum(bal, knot), '#FFA6DE', '#E8338C', '#6E0F3F', 5 * k, cy - R, cy + R * 0.6, gloss=0.5)
        cv.over(hex_rgba('#6E0F3F'), fill(segment(cv, cx, cy + R * 0.56, cx + R * 0.12, cy + R * 0.95, 2 * k)))
    return save(cv.image(), name)


# --------------------------------------------------------------------------------------------- particles & misc

def particle_sprites():
    k = S
    cv = Canvas(int(48 * k), int(48 * k))
    c = 24 * k
    cv.over((1, 1, 1, 0.6), blur_alpha(cv, fill(circle(cv, c, c, 8 * k)), 4))
    cv.over((1, 1, 1, 1), fill(polygon(cv, star_points(c, c, 22 * k, 5 * k, 4))))
    save(cv.image(), 'fx_sparkle')
    cv = Canvas(int(64 * k), int(64 * k))
    c = 32 * k
    r = np.sqrt((cv.x - c) ** 2 + (cv.y - c) ** 2) / (30 * k)
    cv.over((1, 1, 1, 1), np.clip(1 - r, 0, 1) ** 2)
    save(cv.image(), 'fx_glow')
    cv = Canvas(int(24 * k), int(36 * k))
    cv.over((1, 1, 1, 1), fill(rr(cv.x, cv.y, 12 * k, 18 * k, 9 * k, 15 * k, 3 * k)))
    cv.over((0, 0, 0, 0.18), fill(rr(cv.x, cv.y, 12 * k, 24 * k, 9 * k, 9 * k, 3 * k)))
    save(cv.image(), 'fx_confetti')
    cv = Canvas(int(32 * k), int(32 * k))
    cv.over((1, 1, 1, 1), fill(circle(cv, 16 * k, 16 * k, 13 * k)))
    save(cv.image(), 'fx_pip')


def track_sprites():
    k = S
    h = 30 * k
    W, H = int(120 * k), int(h + 8 * k)
    cv = Canvas(W, H)
    d = rr(cv.x, cv.y, W / 2, H / 2, W / 2 - 3 * k, h / 2, h / 2)
    cv.over(hex_rgba('#1B1340', 0.55), fill(d))
    cv.over((0, 0, 0, 0.35), ring_band(d, 3 * k, 3 * k) * fill(d) * (cv.y < H / 2).astype(np.float32))
    cv.over((1, 1, 1, 0.25), np.clip(1 - np.abs(d) / (1.5 * k), 0, 1) * (cv.y > H / 2).astype(np.float32))
    edges = (int(h / 2 + 6 * k), int(h / 2 + 6 * k), int(H / 2) - 1, H - int(H / 2) - 1)
    save(cv.image(), 'track', edges)
    for color in ['green', 'gold', 'blue']:
        st = style(color)
        cv = Canvas(W, H)
        d = rr(cv.x, cv.y, W / 2, H / 2, W / 2 - 3 * k, h / 2 - 3 * k, h / 2 - 3 * k)
        shade_layers(cv, d, H / 2 - h / 2, H / 2 + h / 2, st['top'], st['bottom'], gloss=0.45, gloss_h=0.5, bevel=0.4, shade=0.2)
        save(cv.image(), 'fill_' + color, edges)


def text_effect(W, H, text, font, cx, cy, top_rgb, bottom_rgb, outline_px, shadow_px):
    """White-hot display text: vertical gradient fill, thick ink outline, inner top highlight, soft drop shadow."""
    glyph = Image.new('L', (W, H), 0)
    ImageDraw.Draw(glyph).text((cx, cy), text, font=font, anchor='mm', fill=255)
    stroke = Image.new('L', (W, H), 0)
    ImageDraw.Draw(stroke).text((cx, cy), text, font=font, anchor='mm', fill=255, stroke_width=outline_px, stroke_fill=255)
    g = np.asarray(glyph, np.float32) / 255
    s = np.asarray(stroke, np.float32) / 255
    bbox = glyph.getbbox() or (0, 0, W, H)
    t = np.clip((np.arange(H)[:, None] - bbox[1]) / max(bbox[3] - bbox[1], 1), 0, 1)
    top, bot = np.array(top_rgb, np.float32), np.array(bottom_rgb, np.float32)
    fill_rgb = top[None, None, :] + (bot - top)[None, None, :] * t[..., None]
    # inner highlight: glyph minus glyph shifted down
    shifted = np.zeros_like(g)
    off = max(2, outline_px // 2)
    shifted[off:, :] = g[:-off, :]
    hl = np.clip(g - shifted, 0, 1) * 0.65
    shadow = np.zeros_like(s)
    shadow[shadow_px:, :] = s[:-shadow_px, :]
    shadow = np.asarray(Image.fromarray((shadow * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(outline_px * 0.4)), np.float32) / 255
    ink = np.array([43, 31, 79], np.float32) / 255
    rgb = np.zeros((H, W, 3), np.float32)
    a = np.zeros((H, W), np.float32)

    def over(col, al):
        nonlocal rgb, a
        col = np.broadcast_to(col, rgb.shape)
        rgb = col * al[..., None] + rgb * (1 - al[..., None])
        a = al + a * (1 - al)
    over(np.array([18, 10, 40], np.float32) / 255, shadow * 0.6)
    over(ink, s)
    over(fill_rgb / 255, g)
    over(np.ones(3, np.float32), hl)
    out = np.dstack([np.where(a[..., None] > 1e-6, rgb, 0), a])
    return Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), 'RGBA')


def logo(font_path):
    k = S
    W, H = int(1000 * k), int(560 * k)
    img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    f1 = ImageFont.truetype(font_path, int(150 * k))
    f2 = ImageFont.truetype(font_path, int(200 * k))
    top = text_effect(W, H, 'DOMINO', f1, W / 2, 160 * k, (255, 255, 255), (198, 236, 255), int(13 * k), int(12 * k))
    bottom = text_effect(W, H, 'SMASH!', f2, W / 2, 360 * k, (255, 245, 150), (255, 146, 24), int(15 * k), int(14 * k))
    img.alpha_composite(top.rotate(3, resample=Image.BICUBIC, center=(W / 2, 160 * k)))
    img.alpha_composite(bottom.rotate(-2, resample=Image.BICUBIC, center=(W / 2, 360 * k)))
    return save(img, 'logo')


# --------------------------------------------------------------------------------------------- glyphs (white, for buttons)

FONT = None


def glyph_out(name, cv, d=None, mask=None):
    """White glyph with a hard translucent drop, so it reads on any button colour."""
    k = S
    a = fill(d) if mask is None else mask
    drop = np.roll(a, int(4 * k * SS), axis=0)
    cv.over((0.08, 0.05, 0.20, 0.40), drop)
    cv.over(vgrad(cv, 0, cv.h, (1, 1, 1, 1), hex_rgba('#E6ECFF')), a)
    return save(cv.image(), name)


def text_mask(cv, text, size_px):
    img = Image.new('L', (cv.w * SS, cv.h * SS), 0)
    font = ImageFont.truetype(FONT, int(size_px * SS))
    ImageDraw.Draw(img).text((cv.w * SS / 2, cv.h * SS / 2 + size_px * SS * 0.04), text, font=font, anchor='mm', fill=255)
    return np.asarray(img, np.float32) / 255.0


def ring(cv, cx, cy, r, th):
    return np.abs(np.sqrt((cv.x - cx) ** 2 + (cv.y - cy) ** 2) - r) - th


def angle_mask_deg(cv, cx, cy):
    return np.degrees(np.arctan2(cv.y - cy, cv.x - cx))


def glyphs(only):
    size = 96

    def new():
        n = int(size * S)
        return Canvas(n, n), n / 2.0, n / 2.0, n * 0.40

    jobs = {}

    def job(fn):
        jobs['glyph_' + fn.__name__[2:]] = fn
        return fn

    @job
    def g_pause(cv, cx, cy, R):
        return np.minimum(rr(cv.x, cv.y, cx - R * 0.32, cy, R * 0.17, R * 0.62, R * 0.1), rr(cv.x, cv.y, cx + R * 0.32, cy, R * 0.17, R * 0.62, R * 0.1))

    @job
    def g_play(cv, cx, cy, R):
        return polygon(cv, [(cx - R * 0.36, cy - R * 0.52), (cx + R * 0.56, cy), (cx - R * 0.36, cy + R * 0.52)]) - R * 0.12

    @job
    def g_restart(cv, cx, cy, R):
        r, th = R * 0.56, R * 0.14
        ang = angle_mask_deg(cv, cx, cy)
        arc = np.maximum(ring(cv, cx, cy, r, th), -np.maximum(-(ang + 120), ang + 55) * R * 0.02)
        t0 = math.radians(-120)
        px, py = cx + r * math.cos(t0), cy + r * math.sin(t0)
        tx, ty = -math.sin(t0), math.cos(t0)  # tangent towards increasing angle
        nx, ny = math.cos(t0), math.sin(t0)
        head = polygon(cv, [(px + tx * R * 0.44, py + ty * R * 0.44), (px + nx * R * 0.34 - tx * R * 0.04, py + ny * R * 0.34 - ty * R * 0.04),
                            (px - nx * R * 0.34 - tx * R * 0.04, py - ny * R * 0.34 - ty * R * 0.04)]) - R * 0.04
        return np.minimum(arc, head)

    @job
    def g_home(cv, cx, cy, R):
        roof = polygon(cv, [(cx, cy - R * 0.66), (cx + R * 0.68, cy - R * 0.02), (cx - R * 0.68, cy - R * 0.02)]) - R * 0.08
        body = rr(cv.x, cv.y, cx, cy + R * 0.30, R * 0.48, R * 0.40, R * 0.08)
        door = rr(cv.x, cv.y, cx, cy + R * 0.50, R * 0.15, R * 0.30, R * 0.07)
        return np.maximum(np.minimum(roof, body), -door)

    @job
    def g_gear(cv, cx, cy, R):
        ang = np.arctan2(cv.y - cy, cv.x - cx)
        rad = np.sqrt((cv.x - cx) ** 2 + (cv.y - cy) ** 2)
        teeth = R * (0.60 + 0.16 * np.clip(np.cos(ang * 8) * 2.6, -1, 1))
        return np.maximum(rad - teeth, -(rad - R * 0.24))

    @job
    def g_close(cv, cx, cy, R):
        e = R * 0.48
        return np.minimum(segment(cv, cx - e, cy - e, cx + e, cy + e, R * 0.16), segment(cv, cx + e, cy - e, cx - e, cy + e, R * 0.16))

    @job
    def g_info(cv, cx, cy, R):
        return {'mask': text_mask(cv, '?', size * S * 0.78)}

    @job
    def g_i(cv, cx, cy, R):
        return {'mask': text_mask(cv, 'i', size * S * 0.78)}

    def speaker(cv, cx, cy, R):
        box = rr(cv.x, cv.y, cx - R * 0.50, cy, R * 0.15, R * 0.22, R * 0.05)
        cone = polygon(cv, [(cx - R * 0.42, cy - R * 0.22), (cx - R * 0.06, cy - R * 0.56), (cx - R * 0.06, cy + R * 0.56), (cx - R * 0.42, cy + R * 0.22)]) - R * 0.05
        return np.minimum(box, cone)

    @job
    def g_sound_on(cv, cx, cy, R):
        ang = angle_mask_deg(cv, cx, cy)
        waves = None
        for r in (R * 0.34, R * 0.62):
            w = np.maximum(ring(cv, cx - R * 0.02, cy, r, R * 0.07), np.abs(ang) - 48)
            waves = w if waves is None else np.minimum(waves, w)
        return np.minimum(speaker(cv, cx, cy, R), waves)

    @job
    def g_sound_off(cv, cx, cy, R):
        e = R * 0.22
        x0 = cx + R * 0.42
        cross = np.minimum(segment(cv, x0 - e, cy - e, x0 + e, cy + e, R * 0.09), segment(cv, x0 + e, cy - e, x0 - e, cy + e, R * 0.09))
        return np.minimum(speaker(cv, cx, cy, R), cross)

    def note(cv, cx, cy, R):
        heads = np.minimum(circle(cv, cx - R * 0.40, cy + R * 0.42, R * 0.19), circle(cv, cx + R * 0.34, cy + R * 0.28, R * 0.19))
        stems = np.minimum(rr(cv.x, cv.y, cx - R * 0.27, cy - R * 0.05, R * 0.065, R * 0.47, R * 0.03), rr(cv.x, cv.y, cx + R * 0.47, cy - R * 0.19, R * 0.065, R * 0.47, R * 0.03))
        beam = polygon(cv, [(cx - R * 0.335, cy - R * 0.52), (cx + R * 0.535, cy - R * 0.80), (cx + R * 0.535, cy - R * 0.56), (cx - R * 0.335, cy - R * 0.28)])
        return np.minimum(np.minimum(heads, stems), beam)

    @job
    def g_music_on(cv, cx, cy, R):
        return note(cv, cx, cy, R)

    @job
    def g_music_off(cv, cx, cy, R):
        e = R * 0.66
        slash = segment(cv, cx - e, cy - e, cx + e, cy + e, R * 0.08)
        gap = segment(cv, cx - e, cy - e, cx + e, cy + e, R * 0.20)
        return np.minimum(np.maximum(note(cv, cx, cy, R), -gap), slash)

    @job
    def g_vibrate(cv, cx, cy, R):
        phone = np.maximum(rr(cv.x, cv.y, cx, cy, R * 0.30, R * 0.56, R * 0.10), -rr(cv.x, cv.y, cx, cy - R * 0.04, R * 0.17, R * 0.36, R * 0.03))
        lines = None
        for sx, h in ((R * 0.50, R * 0.30), (R * 0.70, R * 0.18)):
            for sgn in (-1, 1):
                s = segment(cv, cx + sgn * sx, cy - h, cx + sgn * sx, cy + h, R * 0.065)
                lines = s if lines is None else np.minimum(lines, s)
        return np.minimum(phone, lines)

    @job
    def g_back(cv, cx, cy, R):
        t = R * 0.15
        return np.minimum(segment(cv, cx + R * 0.52, cy, cx - R * 0.46, cy, t),
                          np.minimum(segment(cv, cx - R * 0.50, cy, cx - R * 0.08, cy - R * 0.44, t), segment(cv, cx - R * 0.50, cy, cx - R * 0.08, cy + R * 0.44, t)))

    @job
    def g_next(cv, cx, cy, R):
        t = R * 0.15
        return np.minimum(segment(cv, cx - R * 0.52, cy, cx + R * 0.46, cy, t),
                          np.minimum(segment(cv, cx + R * 0.50, cy, cx + R * 0.08, cy - R * 0.44, t), segment(cv, cx + R * 0.50, cy, cx + R * 0.08, cy + R * 0.44, t)))

    @job
    def g_check(cv, cx, cy, R):
        t = R * 0.17
        return np.minimum(segment(cv, cx - R * 0.56, cy + R * 0.02, cx - R * 0.16, cy + R * 0.42, t), segment(cv, cx - R * 0.16, cy + R * 0.42, cx + R * 0.58, cy - R * 0.44, t))

    @job
    def g_plus(cv, cx, cy, R):
        return np.minimum(rr(cv.x, cv.y, cx, cy, R * 0.58, R * 0.16, R * 0.1), rr(cv.x, cv.y, cx, cy, R * 0.16, R * 0.58, R * 0.1))

    @job
    def g_cart(cv, cx, cy, R):
        basket = polygon(cv, [(cx - R * 0.50, cy - R * 0.38), (cx + R * 0.68, cy - R * 0.38), (cx + R * 0.48, cy + R * 0.20), (cx - R * 0.34, cy + R * 0.20)]) - R * 0.05
        handle = segment(cv, cx - R * 0.50, cy - R * 0.36, cx - R * 0.70, cy - R * 0.62, R * 0.08)
        wheels = np.minimum(circle(cv, cx - R * 0.26, cy + R * 0.50, R * 0.13), circle(cv, cx + R * 0.38, cy + R * 0.50, R * 0.13))
        return np.minimum(np.minimum(basket, handle), wheels)

    @job
    def g_calendar(cv, cx, cy, R):
        body = rr(cv.x, cv.y, cx, cy + R * 0.08, R * 0.62, R * 0.56, R * 0.12)
        cells = None
        for j in range(2):
            for i in range(3):
                c = rr(cv.x, cv.y, cx - R * 0.34 + i * R * 0.34, cy + R * 0.06 + j * R * 0.28, R * 0.10, R * 0.08, R * 0.03)
                cells = c if cells is None else np.minimum(cells, c)
        rings = np.minimum(rr(cv.x, cv.y, cx - R * 0.30, cy - R * 0.52, R * 0.08, R * 0.16, R * 0.06), rr(cv.x, cv.y, cx + R * 0.30, cy - R * 0.52, R * 0.08, R * 0.16, R * 0.06))
        return np.minimum(np.maximum(body, -cells), rings)

    @job
    def g_video(cv, cx, cy, R):
        body = rr(cv.x, cv.y, cx - R * 0.14, cy, R * 0.46, R * 0.38, R * 0.10)
        lens = polygon(cv, [(cx + R * 0.26, cy), (cx + R * 0.70, cy - R * 0.34), (cx + R * 0.70, cy + R * 0.34)]) - R * 0.04
        return np.minimum(body, lens)

    @job
    def g_menu(cv, cx, cy, R):
        bars = None
        for j in (-1, 0, 1):
            b = rr(cv.x, cv.y, cx, cy + j * R * 0.40, R * 0.58, R * 0.12, R * 0.12)
            bars = b if bars is None else np.minimum(bars, b)
        return bars

    @job
    def g_lock(cv, cx, cy, R):
        rg = circle(cv, cx, cy - R * 0.18, R * 0.36)
        shackle = np.maximum(np.maximum(rg, -(rg + R * 0.14)), cv.y - (cy - R * 0.05))
        body = rr(cv.x, cv.y, cx, cy + R * 0.30, R * 0.52, R * 0.40, R * 0.12)
        hole = np.minimum(circle(cv, cx, cy + R * 0.24, R * 0.10), rr(cv.x, cv.y, cx, cy + R * 0.42, R * 0.045, R * 0.14, R * 0.04))
        return np.minimum(shackle, np.maximum(body, -hole))

    for name, fn in jobs.items():
        if only and only not in name:
            continue
        cv, cx, cy, R = new()
        out = fn(cv, cx, cy, R)
        if isinstance(out, dict):
            glyph_out(name, cv, mask=out['mask'])
        else:
            glyph_out(name, cv, d=out)


# --------------------------------------------------------------------------------------------- hand, badges, pattern

def hand_pointer(name, size=200):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.44
    palm = rr(cv.x, cv.y, cx + R * 0.10, cy + R * 0.36, R * 0.40, R * 0.36, R * 0.22)
    index = segment(cv, cx - R * 0.14, cy + R * 0.16, cx - R * 0.14, cy - R * 0.76, R * 0.15)
    knuckles = np.minimum(np.minimum(circle(cv, cx + R * 0.10, cy + R * 0.02, R * 0.15), circle(cv, cx + R * 0.32, cy + R * 0.08, R * 0.14)),
                          circle(cv, cx + R * 0.47, cy + R * 0.20, R * 0.12))
    thumb = segment(cv, cx - R * 0.26, cy + R * 0.40, cx - R * 0.52, cy + R * 0.06, R * 0.13)
    hand = np.minimum(np.minimum(palm, index), np.minimum(knuckles, thumb))
    cuff = rr(cv.x, cv.y, cx + R * 0.10, cy + R * 0.84, R * 0.40, R * 0.13, R * 0.06)
    drop_shadow(cv, np.minimum(hand, cuff) - 5 * k, 7 * k, 4, 0.35)
    cv.over(hex_rgba(INK_HEX), fill(np.minimum(hand, cuff) - 5 * k))
    shade_layers(cv, hand, cy - R, cy + R * 0.75, hex_rgba('#FFFFFF'), hex_rgba('#E3E0F0'), gloss=0.0, bevel=0.5, shade=0.15)
    seams = np.minimum(segment(cv, cx + R * 0.21, cy + R * 0.10, cx + R * 0.21, cy + R * 0.22, R * 0.018),
                       segment(cv, cx + R * 0.40, cy + R * 0.18, cx + R * 0.40, cy + R * 0.30, R * 0.018))
    cv.over(hex_rgba('#B9B3D6'), fill(seams))
    shade_layers(cv, cuff, cy + R * 0.71, cy + R * 0.97, hex_rgba('#7EDBFF'), hex_rgba('#2F9EEE'), gloss=0.3, bevel=0.4, shade=0.2)
    return save(cv.image(), name)


INK_HEX = '#2B1F4F'


def badge_dot(name, size=48):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.40
    d = circle(cv, cx, cy, R)
    drop_shadow(cv, d - 3 * k, 3 * k, 2, 0.35)
    cv.over((1, 1, 1, 1), fill(d - 3.5 * k))
    shade_layers(cv, d, cy - R, cy + R, hex_rgba('#FF7A6E'), hex_rgba('#E8333C'), gloss=0.35, bevel=0.3, shade=0.15)
    return save(cv.image(), name)


def badge_check(name, size=72):
    cv, cx, cy, k = icon_canvas(size)
    R = size * k * 0.40
    d = circle(cv, cx, cy, R)
    drop_shadow(cv, d - 3 * k, 3 * k, 2, 0.35)
    cv.over(hex_rgba('#18561F'), fill(d - 3.5 * k))
    shade_layers(cv, d, cy - R, cy + R, hex_rgba('#9BF06A'), hex_rgba('#3CC23F'), gloss=0.35, bevel=0.4, shade=0.15)
    t = R * 0.16
    tick = np.minimum(segment(cv, cx - R * 0.42, cy + R * 0.02, cx - R * 0.12, cy + R * 0.32, t), segment(cv, cx - R * 0.12, cy + R * 0.32, cx + R * 0.44, cy - R * 0.32, t))
    cv.over((0.05, 0.25, 0.08, 0.5), fill(np.roll(tick, int(2 * k * SS), axis=0)))
    cv.over((1, 1, 1, 1), fill(tick))
    return save(cv.image(), name)


def well_night(name):
    """Inset well for counters and goal chips inside night plates (9-slice)."""
    k = S
    r = 22 * k
    size = int(2 * r + 32 * k)
    pad = int(4 * k)
    W = H = size + 2 * pad
    cv = Canvas(W, H)
    c = W / 2.0
    d = rr(cv.x, cv.y, c, c, size / 2, size / 2, r)
    cv.over(hex_rgba('#1D1547', 0.92), fill(d))
    cv.over((0, 0, 0, 0.35), ring_band(d, 3 * k, 3 * k) * fill(d) * np.clip((c - cv.y) / (size / 2) + 0.4, 0, 1))
    cv.over(hex_rgba('#8C7BEA', 0.55), np.clip(1 - np.abs(d) / (1.4 * k), 0, 1) * np.clip((cv.y - c) / (size / 2) + 0.2, 0, 1))
    e = int(pad + r + 8 * k)
    return save(cv.image(), name, (e, e, e, e), body=(pad, pad, pad, pad))


def pattern_tile(name, px=512, seed=7):
    """Tileable playroom pattern: outlined dominoes and pips, white on transparent (tinted and faded in the UI)."""
    rng = np.random.default_rng(seed)
    cv = Canvas(px, px)
    shapes = []
    tries = 0
    while len(shapes) < 26 and tries < 4000:
        tries += 1
        x, y = rng.uniform(0, px), rng.uniform(0, px)
        kind = 'domino' if len([s for s in shapes if s[0] == 'domino']) < 9 else 'pip'
        rad = 62 if kind == 'domino' else 16
        ok = True
        for (k2, sx, sy, sr, _) in shapes:
            dx = (x - sx + px / 2) % px - px / 2
            dy = (y - sy + px / 2) % px - px / 2
            if math.hypot(dx, dy) < rad + sr + 26:
                ok = False
                break
        if ok:
            shapes.append((kind, x, y, rad, rng.uniform(-35, 35)))
    acc = np.zeros(cv.x.shape, np.float32)
    for (kind, sx, sy, rad, rot) in shapes:
        dx = (cv.x - sx + px / 2) % px - px / 2
        dy = (cv.y - sy + px / 2) % px - px / 2
        a = math.radians(rot)
        lx = dx * math.cos(a) + dy * math.sin(a)
        ly = -dx * math.sin(a) + dy * math.cos(a)
        if kind == 'domino':
            body = rr(lx, ly, 0, 0, 30, 58, 12)
            outline = np.abs(body) - 3.5
            bar = rr(lx, ly, 0, 0, 18, 2.5, 2.5)
            pips = np.minimum(np.sqrt(lx ** 2 + (ly + 30) ** 2) - 6.5, np.sqrt(lx ** 2 + (ly - 30) ** 2) - 6.5)
            acc = np.maximum(acc, fill(np.minimum(np.minimum(outline, bar), pips)))
        else:
            acc = np.maximum(acc, fill(np.sqrt(lx ** 2 + ly ** 2) - 9))
    cv.over((1, 1, 1, 1), acc)
    return save(cv.image(), name)


def main():
    global S, OUT, FONT
    OUT, FONT = sys.argv[1], sys.argv[2]
    S = float(sys.argv[3]) if len(sys.argv) > 3 else 2.0
    only = sys.argv[4] if len(sys.argv) > 4 else ''
    os.makedirs(OUT, exist_ok=True)
    slice_path = os.path.join(OUT, 'slice.json')
    if os.path.exists(slice_path):
        old = json.load(open(slice_path))
        SLICES.update(old.get('slices', {}))
        BODIES.update(old.get('bodies', {}))
    jobs = []
    for c in ['green', 'blue', 'gold', 'red', 'purple', 'ivory', 'gray']:
        jobs += [('btn_' + c, lambda c=c: slab_sprite('btn_' + c, c, 132)),
                 ('btn_' + c + '_pressed', lambda c=c: slab_sprite('btn_' + c + '_pressed', c, 132, pressed=True)),
                 ('round_' + c, lambda c=c: round_sprite('round_' + c, c, 132)),
                 ('round_' + c + '_pressed', lambda c=c: round_sprite('round_' + c + '_pressed', c, 132, pressed=True))]
    jobs += [('plate_night_pill', lambda: slab_sprite('plate_night_pill', 'night', 84, radius_frac=0.5, width_mult=2.4, lip_frac=0.09)),
             ('panel_paper', lambda: panel_sprite('panel_paper', '#FFFBF0', '#FBE6C4', '#E2B985', '#5A3B2A', 56, 14, inner_line=('#FFFFFF', 0.7))),
             ('panel_night', lambda: panel_sprite('panel_night', '#4E3E9E', '#35287A', '#221A55', '#140D33', 32, 10, inner_line=('#8C7BEA', 0.45), ow=4)),
             ('card_ivory', lambda: panel_sprite('card_ivory', '#FFFFFF', '#F4EBDD', '#D2BFA4', '#6E5B4C', 32, 10, ow=4)),
             ('well_paper', lambda: panel_sprite('well_paper', '#F3E2C2', '#EAD4AC', '#EAD4AC', '#C9A877', 28, 0, ow=3)),
             ('well_night', lambda: well_night('well_night'))]
    for c in ['red', 'blue', 'green', 'purple', 'gold']:
        jobs.append(('ribbon_' + c, lambda c=c: ribbon_sprite('ribbon_' + c, c)))
    for v in ['open', 'done', 'current', 'locked']:
        jobs.append(('tile_' + v, lambda v=v: domino_sprite('tile_' + v, v)))
    jobs += [('icon_star', lambda: star_icon('icon_star', 128)),
             ('icon_star_empty', lambda: star_icon('icon_star_empty', 128, empty=True)),
             ('icon_star_big', lambda: star_icon('icon_star_big', 220)),
             ('icon_star_big_empty', lambda: star_icon('icon_star_big_empty', 220, empty=True)),
             ('icon_coin', lambda: coin_icon('icon_coin', 128)),
             ('icon_crystal', lambda: crystal_icon('icon_crystal', 128)),
             ('icon_vase', lambda: vase_icon('icon_vase', 128)),
             ('icon_heavy_ball', lambda: ball_icon('icon_heavy_ball', 128)),
             ('icon_two_balls', lambda: ball_icon('icon_two_balls', 128, color='#3B5BDB', light='#B9C8FF', two=True)),
             ('icon_chain', lambda: chain_icon('icon_chain', 128)),
             ('icon_lock', lambda: lock_icon('icon_lock', 128)),
             ('icon_domino', lambda: domino_icon('icon_domino', 128)),
             ('icon_gift', lambda: gift_icon('icon_gift', 160)),
             ('icon_trophy', lambda: trophy_icon('icon_trophy', 160)),
             ('icon_hint', lambda: bulb_icon('icon_hint', 128)),
             ('hand_pointer', lambda: hand_pointer('hand_pointer', 200)),
             ('badge_dot', lambda: badge_dot('badge_dot', 48)),
             ('badge_check', lambda: badge_check('badge_check', 72)),
             ('pattern_playroom', lambda: pattern_tile('pattern_playroom')),
             ('fx_', particle_sprites),
             ('track', track_sprites),
             ('logo', lambda: logo(FONT))]
    for w in range(1, 9):
        jobs.append(('world_%d' % w, lambda w=w: world_emblem('world_%d' % w, w)))
    for name, fn in jobs:
        if only and only not in name:
            continue
        fn()
    glyphs(only if only.startswith('glyph') else ('' if not only else '\0'))
    with open(slice_path, 'w') as f:
        json.dump({'scale': S, 'slices': SLICES, 'bodies': BODIES}, f, indent=1)
    print('sprites:', len([n for n in os.listdir(OUT) if n.endswith('.png')]))


if __name__ == '__main__':
    main()
