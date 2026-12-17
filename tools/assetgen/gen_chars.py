"""High-detail characters and creatures. Node names the client animates: Body Head ArmL ArmR LegL LegR (wolf: Body Head Tail LegFL FR BL BR). Glow* nodes become emissive lights."""
import math
import numpy as np
from glb import *
import mhchar, mhdress
SH_X = 1.0   # shoulder-width factor for equipment (set per character when a MakeHuman body is used)

H = hexc
SKINS = {'dusk': H('d2ad93'), 'karrow': H('c0916f')}
LEATHER, DLEATHER, DWOOD, WOOD = H('7a5a3c'), H('46331f'), H('4a3828'), H('7a5c3e')
STEEL, DSTEEL, IRON = H('b6bcc4'), H('7d848e'), H('4d535c')
RED, BONE, GLOWC = H('8c3030'), H('d6cdb6'), H('ff8a2a')

def part(name, build, t=(0, 0, 0), seed=1, grad=None, jitter=0.06):
    m = Mesh(seed, grad, jitter); build(m); return Node(name, m, t)

def lerp3(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))
def limb(m, pts, radii, color, mat, sides=9, wob=0.0):
    """Smooth tube through control points with radii interpolated (Catmull-ish by linear subdiv)."""
    path, rr = [], []
    for k in range(len(pts) - 1):
        for s in range(3):
            t = s / 3; path.append(lerp3(pts[k], pts[k + 1], t)); rr.append(radii[k] + (radii[k + 1] - radii[k]) * t)
    path.append(pts[-1]); rr.append(radii[-1]); tube(m, path, rr, color, mat, sides, wob=wob)

def eye(m, c, r=0.018, white=H('e8e4da'), iris=H('2a2018')):
    squad(m, c, (r, r * 0.8, r * 0.6), white, 'plain', seg=(8, 6)); squad(m, (c[0], c[1], c[2] + r * 0.45), (r * 0.55, r * 0.55, r * 0.3), iris, 'plain', seg=(8, 6))

def glow_node(name, c=(0, 0, 0), r=0.05, col=GLOWC):
    m = Mesh(9, jitter=0); squad(m, (0, 0, 0), (r, r, r), col, 'glow', seg=(10, 7)); return Node(name, m, c)

