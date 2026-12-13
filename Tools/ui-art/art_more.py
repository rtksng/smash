"""Second batch of Domino Smash UI art: more glyphs, mechanic glyphs, backgrounds, effects and baked hero titles.

Run after art.py with the same arguments: python -I art_more.py <out_dir> <LilitaOne.ttf> [scale] [filter]
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import art
from art import rr, ring, glyph_out, save, badge, icon_canvas, text_effect, angle_mask_deg
from sdfkit import Canvas, fill, circle, segment, polygon, star_points, hex_rgba, SS


def glyph_jobs():
    jobs = {}

    def job(fn):
        jobs['glyph_' + fn.__name__[2:]] = fn
        return fn

    @job
    def g_infinity(cv, cx, cy, R):
        a = ring(cv, cx - R * 0.33, cy, R * 0.27, R * 0.11)
        b = ring(cv, cx + R * 0.33, cy, R * 0.27, R * 0.11)
        return np.minimum(a, b)

    @job
    def g_map(cv, cx, cy, R):
        p1 = polygon(cv, [(cx - R * 0.66, cy - R * 0.40), (cx - R * 0.24, cy - R * 0.56), (cx - R * 0.24, cy + R * 0.44), (cx - R * 0.66, cy + R * 0.58)]) - R * 0.03
        p2 = polygon(cv, [(cx - R * 0.16, cy - R * 0.56), (cx + R * 0.18, cy - R * 0.40), (cx + R * 0.18, cy + R * 0.58), (cx - R * 0.16, cy + R * 0.44)]) - R * 0.03
        p3 = polygon(cv, [(cx + R * 0.26, cy - R * 0.40), (cx + R * 0.66, cy - R * 0.56), (cx + R * 0.66, cy + R * 0.44), (cx + R * 0.26, cy + R * 0.58)]) - R * 0.03
        return np.minimum(np.minimum(p1, p2), p3)

    @job
    def g_trophy(cv, cx, cy, R):
        cup = np.maximum(circle(cv, cx, cy - R * 0.30, R * 0.50), cv.y - (cy + R * 0.12))
        cup = np.minimum(cup, rr(cv.x, cv.y, cx, cy - R * 0.50, R * 0.50, R * 0.20, R * 0.05))
        hl = ring(cv, cx - R * 0.50, cy - R * 0.32, R * 0.20, R * 0.06)
        hr = ring(cv, cx + R * 0.50, cy - R * 0.32, R * 0.20, R * 0.06)
        stem = rr(cv.x, cv.y, cx, cy + R * 0.30, R * 0.09, R * 0.22, R * 0.02)
        base = rr(cv.x, cv.y, cx, cy + R * 0.60, R * 0.38, R * 0.11, R * 0.05)
        return np.minimum(np.minimum(cup, np.minimum(hl, hr)), np.minimum(stem, base))

    @job
    def g_gift(cv, cx, cy, R):
        box = rr(cv.x, cv.y, cx, cy + R * 0.28, R * 0.58, R * 0.40, R * 0.08)
        lid = rr(cv.x, cv.y, cx, cy - R * 0.22, R * 0.68, R * 0.15, R * 0.06)
        gap = rr(cv.x, cv.y, cx, cy + R * 0.10, R * 0.07, R * 0.80, R * 0.02)
        body = np.maximum(np.minimum(box, lid), -gap)
        bow = np.minimum(ring(cv, cx - R * 0.20, cy - R * 0.52, R * 0.15, R * 0.06), ring(cv, cx + R * 0.20, cy - R * 0.52, R * 0.15, R * 0.06))
        return np.minimum(body, bow)

    @job
    def g_shield(cv, cx, cy, R):
        top = rr(cv.x, cv.y, cx, cy - R * 0.25, R * 0.55, R * 0.40, R * 0.12)
        tip = polygon(cv, [(cx - R * 0.55, cy - R * 0.05), (cx + R * 0.55, cy - R * 0.05), (cx, cy + R * 0.70)]) - R * 0.05
        return np.minimum(top, tip)

    @job
    def g_star(cv, cx, cy, R):
        return polygon(cv, star_points(cx, cy + R * 0.05, R * 0.62, R * 0.30, 5)) - R * 0.06

    @job
    def g_bulb(cv, cx, cy, R):
        glass = np.minimum(circle(cv, cx, cy - R * 0.18, R * 0.44), rr(cv.x, cv.y, cx, cy + R * 0.22, R * 0.22, R * 0.18, R * 0.05))
        cap = rr(cv.x, cv.y, cx, cy + R * 0.54, R * 0.20, R * 0.10, R * 0.05)
        return np.minimum(glass, cap)

    @job
    def g_hand(cv, cx, cy, R):
        palm = rr(cv.x, cv.y, cx + R * 0.08, cy + R * 0.28, R * 0.34, R * 0.30, R * 0.16)
        index = segment(cv, cx - R * 0.12, cy + R * 0.10, cx - R * 0.12, cy - R * 0.62, R * 0.12)
        thumb = segment(cv, cx - R * 0.22, cy + R * 0.32, cx - R * 0.44, cy + R * 0.06, R * 0.10)
        return np.minimum(np.minimum(palm, index), thumb)

    @job
    def g_target(cv, cx, cy, R):
        return np.minimum(ring(cv, cx, cy, R * 0.50, R * 0.08), circle(cv, cx, cy, R * 0.16))

    @job
    def g_crown(cv, cx, cy, R):
        pts = [(cx - R * 0.62, cy + R * 0.42), (cx - R * 0.62, cy - R * 0.30), (cx - R * 0.30, cy + R * 0.02), (cx, cy - R * 0.46),
               (cx + R * 0.30, cy + R * 0.02), (cx + R * 0.62, cy - R * 0.30), (cx + R * 0.62, cy + R * 0.42)]
        return polygon(cv, pts) - R * 0.05

    # mechanic glyphs (shown on coloured round badges in the level info card)
    @job
    def g_mech_spring(cv, cx, cy, R):
        d = None
        for i in range(4):
            y = cy - R * 0.36 + i * R * 0.24
            s = segment(cv, cx - R * 0.42, y + R * 0.08, cx + R * 0.42, y - R * 0.08, R * 0.07)
            d = s if d is None else np.minimum(d, s)
        plates = np.minimum(rr(cv.x, cv.y, cx, cy - R * 0.62, R * 0.52, R * 0.07, R * 0.04), rr(cv.x, cv.y, cx, cy + R * 0.62, R * 0.52, R * 0.07, R * 0.04))
        return np.minimum(d, plates)

    @job
    def g_mech_pendulum(cv, cx, cy, R):
        bar = rr(cv.x, cv.y, cx, cy - R * 0.62, R * 0.50, R * 0.07, R * 0.04)
        string = segment(cv, cx, cy - R * 0.60, cx + R * 0.30, cy + R * 0.20, R * 0.05)
        bob = circle(cv, cx + R * 0.36, cy + R * 0.36, R * 0.24)
        return np.minimum(np.minimum(bar, string), bob)

    @job
    def g_mech_seesaw(cv, cx, cy, R):
        pivot = polygon(cv, [(cx, cy - R * 0.02), (cx + R * 0.28, cy + R * 0.52), (cx - R * 0.28, cy + R * 0.52)]) - R * 0.04
        a = math.radians(-14)
        hx, hy = math.cos(a) * R * 0.70, math.sin(a) * R * 0.70
        plank = segment(cv, cx - hx, cy - R * 0.10 - hy, cx + hx, cy - R * 0.10 + hy, R * 0.07)
        return np.minimum(pivot, plank)

    @job
    def g_mech_gear(cv, cx, cy, R):
        ang = np.arctan2(cv.y - cy, cv.x - cx)
        rad = np.sqrt((cv.x - cx) ** 2 + (cv.y - cy) ** 2)
        teeth = R * (0.56 + 0.14 * np.clip(np.cos(ang * 10) * 2.6, -1, 1))
        return np.maximum(rad - teeth, -(rad - R * 0.20))

    @job
    def g_mech_conveyor(cv, cx, cy, R):
        belt = ring(cv, 0, 0, 0, 0)  # placeholder replaced below
        outer = rr(cv.x, cv.y, cx, cy + R * 0.20, R * 0.70, R * 0.24, R * 0.24)
        belt = np.abs(outer) - R * 0.06
        wheels = np.minimum(circle(cv, cx - R * 0.46, cy + R * 0.20, R * 0.10), circle(cv, cx + R * 0.46, cy + R * 0.20, R * 0.10))
        arrow = np.minimum(segment(cv, cx - R * 0.40, cy - R * 0.42, cx + R * 0.36, cy - R * 0.42, R * 0.06),
                           np.minimum(segment(cv, cx + R * 0.40, cy - R * 0.42, cx + R * 0.18, cy - R * 0.60, R * 0.06),
                                      segment(cv, cx + R * 0.40, cy - R * 0.42, cx + R * 0.18, cy - R * 0.24, R * 0.06)))
        return np.minimum(np.minimum(belt, wheels), arrow)

    @job
    def g_mech_mover(cv, cx, cy, R):
        block = rr(cv.x, cv.y, cx, cy + R * 0.18, R * 0.30, R * 0.24, R * 0.06)
        t = R * 0.06
        left = np.minimum(segment(cv, cx - R * 0.42, cy + R * 0.18, cx - R * 0.70, cy + R * 0.18, t),
                          np.minimum(segment(cv, cx - R * 0.72, cy + R * 0.18, cx - R * 0.56, cy + R * 0.02, t), segment(cv, cx - R * 0.72, cy + R * 0.18, cx - R * 0.56, cy + R * 0.34, t)))
        right = np.minimum(segment(cv, cx + R * 0.42, cy + R * 0.18, cx + R * 0.70, cy + R * 0.18, t),
                           np.minimum(segment(cv, cx + R * 0.72, cy + R * 0.18, cx + R * 0.56, cy + R * 0.02, t), segment(cv, cx + R * 0.72, cy + R * 0.18, cx + R * 0.56, cy + R * 0.34, t)))
        rail = rr(cv.x, cv.y, cx, cy - R * 0.40, R * 0.70, R * 0.05, R * 0.04)
        return np.minimum(np.minimum(block, rail), np.minimum(left, right))

    @job
    def g_mech_plate(cv, cx, cy, R):
        base = rr(cv.x, cv.y, cx, cy + R * 0.44, R * 0.68, R * 0.12, R * 0.05)
        button = rr(cv.x, cv.y, cx, cy + R * 0.20, R * 0.40, R * 0.10, R * 0.06)
        arrow = np.minimum(segment(cv, cx, cy - R * 0.66, cx, cy - R * 0.12, R * 0.07),
                           np.minimum(segment(cv, cx, cy - R * 0.08, cx - R * 0.20, cy - R * 0.28, R * 0.07), segment(cv, cx, cy - R * 0.08, cx + R * 0.20, cy - R * 0.28, R * 0.07)))
        return np.minimum(np.minimum(base, button), arrow)

    @job
    def g_mech_magnet(cv, cx, cy, R):
        outer = circle(cv, cx, cy - R * 0.08, R * 0.56)
        horse = np.maximum(np.maximum(outer, -(outer + R * 0.24)), cv.y - (cy + R * 0.20))
        legs = np.minimum(rr(cv.x, cv.y, cx - R * 0.44, cy + R * 0.38, R * 0.12, R * 0.22, R * 0.02), rr(cv.x, cv.y, cx + R * 0.44, cy + R * 0.38, R * 0.12, R * 0.22, R * 0.02))
        return np.minimum(horse, legs)

    @job
    def g_mech_popcrate(cv, cx, cy, R):
        crate = np.maximum(rr(cv.x, cv.y, cx, cy + R * 0.16, R * 0.46, R * 0.46, R * 0.08), -rr(cv.x, cv.y, cx, cy + R * 0.16, R * 0.30, R * 0.30, R * 0.04))
        cross = np.minimum(segment(cv, cx - R * 0.30, cy - R * 0.14, cx + R * 0.30, cy + R * 0.46, R * 0.06), segment(cv, cx + R * 0.30, cy - R * 0.14, cx - R * 0.30, cy + R * 0.46, R * 0.06))
        burst = None
        for i in range(5):
            a = math.radians(-90 + (i - 2) * 32)
            s = segment(cv, cx + math.cos(a) * R * 0.50, cy - R * 0.06 + math.sin(a) * R * 0.50, cx + math.cos(a) * R * 0.74, cy - R * 0.06 + math.sin(a) * R * 0.74, R * 0.05)
            burst = s if burst is None else np.minimum(burst, s)
        return np.minimum(np.minimum(crate, cross), burst)

    @job
    def g_mech_gravity(cv, cx, cy, R):
        arrow = np.minimum(segment(cv, cx, cy + R * 0.52, cx, cy - R * 0.40, R * 0.08),
                           np.minimum(segment(cv, cx, cy - R * 0.46, cx - R * 0.26, cy - R * 0.18, R * 0.08), segment(cv, cx, cy - R * 0.46, cx + R * 0.26, cy - R * 0.18, R * 0.08)))
        ang = angle_mask_deg(cv, cx, cy)
        arcs = np.maximum(ring(cv, cx, cy, R * 0.66, R * 0.05), -(np.abs(np.abs(ang) - 90) - 50))
        return np.minimum(arrow, arcs)

    @job
    def g_mech_rope(cv, cx, cy, R):
        d = None
        for i in range(6):
            t0, t1 = i / 6.0, (i + 1) / 6.0
            x0, x1 = cx - R * 0.64 + t0 * R * 1.28, cx - R * 0.64 + t1 * R * 1.28
            y0 = cy - R * 0.48 + t0 * R * 0.96 + math.sin(t0 * math.pi * 3) * R * 0.14
            y1 = cy - R * 0.48 + t1 * R * 0.96 + math.sin(t1 * math.pi * 3) * R * 0.14
            s = segment(cv, x0, y0, x1, y1, R * 0.09)
            d = s if d is None else np.minimum(d, s)
        return d

    @job
    def g_mech_weight(cv, cx, cy, R):
        body = polygon(cv, [(cx - R * 0.40, cy - R * 0.06), (cx + R * 0.40, cy - R * 0.06), (cx + R * 0.56, cy + R * 0.58), (cx - R * 0.56, cy + R * 0.58)]) - R * 0.05
        handle = ring(cv, cx, cy - R * 0.30, R * 0.24, R * 0.07)
        handle = np.maximum(handle, cv.y - (cy - R * 0.12))
        return np.minimum(body, handle)

    @job
    def g_mech_bridge(cv, cx, cy, R):
        deck = rr(cv.x, cv.y, cx, cy + R * 0.10, R * 0.72, R * 0.07, R * 0.04)
        arch = np.maximum(ring(cv, cx, cy + R * 0.62, R * 0.62, R * 0.06), cv.y - (cy + R * 0.40))
        posts = None
        for x in (-0.36, 0.0, 0.36):
            p = rr(cv.x, cv.y, cx + R * x, cy + R * 0.30, R * 0.04, R * 0.20, R * 0.02)
            posts = p if posts is None else np.minimum(posts, p)
        return np.minimum(np.minimum(deck, arch), posts)

    @job
    def g_mech_ramp(cv, cx, cy, R):
        return polygon(cv, [(cx - R * 0.66, cy + R * 0.46), (cx + R * 0.66, cy + R * 0.46), (cx + R * 0.66, cy - R * 0.36)]) - R * 0.05

    @job
    def g_mech_domino(cv, cx, cy, R):
        out = None
        for i, ang in enumerate([-28, -12, 0]):
            a = math.radians(ang)
            ox = cx + (i - 1) * R * 0.42
            pts = []
            for (px, py) in [(-0.13, -0.50), (0.13, -0.50), (0.13, 0.50), (-0.13, 0.50)]:
                x, y = px * R, py * R
                pts.append((ox + x * math.cos(a) - y * math.sin(a), cy + R * 0.08 + x * math.sin(a) + y * math.cos(a)))
            d = polygon(cv, pts) - R * 0.03
            out = d if out is None else np.minimum(out, d)
        return out

    @job
    def g_mech_glass(cv, cx, cy, R):
        pane = rr(cv.x, cv.y, cx, cy, R * 0.44, R * 0.62, R * 0.06)
        crack = np.minimum(segment(cv, cx - R * 0.10, cy - R * 0.62, cx + R * 0.06, cy - R * 0.10, R * 0.04),
                           np.minimum(segment(cv, cx + R * 0.06, cy - R * 0.10, cx - R * 0.14, cy + R * 0.22, R * 0.04), segment(cv, cx + R * 0.06, cy - R * 0.10, cx + R * 0.44, cy + R * 0.08, R * 0.04)))
        return np.maximum(pane, -crack)

    return jobs


def backgrounds():
    # soft white fades, tinted in the UI
    h = 256
    cv = Canvas(4, h)
    t = np.clip(1 - (cv.y / h), 0, 1)
    cv.over((1, 1, 1, 1), t ** 1.6)
    save(cv.image(), 'bg_fade_top')
    cv = Canvas(4, h)
    t = np.clip(cv.y / h, 0, 1)
    cv.over((1, 1, 1, 1), t ** 1.6)
    save(cv.image(), 'bg_fade_bottom')
    n = 256
    cv = Canvas(n, n)
    r = np.sqrt((cv.x - n / 2) ** 2 + (cv.y - n / 2) ** 2) / (n * 0.72)
    cv.over((1, 1, 1, 1), np.clip((r - 0.35) / 0.65, 0, 1) ** 1.8)
    save(cv.image(), 'bg_vignette')


def rays(name='fx_rays', n=512, count=14):
    cv = Canvas(n, n)
    c = n / 2.0
    ang = np.arctan2(cv.y - c, cv.x - c)
    rad = np.sqrt((cv.x - c) ** 2 + (cv.y - c) ** 2) / c
    beam = np.clip((np.cos(ang * count) - 0.25) * 2.2, 0, 1)
    fade = np.clip(1 - rad, 0, 1) ** 1.3 * np.clip(rad * 6, 0, 1)
    cv.over((1, 1, 1, 1), beam * fade)
    cv.over((1, 1, 1, 0.55), np.clip(1 - rad * 2.6, 0, 1) ** 2)
    save(cv.image(), name)


def ring_fx(name='fx_ring', n=128):
    cv = Canvas(n, n)
    c = n / 2.0
    d = ring(cv, c, c, n * 0.40, n * 0.045)
    cv.over((1, 1, 1, 1), fill(d))
    save(cv.image(), name)


def hero_titles(font_path):
    k = art.S
    specs = [
        ('title_perfect', 'PERFECT!', (255, 252, 190), (255, 168, 26)),
        ('title_great', 'GREAT!', (255, 252, 190), (255, 168, 26)),
        ('title_smashed', 'SMASHED!', (255, 252, 190), (255, 168, 26)),
        ('title_so_close', 'SO CLOSE!', (214, 246, 255), (86, 176, 255)),
        ('title_oops', 'OOPS!', (255, 226, 214), (255, 112, 92)),
        ('title_not_quite', 'NOT QUITE!', (214, 246, 255), (86, 176, 255)),
        ('title_run_over', 'RUN OVER', (214, 246, 255), (86, 176, 255)),
    ]
    size = 150
    for name, text, top, bottom in specs:
        font = ImageFont.truetype(font_path, int(size * k))
        bbox = font.getbbox(text)
        W = int(bbox[2] - bbox[0] + 80 * k)
        H = int(size * k * 1.45)
        img = text_effect(W, H, text, font, W / 2, H / 2 - 6 * k, top, bottom, int(14 * k), int(13 * k))
        save(img, name)


def main():
    out, font = sys.argv[1], sys.argv[2]
    art.S = float(sys.argv[3]) if len(sys.argv) > 3 else 2.0
    only = sys.argv[4] if len(sys.argv) > 4 else ''
    art.OUT = out
    art.FONT = font
    slice_path = os.path.join(out, 'slice.json')
    if os.path.exists(slice_path):
        old = json.load(open(slice_path))
        art.SLICES.update(old.get('slices', {}))
        art.BODIES.update(old.get('bodies', {}))
    size = 96
    for name, fn in glyph_jobs().items():
        if only and only not in name:
            continue
        n = int(size * art.S)
        cv = Canvas(n, n)
        glyph_out(name, cv, d=fn(cv, n / 2.0, n / 2.0, n * 0.40))
    others = [('bg_', backgrounds), ('fx_rays', rays), ('fx_ring', ring_fx), ('title_', lambda: hero_titles(font))]
    for key, fn in others:
        if only and only not in key:
            continue
        fn()
    with open(slice_path, 'w') as f:
        json.dump({'scale': art.S, 'slices': art.SLICES, 'bodies': art.BODIES}, f, indent=1)
    print('sprites:', len([n for n in os.listdir(out) if n.endswith('.png')]))


if __name__ == '__main__':
    main()
