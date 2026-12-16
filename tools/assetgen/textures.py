"""Procedural tileable PBR-ish textures (albedo + normal) written as PNG. Albedo is kept mid-tone: the
vertex colour of the mesh tints it, so one texture serves many colours."""
import os, sys
import numpy as np
from PIL import Image

N = 512
OUT = sys.argv[1] if len(sys.argv) > 1 else '../../client/assets/textures'

def rng(seed): return np.random.default_rng(seed)

def pnoise(freq, seed, size=N, fy=None):
    """Periodic smooth value noise, freq cells across (fy cells down if different)."""
    fy = fy or freq
    g = rng(seed).random((fy, freq)).astype(np.float32)
    xs = np.arange(size, dtype=np.float32) / size
    x = xs * freq; y = xs * fy
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int)
    fx = x - x0; fyy = y - y0
    ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10); uy = fyy * fyy * fyy * (fyy * (fyy * 6 - 15) + 10)
    x1 = (x0 + 1) % freq; y1 = (y0 + 1) % fy; x0 %= freq; y0 %= fy
    a = g[y0][:, x0]; b = g[y0][:, x1]; c = g[y1][:, x0]; d = g[y1][:, x1]
    ux = ux[None, :]; uy = uy[:, None]
    return (a * (1 - ux) + b * ux) * (1 - uy) + (c * (1 - ux) + d * ux) * uy

def fbm(freq, seed, octaves=5, pers=0.5, size=N, stretch=1):
    t = np.zeros((size, size), np.float32); amp = 1.0; tot = 0
    for o in range(octaves):
        f = freq * (2 ** o)
        t += amp * pnoise(f, seed + o * 17, size, max(1, int(f * stretch))); tot += amp; amp *= pers
    return t / tot

def norm01(a): a = a - a.min(); return a / (a.max() + 1e-6)

def voronoi(cells, seed, size=N):
    r = rng(seed); pts = r.random((cells, cells, 2)).astype(np.float32)
    ys, xs = np.mgrid[0:size, 0:size].astype(np.float32) / size * cells
    cx = np.floor(xs).astype(int); cy = np.floor(ys).astype(int)
    f1 = np.full((size, size), 9, np.float32); f2 = f1.copy(); cid = np.zeros((size, size), np.float32)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            nx = cx + dx; ny = cy + dy
            p = pts[ny % cells, nx % cells]
            d = np.hypot(nx + p[..., 0] - xs, ny + p[..., 1] - ys)
            closer = d < f1
            f2 = np.where(closer, f1, np.minimum(f2, d)); cid = np.where(closer, (nx % cells) * 7.13 + (ny % cells) * 3.77, cid); f1 = np.where(closer, d, f1)
    return f1 / (1.0), f2, (np.sin(cid * 12.9898) * 43758.5453) % 1.0

