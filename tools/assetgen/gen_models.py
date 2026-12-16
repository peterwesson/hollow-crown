import os, sys, math
from glb import *

OUT = sys.argv[1] if len(sys.argv) > 1 else '../../client/assets/models'
os.makedirs(OUT, exist_ok=True)
H = hexc
ASH, SOOT, BRUISE, RUST, MARSH, BONE, EMBER = H('5b5b63'), H('26262b'), H('4a3a5c'), H('a8532b'), H('566b45'), H('cfc6b0'), H('ff7a2a')
STEEL, DSTEEL, LEATHER, DLEATHER, WOOD, DWOOD = H('9097a0'), H('5c626b'), H('6b4e34'), H('3f2f21'), H('6e5238'), H('3d2e22')
SKIN = {'dusk': H('c9a58a'), 'karrow': H('b98c6c')}
RED, CLOTH, GREY, STONE, DSTONE = H('7a2a2a'), H('4b4f63'), H('8a8a90'), H('77777f'), H('4c4c54')
GLOW = H('ff9a3c')

def part(name, build, t=(0, 0, 0), seed=1):
    m = Mesh(seed); build(m); return Node(name, m, t)

# ---------- humanoids ----------
def humanoid(name, skin, torso, legs, boots, hair=None, sc=1.0, bulk=1.0, beard=None, extra=None, robe=None, hood=None, seed=3, hunch=0.0, armlen=1.0, headc=None):
    root = Node(name, None, (0, 0, 0), (sc, sc, sc))
    b = bulk
    def t(m):
        box(m, (0, 1.2, 0), (0.5 * b, 0.62, 0.3 * b), torso, taper=0.9)
        box(m, (0, 0.9, 0), (0.52 * b, 0.12, 0.32 * b), DLEATHER)  # belt
        if robe: cyl(m, (0, 0.55, 0), 0.34 * b, 0.26 * b, 0.9, robe, sides=7)
    body = root.add(part('Body', t, seed=seed))
    def h(m):
        blob(m, (0, 0.0, 0), (0.15, 0.17, 0.15), headc or skin, 1)
        if hair: blob(m, (0, 0.06, -0.025), (0.165, 0.15, 0.165), hair, 1)
        if beard: box(m, (0, -0.1, 0.1), (0.2, 0.2, 0.08), beard, taper=0.6)
        if hood: blob(m, (0, 0.04, -0.03), (0.2, 0.2, 0.2), hood, 1); cone(m, (0, 0.18, -0.12), 0.16, 0.22, hood, 5, rot=(-35, 0, 0))
    head = root.add(part('Head', h, (0, 1.66, 0.0 + hunch * 0.2), seed + 1))
    for side, sx in (('L', -1), ('R', 1)):
        def arm(m, sx=sx):
            box(m, (0, -0.3 * armlen, 0), (0.16 * b, 0.6 * armlen, 0.16 * b), torso)
            box(m, (0, -0.62 * armlen, 0), (0.13 * b, 0.14, 0.13 * b), skin)
        root.add(part('Arm' + side, arm, (sx * 0.33 * b, 1.46, 0), seed + 2))
        def leg(m, sx=sx):
            box(m, (0, -0.4, 0), (0.2 * b, 0.62, 0.22 * b), legs)
            box(m, (0, -0.8, 0.03), (0.22 * b, 0.2, 0.3 * b), boots)
        root.add(part('Leg' + side, leg, (sx * 0.13 * b, 0.9, 0), seed + 3))
    if hunch:
        body.t = (0, 0, hunch * 0.1)
    if extra: extra(root)
    return root

def sword(m, c=(0, 0, 0), color=STEEL, length=0.9):
    box(m, (c[0], c[1] - 0.05, c[2]), (0.05, 0.28, 0.05), DLEATHER)
    box(m, (c[0], c[1] + 0.1, c[2]), (0.22, 0.04, 0.06), DSTEEL)
    box(m, (c[0], c[1] + 0.1 + length / 2, c[2]), (0.07, length, 0.03), color, taper=0.35)

