"""High-detail environment props: buildings, ruins, trees, rocks, furniture."""
import math, random
from glb import *
from gen_chars import part, limb, glow_node, H, IRON, DSTEEL, STEEL, DWOOD, WOOD, DLEATHER, LEATHER, BONE, RED

PLASTER, STONEC, DSTONE, SLATE, DSLATE, MOSS = H('b09a80'), H('9a9aa2'), H('66666e'), H('5a5a64'), H('42424c'), H('5d7a42')
TIMBER = H('5a4330')
EMBER, WARM = H('ff8a2a'), H('ffb04a')

def node(name, build, t=(0, 0, 0), seed=1, grad=None, jitter=0.07):
    m = Mesh(seed, grad, jitter); build(m); return Node(name, m, t)

def noise_disp(amp, freq, seed=0, ground=False):
    def f(p):
        n = fbm3(p[0] * freq + seed, p[1] * freq, p[2] * freq + seed * 0.3, 3) - 0.5
        l = math.sqrt(p[0] ** 2 + p[1] ** 2 + p[2] ** 2) or 1.0
        return (p[0] + p[0] / l * n * amp, p[1] + p[1] / l * n * amp * 0.8, p[2] + p[2] / l * n * amp)
    return f

def post(m, x, z, h, w=0.2, color=TIMBER, y0=0.0):
    rbox(m, (x, y0 + h / 2, z), (w, h, w), color, 'planks', 0.02, uvscale=1.0)

def window(m, x, y, z, side_z=1, w=0.7, h=0.8, shutters=True, sill=True, glow_list=None, nx=0, ny=0):
    """Window on a Z-facing wall at (x,y,z); side_z=+1 front wall (+Z), -1 back."""
    rbox(m, (x, y, z), (w + 0.18, h + 0.18, 0.1), TIMBER, 'planks', 0.02)
    rbox(m, (x, y, z + side_z * 0.03), (w, h, 0.06), H('15131a'), 'plain', 0.01)
    rbox(m, (x, y, z + side_z * 0.06), (0.04, h, 0.04), TIMBER, 'planks', 0.008); rbox(m, (x, y, z + side_z * 0.06), (w, 0.04, 0.04), TIMBER, 'planks', 0.008)
    if sill: rbox(m, (x, y - h / 2 - 0.12, z + side_z * 0.1), (w + 0.3, 0.07, 0.22), DSTONE, 'stone', 0.015)
    if shutters:
        for sx in (-1, 1): rbox(m, (x + sx * (w / 2 + 0.2), y, z + side_z * 0.14), (w / 2 - 0.02, h + 0.06, 0.04), mul(TIMBER, 1.1), 'planks', 0.01, rot=(0, side_z * sx * 28, 0))

def glow_panes(name, panes, t):
    m = Mesh(6, jitter=0)
    for (x, y, w, h, col) in panes: rbox(m, (x, y, 0), (w, h, 0.02), col, 'glow', 0.004)
    return Node(name, m, t)

def house_roof(m, w, d, h, y0, color=SLATE, over=0.45, moss=True, seed=1, sag=True):
    gable(m, (0, y0, 0), w, d, h, color, 'shingles', over, 0.16)
    # exposed rafter tails
    for k in range(int(w / 0.7) + 1):
        x = -w / 2 + k * (w / max(1, int(w / 0.7)))
        for sg in (-1, 1): rbox(m, (x, y0 - 0.03, sg * (d / 2 + 0.2)), (0.1, 0.1, 0.5), TIMBER, 'planks', 0.015, rot=(sg * 12, 0, 0))
    r = random.Random(seed)
    if moss:
        for _ in range(7):
            sg = r.choice((-1, 1)); x = r.uniform(-w / 2 + 0.4, w / 2 - 0.4); t = r.uniform(0.15, 0.8)
            squad(m, (x, y0 + h * (1 - t) + 0.1, sg * d / 2 * t), (r.uniform(0.25, 0.5), 0.05, r.uniform(0.15, 0.3)), MOSS, 'moss', seg=(8, 5), rot=(sg * math.degrees(math.atan2(h, d / 2)), 0, 0))
        for _ in range(3):  # missing-shingle patches
            sg = r.choice((-1, 1)); x = r.uniform(-w / 2 + 0.5, w / 2 - 0.5); t = r.uniform(0.2, 0.7)
            rbox(m, (x, y0 + h * (1 - t) + 0.12, sg * d / 2 * t), (0.5, 0.03, 0.35), H('1a161a'), 'plain', 0.005, rot=(sg * math.degrees(math.atan2(h, d / 2)), 0, 0))

def chimney(m, x, y0, z, h=2.2, w=0.7):
    rbox(m, (x, y0 + h / 2, z), (w, h, w * 0.9), STONEC, 'ashlar', 0.03)
    rbox(m, (x, y0 + h + 0.08, z), (w + 0.2, 0.16, w * 0.9 + 0.2), DSTONE, 'stone', 0.03)
    for sx in (-1, 1): rbox(m, (x + sx * w * 0.32, y0 + h + 0.25, z), (0.1, 0.22, w * 0.8), DSTONE, 'stone', 0.02)