def to_normal(h, strength=3.0):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength * N / 64; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength * N / 64
    n = np.stack([-dx, -dy, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5

def save(name, alb, h, strength=3.0):
    os.makedirs(OUT, exist_ok=True)
    if alb.ndim == 2: alb = np.stack([alb] * 3, -1)
    Image.fromarray((np.clip(alb, 0, 1) * 255).astype(np.uint8), 'RGB').save(f'{OUT}/{name}.png')
    Image.fromarray((np.clip(to_normal(h, strength), 0, 1) * 255).astype(np.uint8), 'RGB').save(f'{OUT}/{name}_n.png')

def tint(g, c): return np.stack([g * c[0], g * c[1], g * c[2]], -1)

# ---------------- materials ----------------
def stone():
    f1, f2, cid = voronoi(7, 1); edge = np.clip((f2 - f1) * 5, 0, 1)
    h = edge * 0.55 + fbm(6, 2) * 0.3 + fbm(40, 3, 3) * 0.15
    g = (0.55 + (cid - 0.5) * 0.28 + (fbm(10, 4) - 0.5) * 0.35) * (0.45 + 0.55 * edge)
    g += (fbm(80, 5, 2) - 0.5) * 0.12
    save('stone', tint(g * 1.15, (1.0, 0.99, 1.0)), h, 4.0)

def ashlar():
    rows, cols = 8, 4; ys, xs = np.mgrid[0:N, 0:N].astype(np.float32) / N
    ry = ys * rows; row = np.floor(ry).astype(int); xo = xs * cols + (row % 2) * 0.5
    bx = xo - np.floor(xo); by = ry - row; cid = (np.floor(xo).astype(int) % cols) + row * 5
    r = (np.sin(cid * 12.9898) * 43758.5453) % 1.0
    mortar = np.clip(np.minimum(np.minimum(bx, 1 - bx) * cols * 7, np.minimum(by, 1 - by) * 12), 0, 1)
    mortar = np.minimum(mortar * 1.4, 1)
    h = mortar * 0.6 + fbm(8, 6) * 0.25 + fbm(50, 7, 3) * 0.15 + (r - 0.5) * 0.1
    g = (0.58 + (r - 0.5) * 0.35 + (fbm(12, 8) - 0.5) * 0.3) * (0.35 + 0.65 * mortar) + (fbm(90, 9, 2) - 0.5) * 0.1
    save('ashlar', tint(g * 1.1, (1, 0.99, 0.98)), h, 4.5)

def plaster():
    h = fbm(5, 11) * 0.5 + fbm(30, 12, 4) * 0.5
    streak = pnoise(24, 13, N, 3); streak = np.repeat(streak, 1, 0)
    c = voronoi(5, 14); crack = np.clip((c[1] - c[0]) * 14, 0, 1)
    g = 0.78 + (fbm(4, 15) - 0.5) * 0.35 - (1 - streak) * 0.18 + (h - 0.5) * 0.2
    g = g * (0.72 + 0.28 * crack)
    save('plaster', tint(g, (1, 0.98, 0.95)), h * 0.5 + crack * 0.5, 2.0)

def planks():
    ys, xs = np.mgrid[0:N, 0:N].astype(np.float32) / N
    nb = 6; b = np.floor(xs * nb).astype(int); bx = xs * nb - b
    gap = np.clip(np.minimum(bx, 1 - bx) * 14, 0, 1)
    r = (np.sin(b * 12.9898 + 3) * 43758.5453) % 1.0
    grain = fbm(3, 20 + 0, 5, 0.55, N, 1) * 0 + pnoise(6, 21, N, 1)  # placeholder shape
    gr = np.zeros((N, N), np.float32); amp = 1
    for o in range(5):
        gr += amp * pnoise(2 ** (o + 2), 30 + o, N, 2 ** (o + 2) // 4 or 1) ; amp *= 0.55
    gr = norm01(gr)
    rings = 0.5 + 0.5 * np.sin((gr * 18 + r * 6) * 2)
    g = (0.55 + (r - 0.5) * 0.25 + rings * 0.18 + (fbm(30, 22, 3) - 0.5) * 0.12) * (0.3 + 0.7 * gap)
    h = gap * 0.7 + rings * 0.12 + gr * 0.1
    save('planks', tint(g * 1.2, (1.0, 0.95, 0.9)), h, 3.0)

def bark():
    n = fbm(10, 40, 5, 0.55, N, 1)
    ridge = np.zeros((N, N), np.float32); amp = 1
    for o in range(4):
        ridge += amp * np.abs(pnoise(4 * 2 ** o, 41 + o, N, max(1, 2 ** o)) - 0.5) * 2; amp *= 0.55
    ridge = norm01(ridge)
    h = ridge * 0.8 + fbm(30, 45, 3) * 0.2
    g = (0.35 + ridge * 0.55) * (0.75 + 0.25 * fbm(6, 46)) + (fbm(60, 47, 2) - 0.5) * 0.1
    save('bark', tint(g * 1.1, (1.0, 0.96, 0.92)), h, 4.5)

def shingles():
    rows = 10; cols = 6; ys, xs = np.mgrid[0:N, 0:N].astype(np.float32) / N
    ry = ys * rows; row = np.floor(ry).astype(int); xo = xs * cols + (row % 2) * 0.5
    col = np.floor(xo).astype(int); bx = xo - col; by = ry - row
    r = (np.sin((col % cols + row * 7) * 12.9898) * 43758.5453) % 1.0
    edge = np.clip(np.minimum(bx, 1 - bx) * 10, 0, 1)
    slope = by ** 1.3  # tile thickness ramps toward its lower edge
    shade = np.clip(1.0 - np.clip((1 - by) * 7, 0, 1) * 0.0, 0, 1)
    h = slope * 0.7 + edge * 0.25 + fbm(40, 50, 3) * 0.12
    g = (0.5 + (r - 0.5) * 0.35 + (fbm(12, 51) - 0.5) * 0.25) * (0.45 + 0.55 * edge) * (0.62 + 0.38 * by) + (fbm(90, 52, 2) - 0.5) * 0.08
    save('shingles', tint(g * 1.25, (1, 1, 1.02)), h, 4.0)

def thatch():
    gr = np.zeros((N, N), np.float32); amp = 1
    for o in range(5):
        gr += amp * pnoise(2 ** (o + 3), 60 + o, N, max(1, 2 ** (o + 3) // 24)); amp *= 0.6
    gr = norm01(gr)
    g = 0.35 + gr * 0.55 + (fbm(5, 66) - 0.5) * 0.2
    save('thatch', tint(g, (1.0, 0.95, 0.82)), gr, 3.5)

def cloth():
    ys, xs = np.mgrid[0:N, 0:N].astype(np.float32)
    k = 2 * np.pi * 96 / N
    weave = 0.5 + 0.25 * np.sin(xs * k) * np.sin(ys * k) + 0.12 * np.sin(xs * k * 0.5 + ys * k * 0.5)
    g = weave * (0.8 + 0.4 * fbm(6, 70)) * (0.9 + 0.2 * fbm(60, 71, 2))
    save('cloth', tint(g * 1.45, (1, 1, 1)), weave + fbm(8, 72) * 0.2, 2.2)

def leather():
    f1, f2, c = voronoi(60, 80); cell = np.clip((f2 - f1) * 4, 0, 1)
    h = cell * 0.6 + fbm(10, 81) * 0.3 + fbm(120, 82, 2) * 0.1
    g = (0.5 + (fbm(5, 83) - 0.5) * 0.4 + (c - 0.5) * 0.08) * (0.65 + 0.35 * cell)
    save('leather', tint(g * 1.25, (1, 1, 1)), h, 2.5)

def metal():
    sc = np.zeros((N, N), np.float32)
    for o in range(3):
        sc += pnoise(2 ** (o + 6), 90 + o, N, 2) * 0.5 ** o
    sc = norm01(sc)
    g = 0.55 + (sc - 0.5) * 0.25 + (fbm(5, 95) - 0.5) * 0.35 + (fbm(30, 96, 3) - 0.5) * 0.25
    pit = np.clip((fbm(40, 97, 3) - 0.62) * 6, 0, 1); g *= (1 - pit * 0.5)
    save('metal', tint(g * 1.3, (0.95, 0.98, 1.02)), sc * 0.3 + pit * -0.5 + 0.5, 2.5)

def skin():
    pores = voronoi(90, 100); g = 0.8 + (fbm(5, 101) - 0.5) * 0.18 + (fbm(50, 102, 3) - 0.5) * 0.08 - (1 - np.clip(pores[0] * 3, 0, 1)) * 0.03
    save('skin', tint(g, (1, 0.97, 0.95)), fbm(60, 103, 2) * 0.4 + (1 - pores[0]) * 0.4, 1.0)

def bone():
    c = voronoi(4, 110); crack = np.clip((c[1] - c[0]) * 18, 0, 1)
    g = (0.78 + (fbm(5, 111) - 0.5) * 0.3 + (fbm(40, 112, 3) - 0.5) * 0.12) * (0.55 + 0.45 * crack)
    save('bone', tint(g, (1, 0.97, 0.88)), crack * 0.5 + fbm(40, 113, 3) * 0.3, 2.5)

def fur():
    gr = np.zeros((N, N), np.float32); amp = 1
    for o in range(4):
        gr += amp * pnoise(2 ** (o + 5), 120 + o, N, 2 ** (o + 5) // 6); amp *= 0.6
    gr = norm01(gr)
    g = 0.35 + gr * 0.6 + (fbm(6, 125) - 0.5) * 0.3
    save('fur', tint(g * 1.1, (1, 1, 1)), gr, 2.2)

def hollowskin():  # grey desiccated flesh with dark veins
    c = voronoi(9, 130); vein = np.clip((c[1] - c[0]) * 8, 0, 1)
    g = (0.62 + (fbm(6, 131) - 0.5) * 0.4 + (fbm(40, 132, 3) - 0.5) * 0.15) * (0.6 + 0.4 * vein)
    save('hollowskin', tint(g, (1, 1, 1.02)), vein * 0.5 + fbm(30, 133, 3) * 0.4, 3.0)

def obsidian():
    c = voronoi(6, 140); vein = np.clip((c[1] - c[0]) * 10, 0, 1)
    g = 0.35 + (fbm(5, 141) - 0.5) * 0.3 - (1 - vein) * 0.25 + (fbm(30, 142, 3) - 0.5) * 0.1
    save('obsidian', tint(g, (1, 1, 1.05)), vein * 0.6 + fbm(20, 143, 3) * 0.3, 3.5)

# terrain layers
def g_ash():
    g = 0.5 + (fbm(8, 150) - 0.5) * 0.3 + (fbm(60, 151, 3) - 0.5) * 0.22 + (pnoise(180, 152) - 0.5) * 0.2
    save('g_ash', tint(g * 1.1, (1, 0.99, 0.98)), fbm(30, 153, 3) * 0.5 + pnoise(150, 154) * 0.3, 2.5)
def g_dirt():
    f1, f2, c = voronoi(40, 160); peb = np.clip((f2 - f1) * 3, 0, 1)
    g = (0.5 + (fbm(7, 161) - 0.5) * 0.35 + (c - 0.5) * 0.15) * (0.75 + 0.25 * peb) + (pnoise(160, 162) - 0.5) * 0.15
    save('g_dirt', tint(g * 1.15, (1, 0.97, 0.93)), fbm(25, 163, 3) * 0.4 + peb * 0.5, 3.0)
def g_rock():
    f1, f2, c = voronoi(5, 170); edge = np.clip((f2 - f1) * 4, 0, 1)
    h = edge * 0.5 + fbm(8, 171) * 0.35 + fbm(60, 172, 3) * 0.15
    g = (0.55 + (c - 0.5) * 0.2 + (fbm(9, 173) - 0.5) * 0.3) * (0.5 + 0.5 * edge) + (fbm(100, 174, 2) - 0.5) * 0.1
    save('g_rock', tint(g * 1.1, (1, 1, 1.02)), h, 4.5)
def g_mud():
    g = 0.38 + (fbm(6, 180) - 0.5) * 0.3 + (fbm(50, 181, 3) - 0.5) * 0.12
    wet = np.clip((fbm(4, 182) - 0.45) * 4, 0, 1); g = g * (1 - wet * 0.35)
    save('g_mud', tint(g * 1.1, (1, 0.97, 0.92)), fbm(12, 183) * 0.5 + fbm(60, 184, 3) * 0.2, 2.5)
def g_moss():
    g = 0.5 + (fbm(10, 190) - 0.5) * 0.35 + (fbm(70, 191, 3) - 0.5) * 0.25
    save('g_moss', tint(g * 1.15, (0.93, 1.0, 0.85)), fbm(40, 192, 3) * 0.6 + fbm(10, 193) * 0.2, 3.0)

# ------------- sprites (RGBA) -------------
def sprite(name, arr):
    Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8), 'RGBA').save(f'{OUT}/{name}.png')

def grass_blades():
    W, H = 256, 256; img = np.zeros((H, W, 4), np.float32); r = rng(200)
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
    for i in range(14):
        x0 = r.uniform(20, W - 20); lean = r.uniform(-0.5, 0.5); h = r.uniform(0.55, 0.98) * H; w0 = r.uniform(5, 9)
        t = (H - ys) / h
        cx = x0 + lean * h * t * t * 0.6
        wd = w0 * np.clip(1 - t, 0, 1) ** 0.8
        m = (t >= 0) & (t <= 1) & (np.abs(xs - cx) < wd)
        shade = 0.45 + 0.55 * t + r.uniform(-0.1, 0.1)
        for c, v in enumerate((0.8 * shade, 0.9 * shade, 0.6 * shade)): img[..., c] = np.where(m, v, img[..., c])
        img[..., 3] = np.where(m, 1, img[..., 3])
    sprite('grass_blades', img)

def flame():
    W = 128; ys, xs = np.mgrid[0:W, 0:W].astype(np.float32) / W; xs = xs - 0.5
    n = fbm(4, 210, 4, 0.5, W)
    shape = np.clip(1 - (np.abs(xs) / (0.36 * (1 - ys * 0.95) + 0.02)), 0, 1) * np.clip(1 - ys * 1.05 + n * 0.3, 0, 1) * np.clip(ys * 6, 0, 1) * 0
    y = 1 - ys  # flame base at bottom
    width = 0.34 * np.sin(np.clip(y, 0, 1) * np.pi * 0.85 + 0.2) * (1 - y * 0.75) + 0.02
    a = np.clip(1 - np.abs(xs + (n - 0.5) * 0.25 * y) / width, 0, 1) * np.clip(1 - y * 0.95 + (n - 0.5) * 0.4, 0, 1)
    a = a ** 1.4
    img = np.zeros((W, W, 4), np.float32); img[..., 0] = 1; img[..., 1] = 0.45 + 0.5 * a ** 2; img[..., 2] = 0.1 + 0.55 * a ** 4; img[..., 3] = a
    sprite('flame', img)

def soft_puff():
    W = 128; ys, xs = np.mgrid[0:W, 0:W].astype(np.float32) / W - 0.5
    d = np.hypot(xs, ys) * 2; n = fbm(5, 220, 4, 0.55, W)
    a = np.clip(1 - d, 0, 1) ** 1.6 * (0.6 + 0.8 * n)
    img = np.ones((W, W, 4), np.float32); img[..., 3] = np.clip(a, 0, 1); sprite('puff', img)

def water_n():
    h = fbm(6, 230) * 0.6 + fbm(24, 231, 4) * 0.4
    Image.fromarray((np.clip(to_normal(h, 2.2), 0, 1) * 255).astype(np.uint8), 'RGB').save(f'{OUT}/water_n.png')

def noise_tex():
    Image.fromarray((fbm(8, 240, 6) * 255).astype(np.uint8), 'L').save(f'{OUT}/noise.png')

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    for fn in (stone, ashlar, plaster, planks, bark, shingles, thatch, cloth, leather, metal, skin, bone, fur, hollowskin, obsidian, g_ash, g_dirt, g_rock, g_mud, g_moss, grass_blades, flame, soft_puff, water_n, noise_tex):
        fn(); print('ok', fn.__name__, flush=True)