def staff(m, c=(0, 0, 0), top=GLOW):
    box(m, (c[0], c[1] + 0.3, c[2]), (0.06, 1.7, 0.06), DWOOD)
    blob(m, (c[0], c[1] + 1.2, c[2]), (0.1, 0.1, 0.1), DSTONE, 0)

def player(cls, race):
    skin = SKIN[race]; kar = race == 'karrow'
    sc = 0.88 if kar else 1.0; bulk = 1.25 if kar else 1.0
    hair = H('2b2118') if race == 'dusk' else H('7c4a22'); beard = H('7c4a22') if kar else None
    if cls == 'warden':
        def extra(r):
            ar = [c for c in r.children if c.name == 'ArmR'][0]; al = [c for c in r.children if c.name == 'ArmL'][0]
            ar.add(part('Weapon', lambda m: sword(m), (0, -0.62, 0.1))); ar.children[-1].t = (0, -0.62, 0.1)
            al.add(part('Shield', lambda m: (cyl(m, (0, 0, 0), 0.3, 0.3, 0.07, RUST, 8, rot=(0, 0, 90)), blob(m, (-0.05, 0, 0), (0.06, 0.1, 0.1), STEEL, 0)), (-0.12, -0.35, 0.08)))
            r.children[0].mesh  # no-op
            sh = part('Pauldrons', lambda m: (blob(m, (-0.36 * bulk, 1.55, 0), (0.17, 0.1, 0.17), STEEL, 1), blob(m, (0.36 * bulk, 1.55, 0), (0.17, 0.1, 0.17), STEEL, 1)), (0, 0, 0)); r.add(sh)
            r.add(part('Helm', lambda m: (cyl(m, (0, 0, 0), 0.16, 0.15, 0.1, STEEL, 8), box(m, (0, -0.02, 0.15), (0.05, 0.18, 0.03), DSTEEL)), (0, 1.76, 0)))
        return humanoid(f'player_{cls}_{race}', skin, H('4a5260'), H('3b3f48'), DLEATHER, hair, sc, bulk, beard, extra, seed=5)
    else:
        def extra(r):
            ar = [c for c in r.children if c.name == 'ArmR'][0]
            ar.add(part('Weapon', lambda m: staff(m), (0.02, -0.55, 0.1)))
            r.add(Node('GlowOrb', _orb(), (0.36 * bulk, 1.12, 0.35)))
            r.add(part('Hood', lambda m: (cone(m, (0, 0, 0), 0.2, 0.3, H('3a2f45'), 5, rot=(-30, 0, 0))), (0, 1.9, -0.08)))
        return humanoid(f'player_{cls}_{race}', skin, H('5a3a4a'), H('3a2f45'), DLEATHER, hair, sc, bulk, beard, extra, robe=H('3a2f45'), seed=6)

def _orb():
    m = Mesh(9); blob(m, (0, 0, 0), (0.07, 0.07, 0.07), GLOW, 1, jitter=0.02); return m

def npc_warden():
    def extra(r):
        r.add(part('Cape', lambda m: box(m, (0, 0, 0), (0.46, 0.85, 0.05), RED, taper=1.15), (0, 1.15, -0.2)))
        r.add(part('Helm', lambda m: (cyl(m, (0, 0, 0), 0.17, 0.16, 0.13, STEEL, 8), box(m, (0, 0.1, 0), (0.04, 0.12, 0.2), RED)), (0, 1.78, 0)))
        ar = [c for c in r.children if c.name == 'ArmR'][0]; ar.add(part('Weapon', lambda m: sword(m, length=0.8), (0, -0.62, 0.1)))
    return humanoid('npc_warden', SKIN['dusk'], H('55606e'), H('3b3f48'), DLEATHER, H('4a2f22'), extra=extra, seed=11)