def prop_house(w=5.0, d=4.0, h=2.6, wall=PLASTER, roof=SLATE, name='house', chimney_on=True, seed=1, floors=1):
    root = Node(name)
    def walls(m):
        rbox(m, (0, 0.28, 0), (w + 0.25, 0.56, d + 0.25), STONEC, 'ashlar', 0.03)                          # stone plinth
        wh = h - 0.5; rbox(m, (0, 0.5 + wh / 2, 0), (w, wh, d), wall, 'plaster', 0.025)                       # plaster walls
        gable_wall(m, (0, h, 0), w, d, 1.5, wall, 'plaster')
        for sx in (-1, 1):                                                                                     # corner posts + beams
            for sz in (-1, 1): post(m, sx * w / 2, sz * d / 2, wh, 0.22, y0=0.5)
        for yy in (0.5 + wh, 0.5 + wh * 0.5 if floors > 1 else None):
            if yy is None: continue
            for sz in (-1, 1): rbox(m, (0, yy, sz * (d / 2 + 0.02)), (w + 0.3, 0.2, 0.16), TIMBER, 'planks', 0.02)
            for sx in (-1, 1): rbox(m, (sx * (w / 2 + 0.02), yy, 0), (0.16, 0.2, d + 0.3), TIMBER, 'planks', 0.02)
        for sz in (-1, 1):                                                                                     # diagonal braces
            for k in (-1, 1): rbox(m, (k * w * 0.3, 0.5 + wh * 0.5, sz * (d / 2 + 0.03)), (0.12, wh * 0.9, 0.08), TIMBER, 'planks', 0.015, rot=(0, 0, k * 40))
        post(m, 0, d / 2 + 0.03, wh, 0.16, y0=0.5)
        # door
        rbox(m, (0, 0.5 + 0.95, d / 2 + 0.06), (1.15, 1.95, 0.14), TIMBER, 'planks', 0.025)
        rbox(m, (0, 0.5 + 0.88, d / 2 + 0.1), (0.95, 1.75, 0.1), mul(WOOD, 0.9), 'planks', 0.02)
        for yy in (0.5 + 0.45, 0.5 + 1.4): rbox(m, (0, yy, d / 2 + 0.17), (0.92, 0.07, 0.03), IRON, 'metal', 0.008)
        squad(m, (0.36, 0.5 + 0.95, d / 2 + 0.2), (0.04, 0.04, 0.025), IRON, 'metal', seg=(8, 6))
        rbox(m, (0, 0.46, d / 2 + 0.5), (1.5, 0.12, 0.7), DSTONE, 'stone', 0.03); rbox(m, (0, 0.34, d / 2 + 0.85), (1.7, 0.14, 0.5), DSTONE, 'stone', 0.03)  # steps
        for sx in (-1, 1): window(m, sx * w * 0.3 + (sx * 0.2), 1.75, d / 2 + 0.03, 1, 0.55, 0.75)
        for sz in (-1, 1): rbox(m, (0, 0.5 + 0.2, sz * 0 + (0)), (0.01, 0.01, 0.01), wall, 'plain', 0.002) if False else None
        for sx in (-1, 1): window(m, sx * (w / 2 + 0.03), 1.7, 0, 1, 0.55, 0.7) if False else None
        # barrels/crate by the door
        lathe(m, (w * 0.32, 0.45, d / 2 + 0.7), [(0.28, -0.45), (0.34, -0.22), (0.36, 0.0), (0.34, 0.22), (0.28, 0.45)], WOOD, 'planks', 12)
        for yy in (-0.3, 0.0, 0.3): lathe(m, (w * 0.32, 0.45 + yy, d / 2 + 0.7), [(0.285 + 0.02 * (1 - abs(yy)) + 0.05 * (1 - abs(yy) * 2) * 0 , -0.015), (0.31 + (0.06 if yy == 0 else 0.03) , 0.0)], IRON, 'metal', 12) if False else None
        rbox(m, (-w * 0.33, 0.35, d / 2 + 0.55), (0.6, 0.6, 0.6), mul(WOOD, 0.9), 'planks', 0.02, rot=(0, 20, 0))
        # lantern bracket
        limb(m, [(0.85, 2.0, d / 2 + 0.1), (0.85, 2.0, d / 2 + 0.35), (0.85, 1.9, d / 2 + 0.5)], [0.012] * 3, IRON, 'metal', 5)
        rbox(m, (0.85, 1.72, d / 2 + 0.5), (0.2, 0.26, 0.2), IRON, 'metal', 0.01)
        if chimney_on: chimney(m, w / 3, h + 0.3, -0.3 if False else -d * 0.1, 2.0 + floors * 0.5)
    root.add(node('Walls', walls, seed=seed, grad=(0.0, 1.4, 0.55)))
    root.add(node('Roof', lambda m: house_roof(m, w, d, 1.5 + (0.0), h, SLATE if roof is None else roof, 0.45, True, seed), seed=seed + 1, grad=(h, h + 1.0, 0.8)))
    root.add(glow_panes('GlowWindow', [(-w * 0.3 - 0.2, 0.0, 0.5, 0.7, WARM), (w * 0.3 + 0.2, 0.0, 0.5, 0.7, WARM)], (0, 1.75, d / 2 + 0.09)))
    lm = Mesh(2, jitter=0); squad(lm, (0, 0, 0), (0.07, 0.1, 0.07), WARM, 'glow', seg=(8, 6)); root.add(Node('GlowLamp', lm, (0.85, 1.72, d / 2 + 0.5)))
    if chimney_on: root.add(Node('SmokeChimney', None, (w / 3, h + 0.3 + 2.0 + floors * 0.5 + 0.3, -d * 0.1)))
    return root

def prop_tavern():
    r = prop_house(8.0, 5.5, 3.4, H('a89078'), SLATE, 'tavern', True, 5, floors=2)
    def extra(m):
        limb(m, [(3.0, 2.9, 3.0), (3.0, 3.5, 3.0), (3.0, 3.5, 3.9), (3.0, 3.45, 4.4)], [0.04] * 4, IRON, 'metal', 6)                  # sign arm
        for sx in (-1, 1): limb(m, [(3.0 + sx * 0.4, 3.45, 4.0), (3.0 + sx * 0.4, 3.2, 4.0)], [0.008, 0.008], IRON, 'metal', 4)
        rbox(m, (3.0, 3.0, 4.0), (0.9, 0.6, 0.07), mul(WOOD, 0.9), 'planks', 0.02)
        lathe(m, (3.0, 3.0, 4.05), [(0.1, -0.12), (0.12, -0.1), (0.12, 0.12), (0.1, 0.13)], H('c9a25a'), 'metal', 10, rot=(90, 0, 0))     # mug emblem
        # porch with roof
        for sx in (-1, 1): post(m, sx * 1.9, 4.5, 2.4, 0.22)
        rbox(m, (0, 2.45, 4.1), (4.2, 0.22, 0.3), TIMBER, 'planks', 0.02)
        for sg in (-1, 1): rbox(m, (0, 2.4, 3.4), (4.4, 0.1, 0.12), TIMBER, 'planks', 0.015) if False else None
        rbox(m, (0, 2.8, 3.7), (4.6, 0.12, 1.9), mul(SLATE, 1.0), 'shingles', 0.03, rot=(-12, 0, 0))
        rbox(m, (0, 0.12, 4.05), (4.3, 0.24, 1.5), mul(WOOD, 0.9), 'planks', 0.02)
        for k, x in enumerate((-2.5, -3.1, 2.6)): lathe(m, (x, 0.42, 3.2 + 0.0 * k), [(0.26, -0.42), (0.33, -0.2), (0.35, 0), (0.33, 0.2), (0.26, 0.42)], mul(WOOD, 1.0 - 0.1 * k), 'planks', 12)  # barrels
        rbox(m, (-1.2, 0.45, 4.55), (1.5, 0.08, 0.5), mul(WOOD, 1.2), 'planks', 0.015); [post(m, -1.2 + sx * 0.6, 4.55, 0.4, 0.07) for sx in (-1, 1)]  # bench
    r.add(node('Extras', extra, seed=9))
    lm = Mesh(2, jitter=0); squad(lm, (0, 0, 0), (0.1, 0.13, 0.1), WARM, 'glow', seg=(8, 6)); r.add(Node('GlowLamp2', lm, (-0.85, 1.72, 2.85)))
    r.add(glow_panes('GlowWindow2', [(-2.6, 0, 0.6, 0.8, WARM), (2.6, 0, 0.6, 0.8, WARM), (-2.6, 2.7, 0.6, 0.6, WARM), (0, 2.7, 0.6, 0.6, WARM), (2.6, 2.7, 0.6, 0.6, WARM)], (0, 1.4, 2.82)))
    r.children = [c for c in r.children if c.name != 'GlowWindow']
    return r