# ------------------------------------------------------------------ humanoid
def humanoid(name, skin=SKINS['dusk'], skinmat='skin', torso=H('5a5a66'), tmat='cloth', legs=H('3b3b44'), lmat='cloth', boots=DLEATHER, sleeve=None, smat=None,
             hair=None, hairmat='fur', sc=1.0, bulk=1.0, beard=None, hood=None, robe=None, hunch=0.0, armlen=1.0, gaunt=False, seed=3, face=None, glove=None, tattered=False, mh=None):
    b = bulk; sleeve = sleeve or torso; smat = smat or tmat
    root = Node(name, None, (0, 0, 0), (sc, sc, sc))
    global SH_X
    J = None
    if mh is not None:
        spec = dict(mh); spec.setdefault('gender', 1.0)
        bd = mhchar.Body(spec); mhchar.apply_stoop(bd, hunch, armlen); J = bd.J
        SH_X = abs(J['ArmR'][0]) / 0.27
        sk = np.array(skin) / np.array([0.93, 0.84, 0.79]) * np.array([0.93, 0.84, 0.79])
        dres = dict(skin=skin, torso=torso, torso_mat=tmat, legs=legs, legs_mat=lmat, boots=boots, sleeve=sleeve, sleeve_mat=smat, glove=glove, hair=hair, beard=beard, robe=robe,
                    hair_style=(mh.get('hair_style', 'short')), hollow=(skinmat == 'hollow'), iris=mh.get('iris', (1.0, 1.0, 1.0)), hem=mh.get('hem', 0.86), sleeve_to=mh.get('sleeve_to', 0.0), boot_top=mh.get('boot_top', 0.36))
        root.mh = {'J': J, 'meshes': mhdress.dress(bd, dres)}
    else: SH_X = 1.0
    # ---- body (torso, hips, neck, belt, optional robe skirt)
    def body(m):
        if mh is None: squad(m, (0, 0.96, 0), (0.185 * b, 0.12, 0.12 * b), legs, lmat, seg=(14, 8))                                   # pelvis
        if mh is None: squad(m, (0, 1.12, 0), (0.17 * b, 0.17, 0.115 * b), torso, tmat, seg=(14, 8), taper=(0.85, 1.0))               # waist/abdomen
        if mh is None: squad(m, (0, 1.36, 0.005), (0.215 * b, 0.19, 0.14 * b), torso, tmat, e=(0.85, 0.9), seg=(16, 10), taper=(0.9, 1.0))  # chest
        if mh is None: squad(m, (0, 1.55, -0.01), (0.07, 0.06, 0.07), skin, skinmat, seg=(10, 6))                                      # neck
        if mh is None: lathe(m, (0, 0.99, 0), [(0.2 * b, -0.025), (0.205 * b, -0.025), (0.205 * b, 0.025), (0.2 * b, 0.025)], DLEATHER, 'leather', 16, scale_z=0.66)  # belt
        if mh is None: rbox(m, (0, 0.99, 0.135 * b), (0.06, 0.05, 0.02), IRON, 'metal', 0.006)                                          # buckle
        if mh is None: rbox(m, (0.17 * b, 0.93, 0.03), (0.07, 0.1, 0.09), LEATHER, 'leather', 0.015, rot=(0, 0, -8), round_edges=True)  # pouch
        if robe:
            lathe(m, (0, 0, 0), [(0.19 * b, 1.02), (0.25 * b, 0.75), (0.30 * b, 0.4), (0.34 * b, 0.12), (0.35 * b, 0.05)], robe, 'cloth1', 18, scale_z=0.9)
            lathe(m, (0, 0, 0), [(0.35 * b, 0.05), (0.33 * b, 0.05)], mul(robe, 0.7), 'cloth1', 18, scale_z=0.9)
    root.add(part('Body', body, seed=seed, grad=(0.0, 0.7, 0.8)))
    # ---- head
    f = face or {}
    def headm(m):
        sk = f.get('skin', skin)
        if mh is not None:
            if hood is not None:
                squad(m, (0, 0.1, -0.03), (0.135, 0.17, 0.15), hood, 'cloth1', seg=(14, 10), cut=(0.05, 1.0))
                lathe(m, (0, 0.2, -0.13), [(0.09, -0.12), (0.055, 0.0), (0.0, 0.16)], hood, 'cloth1', 10, rot=(-55, 0, 0))
            return
        squad(m, (0, 0.12, 0.005), (0.098, 0.12, 0.108), sk, skinmat, e=(0.9, 0.95), seg=(16, 12))                       # cranium
        squad(m, (0, 0.04, 0.035), (0.082, 0.075, 0.085), sk, skinmat, seg=(12, 8))                                       # jaw/chin
        squad(m, (0, 0.055, 0.1), (0.018, 0.055, 0.025), sk, skinmat, seg=(8, 6), rot=(-12, 0, 0))                          # nose bridge
        squad(m, (0, 0.03, 0.118), (0.02, 0.016, 0.018), sk, skinmat, seg=(8, 6))                                           # nose tip
        squad(m, (0, 0.135, 0.087), (0.085, 0.02, 0.03), sk, skinmat, seg=(10, 6), rot=(10, 0, 0), e=(0.8, 0.8))            # brow
        squad(m, (0, -0.005, 0.1), (0.03, 0.012, 0.015), mul(sk, 0.82), skinmat, seg=(8, 5))                               # lips
        for sx in (-1, 1):
            eye(m, (sx * 0.037, 0.09, 0.092), 0.017)
            squad(m, (sx * 0.1, 0.075, -0.005), (0.012, 0.03, 0.02), sk, skinmat, seg=(6, 5))                                # ears
        if f.get('scar'): rbox(m, (-0.04, 0.07, 0.108), (0.008, 0.09, 0.01), mul(sk, 0.7), skinmat, 0.003, rot=(0, 0, 25))
        if hair is not None:
            squad(m, (0, 0.165, -0.012), (0.106, 0.095, 0.115), hair, hairmat, e=(0.9, 0.9), seg=(14, 8), cut=(0.15, 1.0))   # hair cap
            squad(m, (0, 0.07, -0.082), (0.09, 0.115, 0.05), hair, hairmat, seg=(10, 8))                                      # back of hair
        if beard is not None:
            squad(m, (0, -0.02, 0.07), (0.075, 0.08, 0.06), beard, hairmat, seg=(12, 8)); squad(m, (0, -0.1, 0.08), (0.045, 0.07, 0.035), beard, hairmat, seg=(10, 7), rot=(10, 0, 0))
        if hood is not None:
            squad(m, (0, 0.1, -0.03), (0.135, 0.17, 0.15), hood, 'cloth1', seg=(14, 10), cut=(0.05, 1.0))
            lathe(m, (0, 0.2, -0.13), [(0.09, -0.12), (0.055, 0.0), (0.0, 0.16)], hood, 'cloth1', 10, rot=(-55, 0, 0))
    root.add(part('Head', headm, (0, 1.6, hunch * 0.15) if mh is None else (0.0, J['Head'][1] - 0.005, J['Head'][2] + 0.045), seed + 1))
    # ---- arms
    for side, sx in (('L', -1), ('R', 1)):
        def arm(m, sx=sx):
            L = armlen
            if mh is not None: return
            squad(m, (0, 0.0, 0), (0.075 * b, 0.07, 0.075 * b), sleeve, smat, seg=(10, 7))                               # shoulder cap
            limb(m, [(0, 0.0, 0), (0, -0.16 * L, 0.0), (0, -0.3 * L, 0.01)], [0.058 * b, 0.05 * b, 0.045 * b], sleeve, smat, 9)  # upper arm
            squad(m, (0, -0.3 * L, 0.01), (0.044 * b, 0.044, 0.044 * b), sleeve, smat, seg=(8, 6))                       # elbow
            limb(m, [(0, -0.3 * L, 0.01), (0, -0.44 * L, 0.025), (0, -0.56 * L, 0.03)], [0.042 * b, 0.037 * b, 0.032 * b], glove or sleeve, 'leather' if glove else smat, 9)  # forearm
            hc, hm = (glove, 'leather') if glove else (skin, skinmat)
            squad(m, (0, -0.62 * L, 0.035), (0.035, 0.05, 0.022), hc, hm, seg=(10, 7))                                    # palm
            squad(m, (sx * -0.03, -0.6 * L, 0.05), (0.012, 0.03, 0.014), hc, hm, seg=(6, 5), rot=(0, 0, sx * 25))        # thumb
            for fi in range(4): squad(m, (-0.021 + fi * 0.014, -0.675 * L, 0.04), (0.007, 0.028, 0.009), hc, hm, seg=(6, 5))  # fingers
            if tattered: sheet(m, lambda u, v: (sx * 0.0 + (u - 0.5) * 0.12, -0.3 - v * 0.28 - (u % 0.3) * 0.1, 0.06 + 0.03 * math.sin(u * 6)), 4, 3, sleeve, 'cloth')
        root.add(part('Arm' + side, arm, (sx * 0.27 * b, 1.49, 0) if mh is None else (J['Hand' + side][0], J['Hand' + side][1] + 0.58 * armlen, J['Hand' + side][2] - 0.03), seed + 2))
    # ---- legs
    for side, sx in (('L', -1), ('R', 1)):
        def leg(m, sx=sx):
            if mh is not None: return
            limb(m, [(0, 0.0, 0), (0, -0.22, 0.01), (0, -0.45, 0.012)], [0.095 * b, 0.082 * b, 0.062 * b], legs, lmat, 10)    # thigh
            squad(m, (0, -0.46, 0.015), (0.06, 0.06, 0.06), legs, lmat, seg=(8, 6))                                         # knee
            limb(m, [(0, -0.46, 0.015), (0, -0.66, -0.005), (0, -0.84, -0.005)], [0.06 * b, 0.05 * b, 0.04 * b], boots, 'leather', 10)  # shin in boot
            lathe(m, (0, -0.8, -0.005), [(0.048, 0.0), (0.058, 0.0), (0.06, 0.09), (0.05, 0.1)], mul(boots, 1.15), 'leather', 10)   # boot cuff
            squad(m, (0, -0.9, 0.05), (0.05, 0.042, 0.1), boots, 'leather', seg=(10, 7))                                    # foot
            rbox(m, (0, -0.935, 0.045), (0.098, 0.016, 0.2), mul(boots, 0.6), 'leather', 0.006)                              # sole
            squad(m, (0, -0.895, 0.135), (0.044, 0.035, 0.05), boots, 'leather', seg=(8, 6))                                 # toe cap
        root.add(part('Leg' + side, leg, (sx * 0.095 * b, 0.95, 0), seed + 3))
    if hunch and mh is None:
        for c in root.children:
            if c.name == 'Body': c.t = (0, 0, hunch * 0.08)
    return root