def npc_priest():
    def extra(r):
        r.add(part('Censer', lambda m: (cyl(m, (0, 0, 0), 0.07, 0.09, 0.12, DSTEEL, 6), box(m, (0, 0.2, 0), (0.01, 0.3, 0.01), GREY)), (0.36, 1.0, 0.1)))
        r.add(Node('GlowCenser', _orb(), (0.36, 0.9, 0.1)))
    return humanoid('npc_priest', SKIN['dusk'], H('6d6d74'), H('55555c'), DLEATHER, H('b9b4a6'), robe=H('55555c'), hood=H('6d6d74'), extra=extra, seed=12)
def npc_smith():
    def extra(r):
        r.add(part('Apron', lambda m: box(m, (0, 0, 0), (0.44, 0.7, 0.03), DLEATHER), (0, 1.0, 0.18)))
        ar = [c for c in r.children if c.name == 'ArmR'][0]
        ar.add(part('Hammer', lambda m: (box(m, (0, 0, 0), (0.05, 0.5, 0.05), DWOOD), box(m, (0, 0.28, 0), (0.28, 0.14, 0.14), DSTEEL)), (0, -0.7, 0.12)))
    return humanoid('npc_smith', SKIN['karrow'], H('6a4a3a'), H('3f3a36'), DLEATHER, H('b0521e'), sc=0.9, bulk=1.35, beard=H('b0521e'), extra=extra, seed=13)
def npc_innkeeper():
    def extra(r):
        r.add(part('Apron', lambda m: box(m, (0, 0, 0), (0.5, 0.75, 0.03), H('b8b1a0')), (0, 0.95, 0.19)))
        r.add(part('Bun', lambda m: blob(m, (0, 0, 0), (0.09, 0.09, 0.09), H('c8c4bb'), 0), (0, 1.85, -0.1)))
    return humanoid('npc_innkeeper', SKIN['dusk'], H('7a4f45'), H('5a3d37'), DLEATHER, H('c8c4bb'), sc=0.93, robe=H('5a3d37'), extra=extra, seed=14)
def npc_recruit():
    def extra(r):
        r.add(part('Tabard', lambda m: box(m, (0, 0, 0), (0.46, 0.6, 0.03), H('7a2a2a')), (0, 1.15, 0.17)))
    return humanoid('npc_recruit', SKIN['dusk'], H('6c5a44'), H('4c4036'), DLEATHER, H('c29a52'), sc=0.82, extra=extra, seed=15)
def npc_hushed():
    def extra(r):
        r.add(part('Veil', lambda m: cone(m, (0, 0, 0), 0.34, 0.9, H('b8b8c4'), 7, rot=(180, 0, 0)), (0, 1.9, -0.06)))
        r.add(Node('GlowHeart', _orb(), (0, 1.3, 0.2)))
    return humanoid('npc_hushed', H('c7c7d2'), H('9a9aa8'), H('9a9aa8'), H('9a9aa8'), H('a9a9b8'), robe=H('9a9aa8'), extra=extra, seed=16, headc=H('c7c7d2'))

# ---------- creatures ----------
def wolf():
    root = Node('wolf')
    root.add(part('Body', lambda m: (blob(m, (0, 0.62, 0), (0.28, 0.27, 0.62), H('4d4640'), 1), blob(m, (0, 0.7, 0.35), (0.3, 0.3, 0.3), H('4d4640'), 1),
        box(m, (0, 0.85, -0.05), (0.04, 0.12, 0.7), H('2f2a26'), taper=0.2), blob(m, (0.0, 0.62, 0.05), (0.22, 0.12, 0.35), RUST, 0, jitter=0.15))))
    root.add(part('Head', lambda m: (box(m, (0, 0, 0.14), (0.2, 0.2, 0.34), H('4d4640'), taper=0.7), box(m, (-0.08, 0.14, -0.02), (0.06, 0.12, 0.05), H('2f2a26')), box(m, (0.08, 0.14, -0.02), (0.06, 0.12, 0.05), H('2f2a26')), box(m, (0, -0.06, 0.3), (0.1, 0.05, 0.1), H('1b1815'))), (0, 0.78, 0.62)))
    root.add(Node('GlowEyeL', _eye(), (-0.07, 0.82, 0.8))); root.add(Node('GlowEyeR', _eye(), (0.07, 0.82, 0.8)))
    root.add(part('Tail', lambda m: cone(m, (0, 0, 0), 0.08, 0.5, H('3a342f'), 5, rot=(-110, 0, 0)), (0, 0.7, -0.78)))
    for n, x, z in (('LegFL', -0.16, 0.38), ('LegFR', 0.16, 0.38), ('LegBL', -0.16, -0.38), ('LegBR', 0.16, -0.38)):
        root.add(part(n, lambda m: box(m, (0, -0.25, 0), (0.1, 0.5, 0.11), H('3a342f'), taper=0.7), (x, 0.5, z)))
    return root