def prop_smithy():
    root = Node('smithy')
    def frame(m):
        rbox(m, (0, 0.1, 0), (5.2, 0.2, 4.4), DSTONE, 'stone', 0.03)                                    # slab floor
        for sx in (-2.3, 2.3):
            for sz in (-1.9, 1.9): post(m, sx, sz, 3.0, 0.26)
        rbox(m, (0, 1.7, -1.95), (4.9, 3.0, 0.16), mul(TIMBER, 1.1), 'planks', 0.02)                    # back wall
        for sx in (-2.4, 2.4): rbox(m, (sx, 1.7, 0), (0.16, 3.0, 3.9), mul(TIMBER, 1.1), 'planks', 0.02)  # side walls
        rbox(m, (0, 3.05, 1.9), (5.0, 0.22, 0.26), TIMBER, 'planks', 0.02)
        # forge hearth + chimney hood
        rbox(m, (-1.4, 0.6, -1.2), (1.6, 0.9, 1.3), STONEC, 'ashlar', 0.04); rbox(m, (-1.4, 1.1, -1.15), (1.3, 0.25, 1.1), H('1a1618'), 'plain', 0.02)
        lathe(m, (-1.4, 0, -1.45), [(0.55, 1.5), (0.4, 2.1), (0.3, 3.2), (0.32, 3.6)], DSTONE, 'ashlar', 4, phase=math.pi / 4)
        squad(m, (-2.0, 0.85, -0.55), (0.25, 0.18, 0.4), H('3a2a22'), 'leather', seg=(10, 7))              # bellows
        # anvil on stump
        lathe(m, (1.2, 0, 0.3), [(0.35, 0.0), (0.4, 0.2), (0.36, 0.65), (0.3, 0.7)], WOOD, 'bark', 10)
        rbox(m, (1.2, 0.8, 0.3), (0.28, 0.2, 0.7), H('5a5e68'), 'metal', 0.02, round_edges=True); rbox(m, (1.2, 0.68, 0.3), (0.2, 0.12, 0.28), H('4a4e58'), 'metal', 0.02)
        limb(m, [(1.2, 0.82, 0.62), (1.2, 0.85, 0.85)], [0.07, 0.03], H('5a5e68'), 'metal', 7)             # horn
        # quench trough + rack
        rbox(m, (1.6, 0.4, -1.4), (1.3, 0.55, 0.6), WOOD, 'planks', 0.03); rbox(m, (1.6, 0.58, -1.4), (1.15, 0.04, 0.45), H('1a2428'), 'plain', 0.01)
        for k in range(4): limb(m, [(-0.2 + k * 0.28, 1.0, -1.86), (-0.2 + k * 0.28, 2.1, -1.86)], [0.02, 0.02], IRON, 'metal', 5); rbox(m, (-0.2 + k * 0.28, 1.15, -1.84), (0.1, 0.05, 0.03), IRON, 'metal', 0.005)
        for k in range(3): rbox(m, (0.1 + k * 0.5, 2.3, -1.84), (0.06, 0.5, 0.03), mul(STEEL, 0.8), 'metal', 0.005, rot=(0, 0, 4 * (k - 1)))  # blades on wall
        for sx in (-1, 1): rbox(m, (sx * 1.1, 0.35, 1.2), (0.5, 0.5, 0.5), mul(WOOD, 0.9), 'planks', 0.02, rot=(0, sx * 15, 0))  # crates
    root.add(node('Frame', frame, seed=3, grad=(0, 1.2, 0.6)))
    root.add(node('Roof', lambda m: (rbox(m, (0, 3.5, 0), (5.8, 0.18, 5.4), SLATE, 'shingles', 0.03, rot=(-10, 0, 0)),), seed=4))
    def coals(m): rbox(m, (0, 0, 0), (1.0, 0.1, 0.8), H('ff6a1a'), 'glow', 0.04)
    root.add(node('GlowForge', coals, (-1.4, 1.18, -1.15), jitter=0.1))
    root.add(Node('SmokeChimney', None, (-1.4, 3.8, -1.45)))
    return root