# --------------------------------------------------------------- equipment
def sword(m, length=0.95, blade=STEEL, wear=0.0, wide=0.065):
    # origin at the grip, blade along +Y
    tube(m, [(0, -0.12, 0), (0, 0.06, 0)], [0.017, 0.017], DLEATHER, 'leather', 8)
    for k in range(5): tube(m, [(0, -0.1 + k * 0.035, 0), (0, -0.085 + k * 0.035, 0)], [0.0195, 0.0195], mul(DLEATHER, 1.4), 'leather', 8)
    squad(m, (0, -0.145, 0), (0.026, 0.026, 0.026), IRON, 'metal', seg=(8, 6))
    rbox(m, (0, 0.075, 0), (0.24, 0.028, 0.04), IRON, 'metal', 0.008)
    squad(m, (-0.12, 0.075, 0), (0.016, 0.02, 0.02), IRON, 'metal', seg=(6, 5)); squad(m, (0.12, 0.075, 0), (0.016, 0.02, 0.02), IRON, 'metal', seg=(6, 5))
    rbox(m, (0, 0.09 + length / 2, 0), (wide, length, 0.014), blade, 'metal', 0.004, taper=0.42, taper_z=0.5)
    rbox(m, (0, 0.09 + length * 0.42, 0.008), (0.014, length * 0.7, 0.006), mul(blade, 0.55), 'metal', 0.002)  # fuller
    if wear: rbox(m, (0.02, 0.09 + length * 0.8, 0), (0.02, 0.05, 0.02), mul(blade, 0.3), 'metal', 0.004, rot=(0, 0, 20))

def shield(m, r=0.3, color=RED, rim=IRON):
    lathe(m, (0, 0, 0), [(0.0, 0.0), (r * 0.98, -0.02), (r, 0.0), (r * 0.98, 0.03), (r * 0.2, 0.06), (0, 0.07)], color, 'planks', 18, rot=(90, 0, 90))
    lathe(m, (0, 0, 0), [(r, -0.005), (r * 1.02, 0.015), (r * 0.97, 0.04), (r * 0.94, 0.02)], rim, 'metal', 18, rot=(90, 0, 90))
    squad(m, (0.07, 0, 0), (0.07, 0.07, 0.07), rim, 'metal', seg=(10, 7), rot=(0, 0, 90))
    for k in range(4): rbox(m, (0.04, math.cos(k * 1.57) * 0.2, math.sin(k * 1.57) * 0.2), (0.03, 0.03, 0.03), rim, 'metal', 0.008)

def staff(m, orb=True):
    pts = [(0, -0.5 + k * 0.28, 0.02 * math.sin(k * 1.3)) for k in range(8)]
    limb(m, pts, [0.026] * 7 + [0.032], DWOOD, 'bark', 7, wob=0.25)
    for a in (0, 120, 240):  # claw cradle
        ar = math.radians(a); limb(m, [(0, 1.45, 0), (math.cos(ar) * 0.05, 1.55, math.sin(ar) * 0.05), (math.cos(ar) * 0.07, 1.68, math.sin(ar) * 0.07)], [0.016, 0.012, 0.006], DWOOD, 'bark', 6)
    lathe(m, (0, 0, 0), [(0.035, 1.43), (0.04, 1.47), (0.028, 1.5)], IRON, 'metal', 8)

def pauldron(m, sx, color, mat='metal', big=1.0):
    sx0 = sx; sx = sx * SH_X
    squad(m, (sx * 0.31, 1.52, 0), (0.12 * big, 0.07 * big, 0.12 * big), color, mat, e=(0.8, 1), seg=(12, 7), rot=(0, 0, sx0 * -18))
    squad(m, (sx * 0.33, 1.47, 0), (0.12 * big, 0.055 * big, 0.12 * big), mul(color, 0.9), mat, e=(0.8, 1), seg=(12, 7), rot=(0, 0, sx0 * -18))
    squad(m, (sx * 0.34, 1.425, 0), (0.115 * big, 0.045 * big, 0.115 * big), mul(color, 0.82), mat, e=(0.8, 1), seg=(12, 7), rot=(0, 0, sx0 * -18))
    for k in (-1, 0, 1): squad(m, (sx * 0.33 + sx * 0.02, 1.54 + abs(k) * -0.01, k * 0.07), (0.012, 0.012, 0.012), IRON, 'metal', seg=(6, 5))

def helm_open(m, color=STEEL, crest=None):
    squad(m, (0, 0.14, 0), (0.115, 0.115, 0.125), color, 'metal', e=(0.85, 0.95), seg=(16, 9), cut=(0.2, 1.0))
    lathe(m, (0, 0.04, 0), [(0.118, 0.0), (0.122, 0.0), (0.122, 0.035), (0.12, 0.045)], mul(color, 0.8), 'metal', 16)
    rbox(m, (0, 0.06, 0.118), (0.022, 0.1, 0.012), color, 'metal', 0.004)      # nasal bar
    for sx in (-1, 1):
        squad(m, (sx * 0.085, 0.02, 0.02), (0.035, 0.07, 0.085), color, 'metal', seg=(8, 6))  # cheek guards
    rbox(m, (0, 0.235, -0.01), (0.015, 0.05, 0.2), IRON, 'metal', 0.004)       # comb
    if crest: squad(m, (0, 0.285, -0.02), (0.02, 0.07, 0.15), crest, 'cloth1', seg=(8, 6))

def cloak(m, color, w=0.56, h=1.05, y0=1.52, z=-0.17, mat='cloth', tatter=0.0):
    def fn(u, v):
        x = (u - 0.5) * w * (1 + v * 0.55); y = y0 - v * h
        zz = z - 0.05 * v - 0.03 * math.sin(u * 14 + v * 2) * v - (0.04 * math.sin(u * 3.1)) * (1 - v)
        if tatter and v > 0.7: y -= tatter * (0.5 + 0.5 * math.sin(u * 17 + 3.0)) * (v - 0.7) * 2
        return (x, y, zz)
    sheet(m, fn, 14, 10, color, mat)