def _eye():
    m = Mesh(4); blob(m, (0, 0, 0), (0.035, 0.03, 0.03), H('ff6a1a'), 0, jitter=0); return m

def hollowed(name='hollowed', skin=H('8a8d92'), torso=H('5b5848'), legs=H('48443a'), sc=1.0, extra=None, hunch=0.12):
    def ex(r):
        for c in r.children:
            if c.name == 'Head': c.add(Node('GlowEyeL', _eye(), (-0.06, 0.02, 0.15))); c.add(Node('GlowEyeR', _eye(), (0.06, 0.02, 0.15)))
        if extra: extra(r)
    return humanoid(name, skin, torso, legs, H('2f2c26'), None, sc, 1.0, None, ex, seed=21, hunch=hunch, armlen=1.25, headc=skin)
def hollowed_farmer():
    def extra(r):
        ar = [c for c in r.children if c.name == 'ArmR'][0]
        ar.add(part('Tool', lambda m: (box(m, (0, 0, 0), (0.05, 1.0, 0.05), DWOOD), box(m, (0.0, 0.5, 0.1), (0.04, 0.05, 0.3), DSTEEL)), (0, -0.7, 0.15)))
    return hollowed('hollowed', extra=extra)
def bog_wretch():
    def extra(r):
        r.add(part('Moss', lambda m: (blob(m, (0, 0, 0), (0.3, 0.12, 0.2), MARSH, 1), blob(m, (0.2, -0.1, 0.0), (0.12, 0.2, 0.12), H('3f5233'), 0)), (0, 1.55, -0.08)))
        r.add(part('Drip', lambda m: cone(m, (0, 0, 0), 0.04, 0.18, H('2b3b3a'), 4, rot=(180, 0, 0)), (0.1, 1.25, 0.2)))
    return hollowed('wretch', skin=H('6f857a'), torso=H('3e5249'), legs=H('2b3b3a'), sc=0.95, extra=extra, hunch=0.22)
def barrow_guard(name='guard', sc=1.05, big=False, crown=False):
    def extra(r):
        ar = [c for c in r.children if c.name == 'ArmR'][0]; al = [c for c in r.children if c.name == 'ArmL'][0]
        ar.add(part('Weapon', lambda m: sword(m, color=H('7e848c'), length=1.5 if big else 1.0), (0, -0.62, 0.1)))
        if not big: al.add(part('Shield', lambda m: cyl(m, (0, 0, 0), 0.3, 0.3, 0.07, H('5a3a3a'), 6, rot=(0, 0, 90)), (-0.12, -0.35, 0.08)))
        r.add(part('Pauldrons', lambda m: (blob(m, (-0.36, 1.55, 0), (0.2, 0.12, 0.2), DSTEEL, 1), blob(m, (0.36, 1.55, 0), (0.2, 0.12, 0.2), DSTEEL, 1)), (0, 0, 0)))
        r.add(part('Helm', lambda m: (cyl(m, (0, 0, 0), 0.19, 0.18, 0.2, DSTEEL, 8), *( [cone(m, (x, 0.18, 0), 0.04, 0.2, H('c9a25a'), 4) for x in (-0.12, -0.04, 0.04, 0.12)] if crown else [] )), (0, 1.76, 0)))
        r.add(Node('GlowVisor', _visor(), (0, 1.78, 0.16)))
        if big: r.add(part('Cape', lambda m: box(m, (0, 0, 0), (0.6, 1.0, 0.05), H('3a2a3a'), taper=1.25), (0, 1.1, -0.22)))
    root = hollowed(name, skin=H('7a7e84'), torso=H('4a4f58'), legs=H('353840'), sc=sc, extra=extra, hunch=0.05)
    return root