def prop_chapel():
    root = Node('chapel')
    def walls(m):
        rbox(m, (0, 0.35, 0), (6.5, 0.7, 11.5), DSTONE, 'ashlar', 0.04)                                  # plinth
        for sx in (-1, 1): rbox(m, (sx * 2.95, 2.5, 0), (0.55, 4.6, 10.8), STONEC, 'ashlar', 0.04)      # side walls
        rbox(m, (0, 2.5, -5.2), (6.0, 4.6, 0.55), STONEC, 'ashlar', 0.04)                                 # back wall
        for sx in (-1, 1): rbox(m, (sx * 1.9, 2.5, 5.2), (2.3, 4.6, 0.55), STONEC, 'ashlar', 0.04)       # front wall pieces
        rbox(m, (0, 4.0, 5.2), (1.6, 1.6, 0.55), STONEC, 'ashlar', 0.04)                                  # above door
        for sx in (-1, 1):                                                                                  # door arch
            rbox(m, (sx * 0.95, 1.3, 5.3), (0.3, 2.6, 0.4), DSTONE, 'stone', 0.04)
        rbox(m, (0, 2.8, 5.3), (2.2, 0.3, 0.4), DSTONE, 'stone', 0.04); rbox(m, (0, 3.0, 5.3), (1.7, 0.3, 0.4), DSTONE, 'stone', 0.04)
        for sx in (-0.45, 0.45): rbox(m, (sx, 1.4, 5.18), (0.88, 2.7, 0.14), DWOOD, 'planks', 0.025, rot=(0, sx * -30, 0))
        for k in range(4):                                                                                  # buttresses
            z = -4 + k * 2.7
            for sx in (-1, 1): rbox(m, (sx * 3.35, 1.7, z), (0.7, 3.6, 0.7), STONEC, 'ashlar', 0.04, taper=0.65, taper_z=0.5)
        for z in (-3.2, 0.0, 3.0):                                                                          # lancet windows
            for sx in (-1, 1):
                x = sx * 3.0
                rbox(m, (x, 2.9, z), (0.62, 1.8, 0.9), H('12111a'), 'plain', 0.02)
                for sg in (-1, 1): rbox(m, (x, 4.0, z + sg * 0.17), (0.62, 0.12, 0.62), DSTONE, 'stone', 0.02, rot=(sg * 35, 0, 0))
                rbox(m, (x, 2.9, z), (0.66, 0.08, 1.0), DSTONE, 'stone', 0.02)
    root.add(node('Walls', walls, seed=31, grad=(0, 3.0, 0.55)))
    def roof(m):
        rbox(m, (0, 5.6, 0), (7.0, 0.1, 1.0), TIMBER, 'planks', 0.02) if False else None
        gable(m, (0, 4.8, 0), 11.6, 6.4, 2.4, SLATE, 'shingles', 0.4, 0.18)
        gable_wall(m, (0, 4.8, 0), 11.6, 6.0, 2.3, STONEC, 'ashlar') if False else None
        for sz in (-5.0, 5.0):
            m.add_flat_quad([(0, 4.8, sz), (0, 4.8, sz), (0, 4.8, sz), (0, 4.8, sz)], 'ashlar', STONEC)
    gm = Mesh(32, grad=(4.5, 7.0, 0.8))
    # gabled front/back walls (stone)
    for sz, sg in ((-5.45, -1), (5.45, 1)):
        gm_t = [(-3.0, 4.8, sz), (3.0, 4.8, sz), (0.0, 7.2, sz), (0.0, 7.2, sz)]
        gm.add_flat_quad(gm_t if sg > 0 else list(reversed(gm_t)), 'ashlar', STONEC, ((0, 0), (3, 0), (1.5, 1.2), (1.5, 1.2)))
    # roof slabs with a collapsed section on the left of the front half
    for sg in (-1, 1):
        L = math.hypot(2.4, 3.05) + 0.45; ang = math.degrees(math.atan2(2.4, 3.05))
        if sg < 0:
            rbox(gm, (0, 4.8 + 1.2, sg * 1.52 * 1.0 + 0), (7.0, 0.2, L), SLATE, 'shingles', 0.03) if False else None
        z0, z1 = (-5.5, 1.5) if sg > 0 else (-5.5, 5.5)
        cl = (z1 - z0) / 2; zc = (z0 + z1) / 2
        # slab placed along the sloped plane: simpler -> two rbox slabs per side split front/back
    def slab(zc, zlen, side):
        t = (abs(zc)); return None
    mm = Mesh(33, grad=(4.5, 7.0, 0.8))
    ang = math.degrees(math.atan2(2.4, 3.05)); L = math.hypot(2.4, 3.05) + 0.4
    for sg in (-1, 1):
        for (zc, zl, broken) in ((-3.4, 4.0, False), (0.0, 3.0, False), (3.7, 3.8, sg < 0)):
            if broken and sg < 0: continue
            # roof plane sloping in X (ridge along Z): slab centre x = sg*1.5, y= 6.0
            rbox(mm, (sg * 1.55, 6.0, zc), (L, 0.18, zl), SLATE, 'shingles', 0.03, rot=(0, 0, -sg * ang))
    rbox(mm, (0, 7.22, -1.7), (0.3, 0.2, 7.2), DSLATE, 'stone', 0.04)
    # exposed rafters over the collapse
    for k in range(5): rbox(mm, (-1.6, 5.9 - 0.0, 2.3 + k * 0.7), (3.4, 0.16, 0.16), TIMBER, 'planks', 0.02, rot=(0, 0, 38 + (k % 2) * 6 + (-70 if k == 3 else 0)))
    for sg in (-1, 1): rbox(mm, (sg * 1.55, 5.3, -5.5), (0.01, 0.01, 0.01), DSTONE, 'plain', 0.002) if False else None
    root.add(Node('Gables', gm)); root.add(Node('Roof', mm))
    # tower
    def tower(m):
        rbox(m, (0, 4.2, 0), (2.8, 8.4, 2.8), STONEC, 'ashlar', 0.05, taper=0.88)
        for k in range(4):
            a = k * 90; rbox(m, (0, 7.4, 0), (1.0, 1.3, 3.0), H('0f0e14'), 'plain', 0.02, rot=(0, a, 0))
            for sg in (-1, 1): rbox(m, (0, 8.2, 0), (0.6, 0.1, 0.6), DSTONE, 'stone', 0.02, rot=(sg * 40, a, 0)) if False else None
        rbox(m, (0, 8.55, 0), (3.2, 0.3, 3.2), DSTONE, 'stone', 0.04)
        lathe(m, (0, 0, 0), [(1.55, 8.7), (1.1, 10.2), (0.5, 12.2), (0.0, 13.6)], DSLATE, 'shingles', 4, phase=math.pi / 4)
        limb(m, [(0, 13.5, 0), (0, 14.6, 0)], [0.05, 0.04], IRON, 'metal', 6); rbox(m, (0, 14.2, 0), (0.5, 0.06, 0.06), IRON, 'metal', 0.01)
        squad(m, (0, 7.2, 0), (0.45, 0.55, 0.45), H('9a7a3a'), 'metal', seg=(10, 8), taper=(1.0, 0.5))                       # bell
    root.add(node('Tower', tower, (0, 0, -3.8), seed=34, grad=(0, 4, 0.6)))
    def rubble(m):
        r = random.Random(7)
        for k in range(22):
            x = r.uniform(-2.5, 2.5); z = r.uniform(2.0, 4.6)
            squad(m, (x, 0.3 + r.uniform(0, 0.4), z), (r.uniform(0.2, 0.55), r.uniform(0.15, 0.3), r.uniform(0.2, 0.5)), STONEC if k % 3 else SLATE, 'stone' if k % 3 else 'shingles', seg=(8, 6), rot=(0, r.uniform(0, 180), 0))
        rbox(m, (1.0, 0.6, 3.4), (3.0, 0.2, 0.22), TIMBER, 'planks', 0.02, rot=(0, 20, 25))
    root.add(node('Rubble', rubble, seed=35))
    root.add(glow_panes('GlowGlass', [(0, 0, 0.55, 1.7, H('e8a24a'))], (0, 2.9, 4.1)) if False else Node('x'))
    gl = Mesh(8, jitter=0)
    for z in (-3.2, 0.0, 3.0):
        for sx in (-1, 1): rbox(gl, (sx * 2.75, 2.9, z), (0.03, 1.7, 0.5), H('c88a3a') if z else H('8a6ac8'), 'glow', 0.005)
    root.add(Node('GlowGlass', gl))
    cm = Mesh(8, jitter=0)
    for x in (-0.9, 0.9): limb(cm, [(x, 0, 0), (x, 0.22, 0)], [0.04, 0.035], H('e8dcc0'), 'bone', 6); squad(cm, (x, 0.28, 0), (0.025, 0.05, 0.025), H('ffcc66'), 'glow', seg=(6, 5))
    root.add(Node('GlowCandles', cm, (0, 0.45, 5.6)))
    return root