# --------------------------------------------------------------- players
MHB = {'dusk': dict(gender=1.0, muscle=0.5, weight=0.42, race=(0, 0, 1), hair_style='medium'), 'karrow': dict(gender=1.0, muscle=0.78, weight=0.62, race=(0.1, 0, 0.9), hair_style='medium')}
def player(cls, race):
    skin = SKINS[race]; kar = race == 'karrow'
    sc = 0.9 if kar else 1.0; bulk = (1.22 if kar else 1.0) * 0.8
    hair = H('2b2118') if race == 'dusk' else H('8a4f24'); beard = H('8a4f24') if kar else None
    if cls == 'warden':
        r = humanoid(f'player_{cls}_{race}', skin, 'skin', H('7e8794'), 'metal', H('3f4450'), 'cloth', DLEATHER, sleeve=H('4b505c'), smat='cloth1', hair=hair, sc=sc, bulk=bulk, beard=beard, glove=DLEATHER, seed=5, face={'scar': race == 'dusk'}, mh=MHB[race])
        body = [c for c in r.children if c.name == 'Body'][0]; head = [c for c in r.children if c.name == 'Head'][0]
        arR = [c for c in r.children if c.name == 'ArmR'][0]; arL = [c for c in r.children if c.name == 'ArmL'][0]
        def plate(m):
            squad(m, (0, 1.36, 0.02), (0.225 * bulk, 0.2, 0.15 * bulk), H('8d96a3'), 'metal', e=(0.8, 0.85), seg=(18, 10), taper=(0.9, 1.0))
            for k in range(3): squad(m, (0, 1.2 - k * 0.07, 0.01), (0.19 * bulk, 0.045, 0.125 * bulk), mul(H('858e9b'), 1 - k * 0.06), 'metal', seg=(14, 6))  # lames
            rbox(m, (0, 1.43, 0.15 * bulk), (0.02, 0.2, 0.03), IRON, 'metal', 0.006, round_edges=True)                  # ridge
            for sx in (-1, 1):
                rbox(m, (sx * 0.1, 0.88, 0.075), (0.1, 0.17, 0.025), H('6e7683'), 'metal', 0.008, rot=(0, 0, sx * -6), round_edges=True)  # tassets
            rbox(m, (0, 0.86, 0.125), (0.14, 0.2, 0.03), H('6e7683'), 'metal', 0.008, round_edges=True)
            rbox(m, (0.0, 1.57, 0.0), (0.2, 0.06, 0.16), H('6e7683'), 'metal', 0.02, round_edges=True)                    # gorget
        body.mesh.extend(part('p', plate).mesh)
        pm = Mesh(8)
        pauldron(pm, -1, H('8d96a3'), big=1.0 * bulk ** 0.5); pauldron(pm, 1, H('8d96a3'), big=1.0 * bulk ** 0.5)
        r.add(Node('Pauldrons', pm))
        for nm, a in (('Bracer', arL), ('Bracer', arR)):
            bm = Mesh(3); limb(bm, [(0, -0.33, 0.012), (0, -0.46, 0.025), (0, -0.56, 0.03)], [0.047 * bulk, 0.042 * bulk, 0.038 * bulk], STEEL, 'metal', 9); a.mesh.extend(bm)
        hm = Mesh(4); helm_open(hm, H('9aa2ae'), crest=RED); head.mesh.extend(hm)
        for c in (head,): pass
        sw = part('Weapon', lambda m: sword(m), (0.0, -0.64, 0.05), seed=7); sw.t = (0, -0.64, 0.05); sw.s = (1, 1, 1); arR.add(Node('WeaponRoot', None, (0, 0, 0))); arR.children[-1].add(sw); sw.t = (0, -0.64, 0.04)
        sw.mesh.displace(lambda p: p)  # keep
        # tilt the blade forward: rotate by pre-transforming vertices
        sw.mesh.v = [[(p[0], p[1] * 0.2588 - p[2] * 0.9659, p[1] * 0.9659 + p[2] * 0.2588)] + v[1:] for v in sw.mesh.v for p in [v[0]]]
        sh = part('Shield', lambda m: shield(m, 0.3, H('7a2c2c')), (-0.07, -0.34, 0.1), seed=8); arL.add(sh)
        cm = Mesh(9, jitter=0.1); cloak(cm, H('6a2a2e'), 0.5 * bulk, 0.95, 1.5, -0.14 * bulk, 'cloth', 0.08); r.add(Node('Cape', cm))
        return r
    else:
        robe, trim = H('4a3156'), H('b07a3a')
        r = humanoid(f'player_{cls}_{race}', skin, 'skin', H('5e3d52'), 'cloth1', H('3d2b46'), 'cloth1', DLEATHER, sleeve=H('4a3156'), smat='cloth1', hair=hair, sc=sc, bulk=bulk, beard=beard, robe=H('45304f'), hood=H('3a2845'), seed=6, glove=None, mh=MHB[race])
        body = [c for c in r.children if c.name == 'Body'][0]; arR = [c for c in r.children if c.name == 'ArmR'][0]; arL = [c for c in r.children if c.name == 'ArmL'][0]
        def kit(m):
            lathe(m, (0, 1.03, 0), [(0.215 * bulk, -0.02), (0.22 * bulk, -0.02), (0.22 * bulk, 0.03), (0.215 * bulk, 0.03)], trim, 'cloth1', 16, scale_z=0.7)                    # sash
            rbox(m, (0.0, 0.7, 0.2 * bulk), (0.11, 0.3, 0.015), trim, 'cloth1', 0.004, taper=0.9)                                                                                  # tabard panel
            squad(m, (0, 1.5, -0.02), (0.26 * bulk, 0.08, 0.2 * bulk), H('6a5a4a'), 'fur', seg=(16, 8), e=(0.9, 1))                                                               # fur mantle
            for k in range(5): squad(m, (-0.14 + k * 0.07, 0.99, 0.19 * bulk), (0.016, 0.03, 0.01), [GLOWC, BONE][k % 2], 'plain', seg=(6, 5))                                           # charms
            lathe(m, (0, 0.05, 0), [(0.34 * bulk, 0.0), (0.355 * bulk, 0.0), (0.355 * bulk, 0.06), (0.34 * bulk, 0.06)], trim, 'cloth1', 18, scale_z=0.9)                               # hem trim
            for k in range(8):  # ember scorch patches near hem
                a = k * 0.78; rbox(m, (math.cos(a) * 0.34 * bulk, 0.1 + (k % 3) * 0.05, math.sin(a) * 0.31 * bulk), (0.06, 0.07, 0.02), H('1c1418'), 'cloth1', 0.005, rot=(0, -math.degrees(a) + 90, 0))
        body.mesh.extend(part('k', kit).mesh)
        st = part('Weapon', lambda m: staff(m), (0.0, -0.58, 0.08), seed=7); arR.add(st); st.mesh.v = [[(p[0], p[1], p[2])] + v[1:] for v in st.mesh.v for p in [v[0]]]
        arR.add(glow_node('GlowOrb', (0.0, 0.92, 0.08), 0.075, H('ff7a2a')))
        for sx, a in ((-1, arL), (1, arR)):
            lm = Mesh(2); lathe(lm, (0, 0, 0), [(0.045 * bulk, -0.4), (0.075 * bulk, -0.5), (0.095 * bulk, -0.56), (0.0, -0.57)], robe, 'cloth1', 10); a.mesh.extend(lm)   # flared sleeve
        return r