def _visor():
    m = Mesh(5); box(m, (0, 0, 0), (0.18, 0.03, 0.02), H('ff6a1a'), jitter=0); return m

# ---------- props ----------
def prop_hearthstone():
    root = Node('hearthstone')
    root.add(part('Base', lambda m: (cyl(m, (0, 0.15, 0), 1.6, 1.4, 0.3, DSTONE, 8), cyl(m, (0, 0.6, 0), 0.9, 0.7, 0.6, STONE, 7))))
    for i in range(6):
        a = i * math.pi / 3
        root.add(part(f'Standing{i}', lambda m, a=a: box(m, (0, 0.7, 0), (0.35, 1.4 + (i % 2) * 0.4, 0.3), STONE, taper=0.7, rot=(0, math.degrees(a), 0)), (math.cos(a) * 1.5, 0.3, math.sin(a) * 1.5)))
    def fire(m):
        cone(m, (0, 0.35, 0), 0.4, 0.9, H('ff9a3c'), 5, jitter=0.12); cone(m, (0.15, 0.2, 0.05), 0.2, 0.55, H('ffd37a'), 4, jitter=0.1)
    root.add(part('GlowFire', fire, (0, 0.8, 0)))
    return root
def prop_shrine():
    root = Node('shrine')
    root.add(part('Base', lambda m: (box(m, (0, 0.2, 0), (1.8, 0.4, 1.8), DSTONE, taper=0.9), box(m, (0, 1.2, 0), (0.7, 1.6, 0.5), STONE, taper=0.8), cone(m, (0, 2.3, 0), 0.5, 0.6, STONE, 4, rot=(0, 45, 0)))))
    root.add(part('Tokens', lambda m: [box(m, (x * 0.35, 0.45, 0.6), (0.12, 0.05, 0.12), H('2b2b2b'), rot=(0, x * 20, 0)) for x in (-1, 0, 1)], (0, 0, 0)))
    root.add(Node('GlowCandle', _orb(), (0.55, 0.55, 0.65)))
    return root
def prop_house(w=5.0, d=4.0, h=2.6, wall=H('7b6a56'), roof=H('3d3a40'), name='house', chimney=True, door=True):
    root = Node(name)
    def walls(m):
        box(m, (0, h / 2, 0), (w, h, d), wall, jitter=0.1)
        box(m, (0, 0.2, 0), (w + 0.2, 0.4, d + 0.2), DSTONE)
        if door: box(m, (0, 0.95, d / 2 + 0.02), (0.9, 1.7, 0.1), DWOOD)
        for x in (-w / 3, w / 3): box(m, (x, 1.5, d / 2 + 0.02), (0.6, 0.6, 0.08), H('1b1a1e'))
        if chimney: box(m, (w / 3, h + 1.0, -0.3), (0.6, 2.2, 0.6), DSTONE)
    root.add(part('Walls', walls))
    root.add(part('Roof', lambda m: prism(m, (0, 0, 0), (w + 0.8, 1.6, d + 0.8), roof), (0, h + 0.8, 0)))
    root.add(Node('GlowWindow', _win(), (0, 1.5, d / 2 + 0.06)))
    return root