def prop_mine():
    root = Node('mine_entrance')
    def rock(m):
        for (x, y, z, rx, ry, rz) in ((0, 2.0, -1.6, 3.2, 2.6, 1.6), (-3.3, 1.6, -0.6, 2.2, 2.2, 1.8), (3.5, 1.5, -0.7, 2.3, 2.0, 1.9), (-2.0, 4.0, -2.4, 2.4, 1.2, 1.2), (2.2, 3.8, -2.2, 2.2, 1.2, 1.3)):
            squad(m, (x, y, z), (rx, ry, rz), DSTONE, 'stone', seg=(20, 12), e=(0.9, 0.9))
        m.displace(noise_disp(0.8, 0.9, 3))
        squad(m, (0, 1.4, -1.0), (1.8, 1.7, 1.4), H('0c0b0f'), 'plain', seg=(14, 9))
    root.add(node('Rock', rock, seed=21, grad=(0, 4, 0.55), jitter=0.1))
    def timb(m):
        for sx in (-1, 1): post(m, sx * 1.65, 0.0, 3.3, 0.42, y0=0.0); rbox(m, (sx * 1.65, 0.12, 0.0), (0.65, 0.24, 0.65), DSTONE, 'stone', 0.03)
        rbox(m, (0, 3.35, 0), (4.1, 0.46, 0.5), TIMBER, 'planks', 0.03)
        for sx in (-1, 1): rbox(m, (sx * 1.1, 3.0, 0), (0.3, 1.0, 0.3), TIMBER, 'planks', 0.02, rot=(0, 0, sx * 40))
        for k in range(8):                                                                           # rails + sleepers
            rbox(m, (0, 0.04, 0.8 + k * 0.9), (1.5, 0.07, 0.18), DWOOD, 'planks', 0.01)
        for sx in (-1, 1): rbox(m, (sx * 0.55, 0.1, 4.4), (0.07, 0.07, 8.0), IRON, 'metal', 0.01)
        limb(m, [(1.45, 3.0, 0.3), (1.45, 2.7, 0.35), (1.45, 2.4, 0.3)], [0.01] * 3, IRON, 'metal', 4)
        rbox(m, (1.45, 2.2, 0.3), (0.2, 0.3, 0.2), IRON, 'metal', 0.01)
    root.add(node('Frame', timb, seed=22, grad=(0, 1, 0.6)))
    def cart(m):
        rbox(m, (0, 0.62, 0), (1.3, 0.7, 0.85), WOOD, 'planks', 0.04, taper=1.15)
        for yy in (0.4, 0.8): rbox(m, (0, yy, 0), (1.34, 0.06, 0.9), IRON, 'metal', 0.01, taper=1.0) if False else None
        for sx in (-1, 1):
            for sz in (-1, 1):
                lathe(m, (sx * 0.5, 0.2, sz * 0.46), [(0.0, -0.04), (0.2, -0.04), (0.22, 0.0), (0.2, 0.04), (0.0, 0.04)], IRON, 'metal', 12, rot=(90, 0, 0))
        for k in range(9): squad(m, (-0.4 + (k % 5) * 0.2, 1.0 + (k % 2) * 0.1, -0.1 + (k // 5) * 0.2), (0.12, 0.1, 0.1), H('3a3640'), 'stone', seg=(7, 5))  # coal/ore load
    root.add(node('Cart', cart, (0.0, 0.0, 3.0), seed=23))
    lm = Mesh(2, jitter=0); squad(lm, (0, 0, 0), (0.08, 0.12, 0.08), WARM, 'glow', seg=(8, 6)); root.add(Node('GlowLamp', lm, (1.45, 2.2, 0.3)))
    return root

def prop_barrow():
    root = Node('barrow')
    def mound(m):
        squad(m, (0, 0.2, 0), (7.2, 4.4, 7.0), H('6a6a58'), 'moss', seg=(28, 14), cut=(0.5, 1.0), e=(0.95, 1.0))
        m.displace(noise_disp(0.9, 0.5, 4))
        rbox(m, (-1.9, 3.0, 6.0), (0.8, 3.4, 1.0), STONEC, 'ashlar', 0.06); rbox(m, (1.9, 3.0, 6.0), (0.8, 3.4, 1.0), STONEC, 'ashlar', 0.06)   # jambs
        rbox(m, (0, 5.0, 6.0), (4.8, 0.9, 1.2), STONEC, 'ashlar', 0.06); rbox(m, (0, 5.8, 5.9), (3.6, 0.6, 1.0), DSTONE, 'stone', 0.05)         # lintel
        rbox(m, (0, 2.6, 5.5), (3.0, 3.4, 0.6), H('09080c'), 'plain', 0.02)                                                                         # doorway
        for k in range(5): rbox(m, (0, 0.2 + k * 0.01, 6.8 + k * 0.5), (4.6 - k * 0.2, 0.28, 0.6), DSTONE, 'stone', 0.04)                       # steps
        for sx in (-1, 1): squad(m, (sx * 2.1, 0.5, 6.5), (0.9, 0.7, 0.9), DSTONE, 'stone', seg=(10, 7))
    root.add(node('Mound', mound, (0, 0.5, 0), seed=41, grad=(0, 3.5, 0.6), jitter=0.1))
    def ring(m):
        for i in range(5):
            a = i * 1.26 + 0.3; x, z = math.cos(a) * 10.0, math.sin(a) * 10.0
            rbox(m, (x, 1.5, z), (0.9, 3.0 + (i % 2), 0.55), STONEC, 'stone', 0.1, taper=0.7, rot=(0, -math.degrees(a) + 90, (i - 2) * 3), round_edges=True)
            rbox(m, (x * 0.998, 1.5, z), (0.2, 1.6, 0.58), STONEC, 'stone', 0.01, rot=(0, -math.degrees(a) + 90, 0)) if False else None
        m.displace(noise_disp(0.12, 2.0, 1))
    root.add(node('Stones', ring, seed=42, grad=(0, 2.0, 0.6)))
    for k, sx in enumerate((-3.4, 3.4)):
        def braz(m):
            limb(m, [(0, 0, 0), (0, 0.5, 0), (0, 0.95, 0)], [0.07, 0.05, 0.05], IRON, 'metal', 6)
            lathe(m, (0, 0, 0), [(0.0, 0.9), (0.4, 0.95), (0.46, 1.15), (0.3, 1.2)], IRON, 'metal', 10)
            for q in range(3): limb(m, [(0.0, 0.0, 0.0), (math.cos(q * 2.09) * 0.3, 0.45, math.sin(q * 2.09) * 0.3), (math.cos(q * 2.09) * 0.4, 0.0, math.sin(q * 2.09) * 0.4)][::-1], [0.03, 0.04, 0.05], IRON, 'metal', 5)
        root.add(node(f'Brazier{k}', braz, (sx, 0.0, 8.6), seed=43))
        gm = Mesh(2, jitter=0.1); lathe(gm, (0, 0, 0), [(0.3, -0.1), (0.22, 0.2), (0.0, 0.5)], EMBER, 'glow', 6); root.add(Node(f'GlowBrazier{k}', gm, (sx, 1.25, 8.6)))
    bm = Mesh(44)
    for k in range(5): limb(bm, [(-0.6 + k * 0.3, 0.05, 9.4 + (k % 2) * 0.3), (-0.4 + k * 0.3, 0.07, 9.6 + (k % 2) * 0.3)], [0.03, 0.03], BONE, 'bone', 6)
    squad(bm, (0.4, 0.14, 10.0), (0.12, 0.1, 0.14), BONE, 'bone', seg=(10, 8)); root.add(Node('Bones', bm))
    return root

def prop_hearthstone():
    root = Node('hearthstone')
    def base(m):
        lathe(m, (0, 0, 0), [(2.2, 0.0), (2.2, 0.18), (2.0, 0.2), (2.0, 0.38), (1.78, 0.4), (1.78, 0.58)], DSTONE, 'ashlar', 24)
        lathe(m, (0, 0, 0), [(1.78, 0.58), (0.0, 0.58)], H('59595f'), 'stone', 24)
        for k in range(12):                                                                          # fire pit ring stones
            a = k * math.pi / 6; rbox(m, (math.cos(a) * 0.82, 0.72, math.sin(a) * 0.82), (0.42, 0.34, 0.3), STONEC, 'stone', 0.07, rot=(0, -math.degrees(a) + 90, 0), round_edges=True)
        for k, a in enumerate((0.3, 1.6, 2.9)): limb(m, [(math.cos(a) * 0.55, 0.7, math.sin(a) * 0.55), (math.cos(a + 0.5) * 0.15, 0.95, math.sin(a + 0.5) * 0.15), (math.cos(a + 0.9) * -0.4, 0.75, math.sin(a + 0.9) * -0.4)], [0.1, 0.1, 0.09], H('2e2622'), 'bark', 7)  # logs
        for k in range(6):
            a = k * math.pi / 3 + 0.2; h = 1.9 + (k % 2) * 0.7
            rbox(m, (math.cos(a) * 1.55, 0.58 + h / 2, math.sin(a) * 1.55), (0.62, h, 0.42), STONEC, 'stone', 0.1, taper=0.7, rot=(0, -math.degrees(a) + 90, (k - 3) * 2), round_edges=True)
        m.displace(lambda p: (p[0], p[1], p[2]))
    root.add(node('Base', base, seed=51, grad=(0.0, 2.0, 0.6)))
    rm = Mesh(52, jitter=0)
    for k in range(6):
        a = k * math.pi / 3 + 0.2; h = 1.9 + (k % 2) * 0.7
        rbox(rm, (math.cos(a) * 1.55 - math.cos(a) * 0.22, 1.9 + (k % 2) * 0.2, math.sin(a) * 1.55 - math.sin(a) * 0.22), (0.12, 0.9, 0.04), EMBER, 'glow', 0.006, rot=(0, -math.degrees(a) + 90, 0))
    root.add(Node('GlowRunes', rm))
    fm = Mesh(53, jitter=0.1); lathe(fm, (0, 0, 0), [(0.4, 0.0), (0.3, 0.3), (0.12, 0.7), (0.0, 1.0)], EMBER, 'glow', 7); root.add(Node('GlowFire', fm, (0, 0.95, 0)))
    return root

def prop_shrine():
    root = Node('shrine')
    def b(m):
        lathe(m, (0, 0, 0), [(1.1, 0.0), (1.1, 0.3), (0.9, 0.32), (0.9, 0.55)], DSTONE, 'ashlar', 8, phase=math.pi / 8)
        lathe(m, (0, 0, 0), [(0.55, 0.55), (0.5, 1.3), (0.6, 1.45), (0.45, 1.7), (0.0, 1.8)], STONEC, 'stone', 10)                      # robed figure
        squad(m, (0, 2.0, 0.02), (0.22, 0.25, 0.22), H('8a8a92'), 'stone', seg=(12, 9)); squad(m, (0, 2.05, 0.05), (0.28, 0.3, 0.26), STONEC, 'stone', seg=(12, 8), cut=(0.2, 1.0))
        for sx in (-1, 1): limb(m, [(sx * 0.4, 1.55, 0.0), (sx * 0.6, 1.4, 0.3), (sx * 0.6, 1.5, 0.6)], [0.09, 0.07, 0.05], STONEC, 'stone', 8)
        for k in range(3): lathe(m, (-0.5 + k * 0.5, 0.58, 0.8), [(0.0, 0.0), (0.13, 0.03), (0.1, 0.08), (0.0, 0.08)], H('4a3a2a'), 'metal', 8)
    root.add(node('Base', b, seed=61, grad=(0, 1.5, 0.6)))
    cm = Mesh(8, jitter=0)
    for k in range(3): limb(cm, [(0, 0, 0), (0, 0.1, 0)], [0.03, 0.03], BONE, 'bone', 6); squad(cm, (0, 0.14, 0), (0.02, 0.04, 0.02), H('ffcc66'), 'glow', seg=(6, 5))
    root.add(Node('GlowCandle', cm, (0.0, 0.62, 0.8)))
    return root

def prop_tree(v):
    root = Node(f'dead_tree{v}'); r = random.Random(100 + v)
    h = [5.2, 6.8, 8.2][v]
    def build(m):
        tr = H('3a322d'); tr2 = H('4a403a')
        def norm(d): l = math.sqrt(sum(x * x for x in d)) or 1; return tuple(x / l for x in d)
        def branch(start, d, length, r0, depth, color):
            pts = [start]; p = start; dd = d
            for i in range(4):
                dd = norm((dd[0] + r.uniform(-0.28, 0.28), dd[1] + r.uniform(-0.1, 0.12) - 0.04 * depth, dd[2] + r.uniform(-0.28, 0.28)))
                p = tuple(p[k] + dd[k] * length / 4 for k in range(3)); pts.append(p)
            limb(m, pts, [r0, r0 * 0.78, r0 * 0.6, r0 * 0.42, r0 * 0.15], color, 'bark', 5 if r0 > 0.05 else 3, wob=0.15)
            if depth > 0:
                for i in ((2, 4) if depth > 1 else (3,)):
                    a = r.uniform(0, math.tau); nd = norm((math.cos(a) * 0.8 + dd[0], dd[1] * 0.6 + r.uniform(0.0, 0.5), math.sin(a) * 0.8 + dd[2]))
                    branch(pts[i], nd, length * r.uniform(0.5, 0.65), r0 * 0.45, depth - 1, color)
        # trunk with flare
        lean = (r.uniform(-0.25, 0.25), 0, r.uniform(-0.25, 0.25)); path = []
        for i in range(9):
            t = i / 8; path.append((lean[0] * t * t * h * 0.3 + 0.08 * math.sin(t * 5 + v), t * h, lean[2] * t * t * h * 0.3 + 0.08 * math.cos(t * 4)))
        rad = [0.52, 0.36, 0.3, 0.27, 0.24, 0.2, 0.15, 0.1, 0.05]
        tube(m, path, rad, tr, 'bark', 10, wob=0.22)
        for k in range(5):                                                                                       # roots
            a = k * 1.26 + v; limb(m, [(math.cos(a) * 0.15, 0.7, math.sin(a) * 0.15), (math.cos(a) * 0.5, 0.25, math.sin(a) * 0.5), (math.cos(a) * 0.95, -0.05, math.sin(a) * 0.95)], [0.2, 0.14, 0.05], tr, 'bark', 6)
        nb = [6, 8, 9][v]
        for i in range(nb):
            t = 0.35 + 0.6 * (i / nb); a = i * 2.4 + v
            base = path[min(8, int(t * 8))]
            branch(base, norm((math.cos(a), 0.55 + 0.4 * (1 - t), math.sin(a))), h * (0.34 - 0.12 * t), 0.14 * (1 - t * 0.6), 2 if v == 2 else 1, tr2 if i % 2 else tr)
        if v == 2:                                                                                               # broken, hollow top with knot hole
            squad(m, (0.0, h * 0.35, 0.36), (0.2, 0.28, 0.16), H('0c0a09'), 'plain', seg=(10, 8))
        if v == 0:
            for k in range(3): squad(m, (0.3 * math.cos(k * 2), h * (0.2 + k * 0.12), 0.3 * math.sin(k * 2)), (0.2, 0.06, 0.2), H('5d7a42'), 'moss', seg=(8, 5), rot=(0, k * 40, 0)) if False else None
    root.add(node('Trunk', build, seed=110 + v, grad=(0, 1.5, 0.6), jitter=0.1)); return root

def prop_rock(v):
    root = Node(f'rock{v}')
    def b(m):
        squad(m, (0, 0.5 + v * 0.1, 0), (1.0 + v * 0.45, 0.7 + v * 0.3, 0.9 + v * 0.35), H('72727a') if v != 1 else H('62626a'), 'stone', e=(0.85, 0.85), seg=(18, 12), rot=(0, v * 40, 0))
        m.displace(noise_disp(0.55, 1.3, v * 5))
        squad(m, (0.1, 0.9 + v * 0.4, 0.05), (0.5 + v * 0.2, 0.12, 0.45 + v * 0.15), MOSS, 'moss', seg=(10, 6), cut=(0.5, 1.0)) if v != 1 else None
        squad(m, (0.9 + v * 0.3, 0.2, 0.3), (0.3, 0.22, 0.28), H('6a6a72'), 'stone', seg=(10, 7))
    root.add(node('Mesh', b, seed=70 + v, grad=(-0.1, 0.8, 0.6), jitter=0.1)); return root

def prop_reeds():
    root = Node('reeds')
    def b(m):
        r = random.Random(60)
        for i in range(14):
            a = r.uniform(0, math.tau); rr = r.uniform(0.05, 0.5); hh = r.uniform(1.0, 1.9); ang = r.uniform(-14, 14)
            x, z = math.cos(a) * rr, math.sin(a) * rr; bend = r.uniform(-0.2, 0.25)
            lathe(m, (x, 0, z), [(0.04, 0.0), (0.025, hh * 0.5), (0.012, hh * 0.85), (0.0, hh)], H('7a8248') if i % 2 else H('5a6638'), 'moss', 4, rot=(ang, r.uniform(0, 360), 0))
            if i % 3 == 0: lathe(m, (x + bend * 0.2, hh * 0.86, z), [(0.0, -0.1), (0.055, 0.0), (0.05, 0.22), (0.0, 0.3)], H('4a3426'), 'leather', 7)
    root.add(node('Mesh', b, seed=62, grad=(0, 0.6, 0.55))); return root

def prop_gravestone():
    root = Node('gravestone')
    def b(m):
        rbox(m, (0, 0.55, 0), (0.7, 1.1, 0.18), H('8a8a92'), 'stone', 0.05, rot=(0, 0, 3), taper=0.96, round_edges=True)
        squad(m, (0, 1.08, 0), (0.35, 0.22, 0.09), H('8a8a92'), 'stone', seg=(12, 7), cut=(0.5, 1.0))
        rbox(m, (0, 0.8, 0.095), (0.07, 0.4, 0.015), H('3a3a42'), 'plain', 0.004); rbox(m, (0, 0.88, 0.095), (0.25, 0.06, 0.015), H('3a3a42'), 'plain', 0.004)
        rbox(m, (0, 0.06, 0.45), (0.75, 0.14, 1.1), H('5a5a52'), 'moss', 0.05)
        squad(m, (0.2, 0.12, 0.05), (0.2, 0.1, 0.12), MOSS, 'moss', seg=(8, 5))
        m.displace(noise_disp(0.05, 4, 1))
    root.add(node('Mesh', b, seed=71, grad=(0, 0.6, 0.6), jitter=0.1)); return root

def prop_fence():
    root = Node('palisade')
    def b(m):
        r = random.Random(8)
        for i in range(5):
            hh = 3.4 + (i % 2) * 0.5 + r.uniform(-0.15, 0.15); x = i * 0.72 - 1.44
            tube(m, [(x, 0, 0), (x, hh * 0.5, 0), (x, hh - 0.05, 0), (x, hh + 0.45, 0), (x, hh + 0.55, 0)], [0.24, 0.23, 0.21, 0.12, 0.0], H('4e4036'), 'bark', 9, wob=0.12)
        for yy in (1.3, 2.4): rbox(m, (0, yy, 0.27), (3.7, 0.16, 0.12), DWOOD, 'planks', 0.02, rot=(0, 0, 0.5))
        for i in range(5): limb(m, [(i * 0.72 - 1.44, 1.35, 0.28), (i * 0.72 - 1.44, 2.45, 0.3)], [0.012, 0.012], H('3a2f22'), 'cloth1', 4) if False else None
    root.add(node('Mesh', b, seed=62, grad=(0, 1.2, 0.55), jitter=0.1)); return root

def prop_lamp():
    root = Node('lamppost')
    def b(m):
        lathe(m, (0, 0, 0), [(0.16, 0.0), (0.14, 0.2), (0.07, 0.35), (0.05, 0.5), (0.05, 2.7)], IRON, 'metal', 8)
        limb(m, [(0, 2.7, 0), (0.15, 2.95, 0), (0.45, 3.0, 0), (0.6, 2.85, 0)], [0.04, 0.035, 0.03, 0.025], IRON, 'metal', 6)
        for k in range(3): limb(m, [(0.6, 2.35, 0), (0.6 + 0.1 * math.cos(k * 2.1), 2.1, 0.1 * math.sin(k * 2.1))], [0.01, 0.01], IRON, 'metal', 4) if False else None
        rbox(m, (0.6, 2.2, 0), (0.28, 0.07, 0.28), IRON, 'metal', 0.01); rbox(m, (0.6, 2.62, 0), (0.32, 0.06, 0.32), IRON, 'metal', 0.01, taper=1.2)
        for sx in (-1, 1):
            for sz in (-1, 1): limb(m, [(0.6 + sx * 0.12, 2.22, sz * 0.12), (0.6 + sx * 0.12, 2.6, sz * 0.12)], [0.01, 0.01], IRON, 'metal', 4)
    root.add(node('Post', b, seed=81, grad=(0, 1.0, 0.6)))
    lm = Mesh(2, jitter=0); squad(lm, (0, 0, 0), (0.09, 0.14, 0.09), WARM, 'glow', seg=(8, 6)); root.add(Node('GlowLamp', lm, (0.6, 2.4, 0)))
    return root

def prop_bones():
    root = Node('bones')
    def b(m):
        r = random.Random(63)
        for i in range(5):
            x, z, a = r.uniform(-0.4, 0.4), r.uniform(-0.3, 0.3), r.uniform(0, 3)
            c, s = math.cos(a), math.sin(a); L = r.uniform(0.25, 0.4)
            limb(m, [(x - c * L, 0.04, z - s * L), (x + c * L, 0.04, z + s * L)], [0.018, 0.018], BONE, 'bone', 6)
            for sg in (-1, 1): squad(m, (x + sg * c * L, 0.045, z + sg * s * L), (0.032, 0.03, 0.032), BONE, 'bone', seg=(7, 5))
        squad(m, (0.2, 0.12, 0.2), (0.13, 0.11, 0.15), BONE, 'bone', seg=(12, 9)); squad(m, (0.2, 0.06, 0.3), (0.08, 0.04, 0.07), BONE, 'bone', seg=(8, 6))
        for sx in (-1, 1): squad(m, (0.2 + sx * 0.05, 0.14, 0.31), (0.026, 0.026, 0.02), H('0c0a09'), 'plain', seg=(6, 5))
        for k in range(4):
            limb(m, [(-0.3 + k * 0.05, 0.02, -0.2), (-0.3 + k * 0.05, 0.14, -0.1), (-0.3 + k * 0.05, 0.02, 0.0)], [0.01, 0.01, 0.01], BONE, 'bone', 5)
    root.add(node('Mesh', b, seed=63)); return root

PROPS = {'hearthstone': prop_hearthstone, 'shrine': prop_shrine, 'house': prop_house, 'tavern': prop_tavern, 'smithy': prop_smithy, 'chapel': prop_chapel, 'mine_entrance': prop_mine, 'barrow': prop_barrow,
         'dead_tree0': lambda: prop_tree(0), 'dead_tree1': lambda: prop_tree(1), 'dead_tree2': lambda: prop_tree(2),
         'rock0': lambda: prop_rock(0), 'rock1': lambda: prop_rock(1), 'rock2': lambda: prop_rock(2), 'reeds': prop_reeds, 'gravestone': prop_gravestone, 'palisade': prop_fence, 'lamppost': prop_lamp, 'bones': prop_bones}