# --------------------------------------------------------------- NPCs
def _find(r, n): return [c for c in r.children if c.name == n][0]

def npc_warden():  # veteran captain
    r = humanoid('npc_warden', SKINS['dusk'], 'skin', H('76808c'), 'metal', H('3b3f4a'), 'cloth', DLEATHER, sleeve=H('5a2f2f'), smat='cloth1', hair=H('b9b4aa'), beard=H('b9b4aa'), glove=DLEATHER, seed=11, face={'scar': True}, mh=dict(age=0.66, muscle=0.62, weight=0.55, race=(0,0,1), hair_style='short'), bulk=0.82)
    body, head, arR = _find(r, 'Body'), _find(r, 'Head'), _find(r, 'ArmR')
    pm = Mesh(2); pauldron(pm, -1, H('6c7480')); pauldron(pm, 1, H('6c7480')); r.add(Node('Pauldrons', pm))
    cm = Mesh(9, jitter=0.1); cloak(cm, H('7a2a2a'), 0.56, 1.1, 1.52, -0.16, 'cloth', 0.12); r.add(Node('Cape', cm))
    plate = Mesh(3); squad(plate, (0, 1.37, 0.02), (0.222, 0.2, 0.15), H('828b98'), 'metal', e=(0.8, 0.85), seg=(18, 10), taper=(0.9, 1.0)); body.mesh.extend(plate)
    hm = Mesh(4); helm_open(hm, H('8a929e')); head.mesh.extend(hm)
    sw = part('Weapon', lambda m: sword(m, 0.85, wear=1), (0, -0.64, 0.04)); sw.mesh.v = [[(p[0], p[1] * 0.2588 - p[2] * 0.9659, p[1] * 0.9659 + p[2] * 0.2588)] + v[1:] for v in sw.mesh.v for p in [v[0]]]; arR.add(sw)
    return r
def npc_priest():
    r = humanoid('npc_priest', SKINS['dusk'], 'skin', H('8a8a94'), 'cloth1', H('6e6e78'), 'cloth1', H('55555e'), hair=None, hood=H('84848f'), robe=H('77777f'), seed=12, face={'skin': H('c8b5a5')}, mh=dict(age=0.8, muscle=0.15, weight=0.3, race=(0,0,1)), bulk=0.8)
    body, arR = _find(r, 'Body'), _find(r, 'ArmR')
    k = Mesh(2); lathe(k, (0, 0, 0), [(0.0, 1.57), (0.15, 1.53), (0.24, 1.44), (0.25, 1.38)], H('6a6a74'), 'cloth1', 14, scale_z=0.8); body.mesh.extend(k)  # mantle
    rbox(k, (0, 0.95, 0.205), (0.05, 0.5, 0.012), H('a08a46'), 'cloth1', 0.004)
    cs = part('Censer', lambda m: (limb(m, [(0, 0, 0), (0, -0.3, 0), (0, -0.4, 0)], [0.006, 0.006, 0.006], IRON, 'metal', 5), lathe(m, (0, -0.5, 0), [(0.0, -0.06), (0.05, -0.04), (0.07, 0.04), (0.05, 0.08), (0.0, 0.08)], H('9a7a3a'), 'metal', 10)), (0.02, -0.55, 0.05)); arR.add(cs)
    arR.add(glow_node('GlowCenser', (0.02, -1.02, 0.05), 0.03, H('ff9a3c')))
    return r
def npc_smith():
    r = humanoid('npc_smith', SKINS['karrow'], 'skin', H('7a5a46'), 'leather', H('4a423c'), 'cloth', DLEATHER, sleeve=H('c0916f'), smat='skin', hair=H('b0521e'), beard=H('b0521e'), sc=0.92, bulk=1.1, glove=DLEATHER, seed=13, mh=dict(age=0.56, muscle=0.92, weight=0.72, race=(0.15,0,0.85), hair_style='short'))
    body, arR = _find(r, 'Body'), _find(r, 'ArmR')
    ap = Mesh(2); rbox(ap, (0, 1.05, 0.2), (0.34, 0.62, 0.03), DLEATHER, 'leather', 0.012, taper=0.85, round_edges=True); [rbox(ap, (sx * 0.12, 1.42, 0.17), (0.02, 0.22, 0.02), DLEATHER, 'leather', 0.004, rot=(-20, 0, sx * 10)) for sx in (-1, 1)]; body.mesh.extend(ap)
    ham = part('Hammer', lambda m: (limb(m, [(0, -0.3, 0), (0, 0.45, 0)], [0.022, 0.026], DWOOD, 'planks', 8), rbox(m, (0, 0.48, 0), (0.09, 0.1, 0.22), DSTEEL, 'metal', 0.015, round_edges=True)), (0, -0.62, 0.06)); arR.add(ham)
    return r