def _win():
    m = Mesh(6); [box(m, (x, 0, 0), (0.45, 0.45, 0.02), H('ffb04a'), jitter=0) for x in (-1.25, 1.25)]; return m
def prop_tavern():
    r = prop_house(8.0, 5.5, 3.2, H('6d5b48'), H('4a3328'), 'tavern')
    r.add(part('Sign', lambda m: (box(m, (0, 0, 0), (0.05, 1.0, 0.05), DWOOD), box(m, (0.0, -0.1, 0.5), (0.9, 0.5, 0.06), H('7a4a2a'))), (3.0, 2.6, 3.0)))
    r.add(part('Porch', lambda m: box(m, (0, 0.1, 0), (4, 0.2, 1.4), DWOOD), (0, 0, 3.6)))
    return r
def prop_smithy():
    root = Node('smithy')
    root.add(part('Frame', lambda m: ([box(m, (x, 1.4, z), (0.25, 2.8, 0.25), DWOOD) for x in (-2.2, 2.2) for z in (-1.8, 1.8)], box(m, (0, 0.12, 0), (4.8, 0.24, 4.0), DSTONE), box(m, (0, 1.6, -1.9), (4.4, 3.0, 0.2), DWOOD), box(m, (-1.2, 0.8, -0.8), (1.2, 1.6, 1.2), STONE, taper=0.7), box(m, (1.2, 0.55, 0.4), (0.9, 0.2, 0.4), DSTEEL), box(m, (1.2, 0.3, 0.4), (0.5, 0.6, 0.4), DWOOD))))
    root.add(part('Roof', lambda m: prism(m, (0, 0, 0), (5.4, 1.2, 4.8), H('3d3a40')), (0, 3.4, 0)))
    root.add(part('GlowForge', lambda m: box(m, (0, 0, 0), (0.7, 0.2, 0.7), H('ff6a1a'), jitter=0.05), (-1.2, 1.15, -0.8)))
    return root
def prop_chapel():
    root = Node('chapel')
    def walls(m):
        box(m, (0, 2.0, 0), (6, 4, 11), H('6b6b72'), jitter=0.1); box(m, (0, 0.3, 0), (6.4, 0.6, 11.4), DSTONE)
        box(m, (0, 1.1, 5.55), (1.4, 2.2, 0.2), DWOOD)
        for z in (-3, 0, 3): box(m, (3.02, 2.3, z), (0.08, 1.4, 0.8), H('1b1a22')); box(m, (-3.02, 2.3, z), (0.08, 1.4, 0.8), H('1b1a22'))
        box(m, (0, 5.6, -3.2), (2.2, 3.4, 2.2), H('5e5e66'), taper=0.8)
        box(m, (2.4, 4.4, 2.0), (1.4, 1.6, 3.0), H('6b6b72'), rot=(0, 0, 14))  # collapsed section
    root.add(part('Walls', walls, seed=31))
    root.add(part('Roof', lambda m: prism(m, (0, 0, 0), (7.0, 2.2, 11.6), H('35323a')), (0, 5.0, 0)))
    root.add(part('Spire', lambda m: cone(m, (0, 0, 0), 1.5, 2.8, H('35323a'), 4, rot=(0, 45, 0)), (0, 8.7, -3.2)))
    root.add(Node('GlowCandles', _cands(), (0, 1.0, 5.65)))
    return root
def _cands():
    m = Mesh(8); [box(m, (x, 0, 0), (0.1, 0.18, 0.1), H('ffcc66'), jitter=0) for x in (-0.9, 0.9)]; return m
