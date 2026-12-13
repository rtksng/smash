"""Small signed-distance-field toolkit for rendering Domino Smash UI art (original, procedural).

Everything is rendered supersampled (SS x) and downsampled for clean antialiased edges. Distances are in
final-image pixels; negative inside a shape. Colours are (r, g, b, a) floats in 0..1, composited premultiplied.
"""
import numpy as np
from PIL import Image, ImageFilter

SS = 4


def hex_rgba(h, a=1.0):
    h = h.lstrip('#')
    return (int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0, a)


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        ys, xs = np.mgrid[0:h * SS, 0:w * SS].astype(np.float32)
        self.x = (xs + 0.5) / SS
        self.y = (ys + 0.5) / SS
        self.rgb = np.zeros((h * SS, w * SS, 3), np.float32)  # premultiplied
        self.a = np.zeros((h * SS, w * SS), np.float32)

    def over(self, color, alpha):
        """Composite a colour layer (HxWx3 array or tuple) with coverage alpha (HxW) on top."""
        if isinstance(color, tuple):
            c = np.array(color[:3], np.float32)[None, None, :]
            alpha = alpha * color[3]
        else:
            c = color
        self.rgb = c * alpha[..., None] + self.rgb * (1 - alpha[..., None])
        self.a = alpha + self.a * (1 - alpha)

    def image(self):
        a = np.clip(self.a, 0, 1)
        rgb = np.where(a[..., None] > 1e-6, self.rgb / np.maximum(a[..., None], 1e-6), 0)
        arr = np.dstack([np.clip(rgb, 0, 1), a])
        img = Image.fromarray((arr * 255 + 0.5).astype(np.uint8), 'RGBA')
        return img.resize((self.w, self.h), Image.LANCZOS)


def fill(d, soft=0.0):
    """Coverage from a distance field: 1 inside, 0 outside, antialiased over one supersample."""
    width = 1.0 / SS + soft
    return np.clip(0.5 - d / width, 0, 1)


def round_rect(cv, cx, cy, hw, hh, r):
    qx = np.abs(cv.x - cx) - (hw - r)
    qy = np.abs(cv.y - cy) - (hh - r)
    ox = np.maximum(qx, 0)
    oy = np.maximum(qy, 0)
    return np.sqrt(ox * ox + oy * oy) + np.minimum(np.maximum(qx, qy), 0) - r


def circle(cv, cx, cy, r):
    return np.sqrt((cv.x - cx) ** 2 + (cv.y - cy) ** 2) - r


def segment(cv, ax, ay, bx, by, r):
    px, py = cv.x - ax, cv.y - ay
    dx, dy = bx - ax, by - ay
    t = np.clip((px * dx + py * dy) / max(dx * dx + dy * dy, 1e-6), 0, 1)
    return np.sqrt((px - dx * t) ** 2 + (py - dy * t) ** 2) - r


def polygon(cv, pts):
    """Exact signed distance to a closed polygon (list of (x, y))."""
    pts = np.asarray(pts, np.float32)
    d = np.full(cv.x.shape, 1e9, np.float32)
    s = np.ones(cv.x.shape, np.float32)
    n = len(pts)
    for i in range(n):
        ax, ay = pts[i - 1]
        bx, by = pts[i]
        ex, ey = bx - ax, by - ay
        wx, wy = cv.x - ax, cv.y - ay
        t = np.clip((wx * ex + wy * ey) / max(ex * ex + ey * ey, 1e-6), 0, 1)
        bxv, byv = wx - ex * t, wy - ey * t
        d = np.minimum(d, bxv * bxv + byv * byv)
        c1 = cv.y >= ay
        c2 = cv.y < by
        c3 = ex * wy > ey * wx
        flip = (c1 & c2 & c3) | (~c1 & ~c2 & ~c3)
        s = np.where(flip, -s, s)
    return s * np.sqrt(d)


def star_points(cx, cy, outer, inner, points=5, rot=-90.0):
    pts = []
    for i in range(points * 2):
        ang = np.radians(rot + i * 180.0 / points)
        r = outer if i % 2 == 0 else inner
        pts.append((cx + np.cos(ang) * r, cy + np.sin(ang) * r))
    return pts


def union(*ds):
    out = ds[0]
    for d in ds[1:]:
        out = np.minimum(out, d)
    return out


def subtract(d, cut):
    return np.maximum(d, -cut)


def round_edges(d, r):
    return d - r


def vgrad(cv, y0, y1, top, bottom):
    t = np.clip((cv.y - y0) / max(y1 - y0, 1e-6), 0, 1)[..., None]
    a = np.array(top[:3], np.float32)[None, None, :]
    b = np.array(bottom[:3], np.float32)[None, None, :]
    return a + (b - a) * t


def blur_alpha(cv, alpha, radius):
    img = Image.fromarray((np.clip(alpha, 0, 1) * 255).astype(np.uint8), 'L')
    img = img.filter(ImageFilter.GaussianBlur(radius * SS))
    return np.asarray(img, np.float32) / 255.0


def shifted(cv, fn, dx=0.0, dy=0.0):
    """Evaluate a distance function with the canvas shifted (fn takes (x, y) arrays)."""
    return fn(cv.x - dx, cv.y - dy)


def lighten(c, k):
    return tuple(min(1.0, v + (1 - v) * k) for v in c[:3]) + (c[3],)


def darken(c, k):
    return tuple(v * (1 - k) for v in c[:3]) + (c[3],)