def npc_innkeeper():
    r = humanoid('npc_innkeeper', SKINS['dusk'], 'skin', H('8a5a50'), 'cloth1', H('6a463f'), 'cloth1', DLEATHER, hair=H('cfcac0'), sc=0.94, robe=H('6a463f'), seed=14, bulk=0.88, mh=dict(gender=0.0, age=0.62, muscle=0.35, weight=0.62, race=(0,0,1), hair_style='long'))
    body = _find(r, 'Body'); head = _find(r, 'Head')
    ap = Mesh(2); lathe(ap, (0, 0, 0), [(0.2, 1.05), (0.255, 0.8), (0.3, 0.5), (0.33, 0.25)], H('d0c8b4'), 'cloth1', 14, scale_z=0.5, phase=-0.0); body.mesh.v = body.mesh.v
    rbox(ap, (0, 0.78, 0.215), (0.36, 0.62, 0.02), H('d0c8b4'), 'cloth1', 0.01, taper=1.1, round_edges=True); body.mesh.extend(ap)
    bm = Mesh(2); squad(bm, (0, 0.2, -0.1), (0.07, 0.07, 0.07), H('cfcac0'), 'fur', seg=(8, 6)); head.mesh.extend(bm)
    return r
def npc_recruit():
    r = humanoid('npc_recruit', SKINS['dusk'], 'skin', H('76604a'), 'leather', H('4e4338'), 'cloth', DLEATHER, hair=H('c8a05a'), sc=0.84, seed=15, glove=None, bulk=0.8, mh=dict(age=0.4, muscle=0.45, weight=0.4, race=(0,0,1), hair_style='short'))
    body = _find(r, 'Body'); tb = Mesh(2); rbox(tb, (0, 1.12, 0.17), (0.3, 0.52, 0.02), H('8a3030'), 'cloth1', 0.01, round_edges=True); body.mesh.extend(tb)
    sp = part('Weapon', lambda m: (limb(m, [(0, -0.5, 0), (0, 1.2, 0)], [0.016, 0.016], DWOOD, 'planks', 7), lathe(m, (0, 1.25, 0), [(0.03, -0.06), (0.04, 0.0), (0, 0.2)], STEEL, 'metal', 6)), (0, -0.6, 0.05)); _find(r, 'ArmR').add(sp)
    return r
def npc_hushed():
    r = humanoid('npc_hushed', H('d8d8e4'), 'hollow', H('a8a8bc'), 'cloth1', H('a8a8bc'), 'cloth1', H('9a9aac'), hair=H('b8b8cc'), robe=H('a4a4b8'), seed=16, face={'skin': H('d8d8e4')}, tattered=True, bulk=0.8, mh=dict(gender=0.3, age=0.6, muscle=0.1, weight=0.2, hair_style='long'))
    cm = Mesh(2, jitter=0.1); cloak(cm, H('b8b8cc'), 0.8, 1.7, 1.62, -0.2, 'cloth', 0.3); r.add(Node('Veil', cm)); r.add(glow_node('GlowHeart', (0, 1.32, 0.17), 0.04, H('9aa8ff')))
    return r

# --------------------------------------------------------------- hostile humanoids
def _ribs(m, color=BONE, y=1.34, z=0.1, n=5, w=0.15):
    for k in range(n):
        yy = y + 0.12 - k * 0.05
        for sx in (-1, 1): limb(m, [(sx * 0.02, yy, z * 0.9), (sx * w * 0.75, yy - 0.01, z * 0.8), (sx * w, yy - 0.03, 0.02)], [0.008, 0.008, 0.007], color, 'bone', 6)
    limb(m, [(0, y + 0.15, z * 0.95), (0, y - 0.15, z * 0.95)], [0.012, 0.012], color, 'bone', 6)

def hollowed(name='hollowed', skin=H('9a9da2'), torso=H('5e5a4a'), legs=H('4a463c'), sc=1.0, hunch=0.12, seed=21, tool=None, mossy=False):
    r = humanoid(name, skin, 'hollow', torso, 'cloth1', legs, 'cloth1', H('34312b'), sleeve=skin, smat='hollow', hair=None, sc=sc, hunch=hunch, armlen=1.22, seed=seed, face={'skin': skin}, tattered=True, bulk=0.8, mh=dict(age=0.6, muscle=0.1, weight=0.05, race=(0,0,1)))
    body, head = _find(r, 'Body'), _find(r, 'Head')
    rm = Mesh(3); _ribs(rm); body.mesh.extend(rm)
    tm = Mesh(4, jitter=0.12)
    sheet(tm, lambda u, v: ((u - 0.5) * 0.42, 1.5 - v * 0.8 - 0.05 * math.sin(u * 20) * v, 0.17 + 0.04 * math.sin(u * 9 + v * 4)), 10, 6, torso, 'cloth')
    sheet(tm, lambda u, v: ((u - 0.5) * 0.4, 1.46 - v * 0.7 - 0.06 * ((u * 9) % 1.0) * v, -0.15 - 0.03 * math.sin(u * 9)), 10, 6, mul(torso, 0.8), 'cloth')
    body.mesh.extend(tm)
    for sx in (-1, 1): head.add(glow_node('GlowEye' + ('L' if sx < 0 else 'R'), (sx * 0.037, 0.09, 0.098), 0.017, H('ff6a1a')))
    hm = Mesh(4); squad(hm, (0, -0.012, 0.09), (0.032, 0.02, 0.02), H('2a1c1c'), 'plain', seg=(8, 5)); head.mesh.extend(hm)   # slack mouth
    if tool: _find(r, 'ArmR').add(part('Tool', tool, (0, -0.68, 0.1)))
    return r

def hollowed_farmer():
    def sickle(m):
        limb(m, [(0, -0.55, 0), (0, 0.55, 0)], [0.018, 0.016], DWOOD, 'planks', 7)
        for k in range(7):
            a = k / 6 * 1.5; rbox(m, (0, 0.55 + math.sin(a) * 0.17, 0.1 + (1 - math.cos(a)) * 0.2 - 0.04), (0.012, 0.06, 0.05), DSTEEL, 'metal', 0.004, rot=(math.degrees(a) * 0.6, 0, 0))
    return hollowed('hollowed', tool=sickle)