def prop_mine():
    root = Node('mine_entrance')
    root.add(part('Frame', lambda m: (box(m, (-1.6, 1.6, 0), (0.5, 3.2, 0.6), DWOOD), box(m, (1.6, 1.6, 0), (0.5, 3.2, 0.6), DWOOD), box(m, (0, 3.3, 0), (4.0, 0.5, 0.7), DWOOD), blob(m, (0, 1.5, -0.8), (2.4, 2.0, 0.8), H('141416'), 1, jitter=0.02), blob(m, (-3.2, 1.6, -0.6), (2.0, 2.2, 1.6), DSTONE, 1), blob(m, (3.4, 1.4, -0.6), (2.2, 2.0, 1.8), DSTONE, 1))))
    root.add(part('Cart', lambda m: (box(m, (0, 0.5, 0), (1.2, 0.7, 0.8), DWOOD, taper=1.2), cyl(m, (-0.5, 0.15, 0.45), 0.2, 0.2, 0.08, DSTEEL, 6, rot=(90, 0, 0)), cyl(m, (0.5, 0.15, 0.45), 0.2, 0.2, 0.08, DSTEEL, 6, rot=(90, 0, 0))), (3.0, 0, 3.0)))
    return root
def prop_barrow():
    root = Node('barrow')
    root.add(part('Mound', lambda m: (blob(m, (0, 0, 0), (7, 4.0, 7), H('4b4a45'), 2, jitter=0.1), box(m, (-1.6, 3.6, 5.8), (0.6, 3.2, 0.7), STONE), box(m, (1.6, 3.6, 5.8), (0.6, 3.2, 0.7), STONE), box(m, (0, 5.4, 5.8), (4.0, 0.7, 0.9), STONE), box(m, (0, 3.3, 5.5), (2.6, 3.0, 0.4), H('0e0e10'))), (0, 0.5, 0)))
    for i in range(5):
        a = i * 1.26
        root.add(part(f'Stone{i}', lambda m, i=i: box(m, (0, 1.4, 0), (0.7, 2.8 + (i % 2), 0.5), STONE, taper=0.75), (math.cos(a) * 9.5, 0, math.sin(a) * 9.5)))
    root.add(Node('GlowBrazier1', _brazier(), (-3.2, 0, 8.2))); root.add(Node('GlowBrazier2', _brazier(), (3.2, 0, 8.2)))
    return root
def _brazier():
    m = Mesh(7); cyl(m, (0, 0.9, 0), 0.35, 0.45, 0.25, DSTEEL, 6); box(m, (0, 0.4, 0), (0.12, 0.8, 0.12), DSTEEL); cone(m, (0, 1.2, 0), 0.3, 0.6, H('ff8a2a'), 5, jitter=0.1); return m

def prop_tree(v):
    root = Node(f'dead_tree{v}')
    h = 4.5 + v * 1.6
    def trunk(m):
        cyl(m, (0, h / 2, 0), 0.45, 0.14, h, H('2e2a28'), 5, jitter=0.1)
        for i, (hh, a, l) in enumerate(((0.55, 30, 1.8), (0.7, 160, 1.5), (0.4, 250, 1.3), (0.85, 330, 1.0))):
            if v == 0 and i == 3: continue
            ar = math.radians(a)
            cyl(m, (math.cos(ar) * l / 2.3, h * hh + l / 4, math.sin(ar) * l / 2.3), 0.12, 0.03, l, H('2e2a28'), 4, rot=(math.sin(ar) * 55, 0, -math.cos(ar) * 55), jitter=0.1)
    root.add(part('Trunk', trunk, seed=40 + v))
    return root
def prop_rock(v):
    root = Node(f'rock{v}'); m = Mesh(50 + v); blob(m, (0, 0.5 + v * 0.1, 0), (1.0 + v * 0.4, 0.7 + v * 0.3, 0.9 + v * 0.3), H('6a6a70') if v != 1 else H('5a5a60'), 1, rot=(0, v * 40, 0), jitter=0.12)
    root.add(Node('Mesh', m)); return root