def bog_wretch():
    r = hollowed('wretch', skin=H('7c9a8c'), torso=H('3e5249'), legs=H('2b3b3a'), sc=0.98, hunch=0.24, seed=23)
    body, head = _find(r, 'Body'), _find(r, 'Head')
    mm = Mesh(5, jitter=0.15)
    for (x, y, z, s) in ((0.12, 1.55, -0.06, 0.12), (-0.14, 1.5, 0.0, 0.1), (0.0, 1.42, -0.15, 0.14), (0.18, 1.3, 0.1, 0.08), (-0.1, 1.18, 0.14, 0.09)):
        squad(mm, (x, y, z), (s * 1.3, s * 0.7, s), H('5d7a42'), 'moss', seg=(10, 6))
        for k in range(3): limb(mm, [(x + 0.02 * k, y, z), (x + 0.03 * k, y - 0.12 - 0.05 * k, z + 0.02)], [0.008, 0.002], H('4a6638'), 'moss', 5)
    body.mesh.extend(mm)
    dm = Mesh(6, jitter=0.1)
    for k, (x, z) in enumerate(((0.06, 0.18), (-0.08, 0.2), (0.15, 0.12))): limb(dm, [(x, 1.5, z), (x, 1.2 - k * 0.1, z + 0.04), (x, 0.9 - k * 0.2, z + 0.05)], [0.012, 0.01, 0.004], H('3a4f44'), 'hollow', 5)
    body.mesh.extend(dm)
    hm = Mesh(7); squad(hm, (0.06, 0.25, 0.02), (0.07, 0.04, 0.07), H('5d7a42'), 'moss', seg=(8, 6)); head.mesh.extend(hm)
    return r

def barrow_guard(name='guard', sc=1.05, big=False):
    skin = H('7e8288'); armor = H('6a7078') if not big else H('3e3a46')
    r = humanoid(name, skin, 'hollow', armor, 'metal', H('353840'), 'cloth1', H('2c2e34'), sleeve=H('4a4f58'), smat='metal', hair=None, sc=sc, bulk=0.95 if big else 0.82, hunch=0.04, seed=31 if not big else 33, face={'skin': skin}, glove=H('3a3e46'), armlen=1.1, mh=dict(age=0.6, muscle=0.85 if big else 0.6, weight=0.5, race=(0,0,1)))
    body, head, arR, arL = _find(r, 'Body'), _find(r, 'Head'), _find(r, 'ArmR'), _find(r, 'ArmL')
    bm = Mesh(2)
    squad(bm, (0, 1.37, 0.02), (0.235, 0.205, 0.155), armor, 'obsidian' if big else 'metal', e=(0.8, 0.85), seg=(18, 10), taper=(0.9, 1.0))
    for k in range(3): squad(bm, (0, 1.2 - k * 0.07, 0.01), (0.2, 0.045, 0.13), mul(armor, 0.9 - k * 0.05), 'metal', seg=(14, 6))
    _ribs(bm, H('c9c2ae'), 1.34, 0.17, 3, 0.12)
    for sx in (-1, 1): rbox(bm, (sx * 0.11, 0.86, 0.08), (0.11, 0.2, 0.03), mul(armor, 0.85), 'metal', 0.008, round_edges=True)
    body.mesh.extend(bm)
    pm = Mesh(3); pauldron(pm, -1, armor, big=1.35 if big else 1.15); pauldron(pm, 1, armor, big=1.35 if big else 1.15); r.add(Node('Pauldrons', pm))
    hm = Mesh(4)
    squad(hm, (0, 0.14, 0), (0.125, 0.125, 0.135), armor, 'metal', e=(0.85, 0.95), seg=(16, 9), cut=(0.15, 1.0))
    lathe(hm, (0, 0.03, 0), [(0.13, 0.0), (0.135, 0.0), (0.135, 0.05), (0.128, 0.06)], mul(armor, 0.8), 'metal', 16)
    rbox(hm, (0, 0.04, 0.13), (0.1, 0.1, 0.015), mul(armor, 0.8), 'metal', 0.006, round_edges=True)
    if big:
        for k in range(7):  # crown of tall black spikes
            a = (k - 3) * 0.4; limb(hm, [(math.sin(a) * 0.12, 0.23, math.cos(a) * 0.12 - 0.01), (math.sin(a) * 0.15, 0.36 + (3 - abs(k - 3)) * 0.05, math.cos(a) * 0.12 - 0.02), (math.sin(a) * 0.17, 0.46 + (3 - abs(k - 3)) * 0.07, math.cos(a) * 0.1 - 0.02)], [0.022, 0.015, 0.003], H('2a2a32'), 'obsidian', 6)
        lathe(hm, (0, 0.23, 0), [(0.13, 0.0), (0.135, 0.0), (0.135, 0.035), (0.128, 0.04)], H('c9a25a'), 'metal', 16)
    head.mesh.extend(hm)
    head.add(glow_node('GlowVisor', (0, 0.1, 0.125), 0.02, H('ff6a1a'))); head.children[-1].mesh.v = [[(p[0] * 3.5, p[1] * 0.6, p[2] * 0.5)] + v[1:] for v in head.children[-1].mesh.v for p in [v[0]]]
    swl = 1.55 if big else 1.05
    sw = part('Weapon', lambda m: sword(m, swl, H('8f959d') if not big else H('3a3a44'), wear=1, wide=0.11 if big else 0.07), (0, -0.66, 0.05)); sw.mesh.v = [[(p[0], p[1] * 0.2588 - p[2] * 0.9659, p[1] * 0.9659 + p[2] * 0.2588)] + v[1:] for v in sw.mesh.v for p in [v[0]]]; arR.add(sw)
    if not big: arL.add(part('Shield', lambda m: shield(m, 0.32, H('4a3030'), IRON), (-0.07, -0.34, 0.1)))
    cm = Mesh(9, jitter=0.12); cloak(cm, H('2e2434') if big else H('3a2e32'), 0.6 if big else 0.52, 1.2 if big else 0.95, 1.52, -0.17, 'cloth', 0.25); r.add(Node('Cape', cm))
    if big:
        for k, (x, y) in enumerate(((-0.05, 1.45), (0.08, 1.3), (-0.1, 1.15), (0.0, 1.05))):
            r.add(glow_node(f'GlowCrack{k}', (x, y, 0.19), 0.012, H('ff7a2a')))
            r.children[-1].mesh.v = [[(p[0] * 0.9, p[1] * 5.0, p[2] * 0.5)] + v[1:] for v in r.children[-1].mesh.v for p in [v[0]]]
    return r

# --------------------------------------------------------------- wolf
def wolf():
    fur, dfur, belly = H('585048'), H('3a342f'), H('8a7258')
    root = Node('wolf')
    def body(m):
        squad(m, (0, 0.62, -0.08), (0.27, 0.27, 0.5), fur, 'fur', seg=(16, 10), taper=(1.0, 0.9))                                      # torso
        squad(m, (0, 0.66, 0.34), (0.285, 0.295, 0.3), fur, 'fur', seg=(14, 9))                                                         # chest
        squad(m, (0, 0.64, -0.5), (0.22, 0.23, 0.22), fur, 'fur', seg=(12, 8))                                                          # haunch
        squad(m, (0, 0.5, 0.1), (0.2, 0.12, 0.38), belly, 'fur', seg=(12, 7))                                                           # belly
        for k in range(14):                                                                                                               # mane / ridge fur tufts
            z = 0.5 - k * 0.075; y = 0.9 - abs(z - 0.25) * 0.12
            lathe(m, (0, y, z), [(0.04, -0.05), (0.02, 0.0), (0.0, 0.1)], dfur, 'fur', 5, rot=(-35, 0, 0))
        for sx in (-1, 1):                                                                                                                # ruff tufts
            for k in range(5): lathe(m, (sx * (0.2 + 0.02 * (k % 2)), 0.66 - k * 0.04, 0.5 - k * 0.04), [(0.03, -0.04), (0.015, 0.0), (0, 0.08)], mul(fur, 1.2), 'fur', 5, rot=(60, 0, sx * -60))
        for k in range(5):                                                                                                                # exposed ribs / mange
            for sx in (-1, 1): limb(m, [(sx * 0.1, 0.7, 0.1 + k * 0.07 - 0.05), (sx * 0.26, 0.58, 0.1 + k * 0.07 - 0.05)], [0.01, 0.008], H('c4b9a0'), 'bone', 5)
        limb(m, [(0, 0.78, -0.4), (0, 0.84, -0.7)], [0.05, 0.03], dfur, 'fur', 7)
    root.add(part('Body', body, seed=3, grad=(0.1, 0.5, 0.8)))
    def head(m):
        squad(m, (0, 0.0, 0.02), (0.14, 0.14, 0.16), fur, 'fur', seg=(14, 9))                                                           # skull
        limb(m, [(0, -0.02, 0.08), (0, -0.04, 0.22), (0, -0.05, 0.34)], [0.085, 0.065, 0.04], dfur, 'fur', 9)                            # muzzle
        squad(m, (0, -0.045, 0.36), (0.03, 0.025, 0.025), H('14110f'), 'leather', seg=(8, 6))                                           # nose
        limb(m, [(0, -0.1, 0.08), (0, -0.115, 0.22), (0, -0.1, 0.33)], [0.06, 0.045, 0.025], belly, 'fur', 8)                           # lower jaw
        for sx in (-1, 1):
            for k in range(3): lathe(m, (sx * (0.03 + k * 0.018), -0.075, 0.3 - k * 0.045), [(0.007, 0.0), (0.0, 0.04)], H('e8e0cc'), 'bone', 5, rot=(180, 0, 0))   # upper fangs
            lathe(m, (sx * 0.1, 0.17, -0.04), [(0.05, -0.05), (0.03, 0.04), (0, 0.13)], dfur, 'fur', 6, rot=(-10, 0, sx * -12))          # ears
            squad(m, (sx * 0.07, 0.04, 0.11), (0.03, 0.018, 0.02), H('0c0a08'), 'plain', seg=(8, 5), rot=(0, 0, sx * -15))              # eye sockets
    root.add(part('Head', head, (0, 0.78, 0.7), seed=4))
    root.add(glow_node('GlowEyeL', (-0.065, 0.82, 0.8), 0.016, H('ff6a1a'))); root.add(glow_node('GlowEyeR', (0.065, 0.82, 0.8), 0.016, H('ff6a1a')))
    def tail(m): limb(m, [(0, 0, 0), (0, -0.1, -0.2), (0, -0.28, -0.38), (0, -0.4, -0.5)], [0.05, 0.065, 0.055, 0.02], dfur, 'fur', 8)
    root.add(part('Tail', tail, (0, 0.78, -0.7), seed=5))
    for n, x, z, fr in (('LegFL', -0.17, 0.42, 1), ('LegFR', 0.17, 0.42, 1), ('LegBL', -0.17, -0.45, 0), ('LegBR', 0.17, -0.45, 0)):
        def leg(m, fr=fr):
            if fr: limb(m, [(0, 0, 0), (0, -0.22, 0.02), (0, -0.46, 0.0)], [0.075, 0.05, 0.035], fur, 'fur', 8)
            else: limb(m, [(0, 0, 0), (0, -0.16, -0.1), (0, -0.3, 0.02), (0, -0.46, 0.0)], [0.1, 0.07, 0.04, 0.032], fur, 'fur', 8)
            squad(m, (0, -0.5, 0.04), (0.045, 0.03, 0.07), dfur, 'fur', seg=(8, 6))
            for k in (-1, 0, 1): lathe(m, (k * 0.02, -0.51, 0.11), [(0.01, 0.0), (0.0, 0.03)], H('ddd3bd'), 'bone', 4, rot=(-90, 0, 0))
        root.add(part(n, leg, (x, 0.56, z), seed=6))
    return root

from rig import humanoid_rig, wolf_rig
def _rigged(fn, hunch=0.0, armlen=1.0, bulk=1.0): return lambda: humanoid_rig(fn(), hunch, armlen, bulk)
CHARS = {}
for cls in ('warden', 'cinderweaver'):
    for race in ('dusk', 'karrow'): CHARS[f'player_{cls}_{race}'] = (lambda c=cls, r=race: humanoid_rig(player(c, r), 0.0, 1.0, 1.22 if r == 'karrow' else 1.0))
CHARS.update({'npc_warden': _rigged(npc_warden), 'npc_priest': _rigged(npc_priest), 'npc_smith': _rigged(npc_smith, 0, 1.0, 1.4), 'npc_innkeeper': _rigged(npc_innkeeper, 0, 1.0, 1.1), 'npc_recruit': _rigged(npc_recruit), 'npc_hushed': _rigged(npc_hushed),
              'wolf': lambda: wolf_rig(wolf()), 'hollowed': _rigged(hollowed_farmer, 0.12, 1.22), 'wretch': _rigged(bog_wretch, 0.24, 1.22), 'guard': _rigged(lambda: barrow_guard('guard'), 0.04, 1.1), 'orsolt': _rigged(lambda: barrow_guard('orsolt', 1.5, True), 0.04, 1.1, 1.15)})