def prop_reeds():
    root = Node('reeds'); m = Mesh(60)
    for i in range(9):
        a = i * 2.4; r = 0.1 + (i % 4) * 0.12; hh = 1.1 + (i % 3) * 0.5
        cyl(m, (math.cos(a) * r, hh / 2, math.sin(a) * r), 0.03, 0.005, hh, H('59603a') if i % 2 else H('3f4a2e'), 3, rot=(math.sin(a) * 8, 0, math.cos(a) * 8), cap=False, jitter=0.1)
        if i % 3 == 0: cyl(m, (math.cos(a) * r, hh, math.sin(a) * r), 0.06, 0.06, 0.28, H('4a3426'), 4, jitter=0.05)
    root.add(Node('Mesh', m)); return root
def prop_gravestone():
    root = Node('gravestone'); m = Mesh(61); box(m, (0, 0.5, 0), (0.7, 1.0, 0.2), STONE, taper=0.8, rot=(0, 0, 4)); blob(m, (0, 1.0, 0), (0.35, 0.18, 0.1), STONE, 0); root.add(Node('Mesh', m)); return root
def prop_fence():
    root = Node('palisade'); m = Mesh(62)
    for i in range(5):
        hh = 3.4 + (i % 2) * 0.5; cyl(m, (i * 0.7 - 1.4, hh / 2, 0), 0.22, 0.2, hh, DWOOD, 5, jitter=0.1); cone(m, (i * 0.7 - 1.4, hh + 0.2, 0), 0.2, 0.45, DWOOD, 5)
    box(m, (0, 1.4, 0.2), (3.5, 0.18, 0.12), DWOOD); box(m, (0, 2.4, 0.2), (3.5, 0.18, 0.12), DWOOD)
    root.add(Node('Mesh', m)); return root
def prop_lamp():
    root = Node('lamppost'); root.add(part('Post', lambda m: (box(m, (0, 1.5, 0), (0.14, 3.0, 0.14), DWOOD), box(m, (0.3, 2.9, 0), (0.7, 0.1, 0.1), DWOOD), box(m, (0.6, 2.6, 0), (0.03, 0.5, 0.03), DSTEEL)))); root.add(Node('GlowLamp', _orb(), (0.6, 2.4, 0))); return root
def prop_bones():
    root = Node('bones'); m = Mesh(63)
    for i in range(5): box(m, (i * 0.15 - 0.3, 0.05, (i % 2) * 0.1), (0.5, 0.06, 0.06), BONE, rot=(0, i * 37, 0))
    blob(m, (0.2, 0.12, 0.2), (0.14, 0.12, 0.16), BONE, 1); root.add(Node('Mesh', m)); return root

MODELS = {}
for cls in ('warden', 'cinderweaver'):
    for race in ('dusk', 'karrow'): MODELS[f'player_{cls}_{race}'] = (lambda c=cls, r=race: player(c, r))
MODELS.update({
    'npc_warden': npc_warden, 'npc_priest': npc_priest, 'npc_smith': npc_smith, 'npc_innkeeper': npc_innkeeper, 'npc_recruit': npc_recruit, 'npc_hushed': npc_hushed,
    'wolf': wolf, 'hollowed': hollowed_farmer, 'wretch': bog_wretch, 'guard': lambda: barrow_guard('guard'),
    'orsolt': lambda: barrow_guard('orsolt', 1.5, True, True),
    'hearthstone': prop_hearthstone, 'shrine': prop_shrine, 'house': prop_house, 'tavern': prop_tavern, 'smithy': prop_smithy, 'chapel': prop_chapel, 'mine_entrance': prop_mine, 'barrow': prop_barrow,
    'dead_tree0': lambda: prop_tree(0), 'dead_tree1': lambda: prop_tree(1), 'dead_tree2': lambda: prop_tree(2),
    'rock0': lambda: prop_rock(0), 'rock1': lambda: prop_rock(1), 'rock2': lambda: prop_rock(2), 'reeds': prop_reeds, 'gravestone': prop_gravestone, 'palisade': prop_fence, 'lamppost': prop_lamp, 'bones': prop_bones,
})
if __name__ == '__main__':
    for name, fn in MODELS.items():
        write_glb(fn(), os.path.join(OUT, name + '.glb'))
    print(len(MODELS), 'models written to', OUT)
