"""MakeHuman (CC0 assets, https://github.com/makehumancommunity/makehuman) base mesh loader, macro/detail morphing, skeleton and skin weights.
Source data is expected in tools/assetgen/ext/makehuman (see fetch_makehuman.py). Units: MakeHuman uses decimetres; everything here is returned in metres."""
import json, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
MH = os.path.join(HERE, 'ext', 'makehuman')
N_BODY = 13380

_base = None
def base():
    """-> (verts[19158,3] float64 (decimetres), uv[nvt,2], body_faces [[(v,vt),...]] (tris), eye/other groups ignored)"""
    global _base
    if _base: return _base
    V, VT, F, grp = [], [], [], None
    for l in open(os.path.join(MH, 'base.obj')):
        if l.startswith('v '): V.append([float(x) for x in l.split()[1:4]])
        elif l.startswith('vt '): VT.append([float(x) for x in l.split()[1:3]])
        elif l.startswith('g '): grp = l.split()[1]
        elif l.startswith('f ') and grp == 'body':
            c = [tuple(int(i) - 1 for i in p.split('/')[:2]) for p in l.split()[1:]]
            for k in range(1, len(c) - 1): F.append([c[0], c[k], c[k + 1]])
    _base = (np.array(V), np.array(VT), F); return _base

_tcache = {}
def target(rel):
    if rel in _tcache: return _tcache[rel]
    idx, d = [], []
    for l in open(os.path.join(MH, 'targets', rel)):
        if l.startswith('#') or not l.strip(): continue
        p = l.split(); idx.append(int(p[0])); d.append([float(p[1]), float(p[2]), float(p[3])])
    _tcache[rel] = (np.array(idx, dtype=int), np.array(d).reshape(-1, 3)); return _tcache[rel]

def _tri(x, lo, mid, hi):
    """weights for min/avg/max style modifiers from x in [0,1]"""
    if x < 0.5: return (1 - 2 * x, 2 * x, 0.0)
    return (0.0, 1 - 2 * (x - 0.5), 2 * (x - 0.5))

def body_verts(gender=0.5, age=0.5, muscle=0.5, weight=0.5, race=(1 / 3, 1 / 3, 1 / 3), detail=None):
    """gender 0=female 1=male; age 0.5=25y, 1=90y; muscle/weight 0..1. race=(african, asian, caucasian). detail: {target path: amount}."""
    V = base()[0].copy()
    gw = {'male': gender, 'female': 1 - gender}
    if age < 0.1875: aw = {'baby': 1 - age / 0.1875, 'child': age / 0.1875}
    elif age < 0.5: aw = {'child': 1 - (age - 0.1875) / 0.3125, 'young': (age - 0.1875) / 0.3125}
    else: aw = {'young': 1 - (age - 0.5) / 0.5, 'old': (age - 0.5) / 0.5}
    mw = dict(zip(('minmuscle', 'averagemuscle', 'maxmuscle'), _tri(muscle, 0, 0.5, 1)))
    ww = dict(zip(('minweight', 'averageweight', 'maxweight'), _tri(weight, 0, 0.5, 1)))
    for g, a, m, w in ((g, a, m, w) for g in gw for a in aw for m in mw for w in ww):
        k = gw[g] * aw[a] * mw[m] * ww[w]
        if k > 1e-4: i, d = target(f'macrodetails/universal-{g}-{a}-{m}-{w}.target'); V[i] += d * k
    for r, rw in zip(('african', 'asian', 'caucasian'), race):
        for g in gw:
            for a in aw:
                k = rw * gw[g] * aw[a]
                if k > 1e-4: i, d = target(f'macrodetails/{r}-{g}-{a}.target'); V[i] += d * k
    for t, amt in (detail or {}).items():
        i, d = target(t); V[i] += d * amt
    return V

_skel = None
def skeleton():
    global _skel
    if _skel: return _skel
    s = json.load(open(os.path.join(MH, 'default.mhskel'))); w = json.load(open(os.path.join(MH, 'default_weights.mhw')))['weights']
    _skel = (s, w); return _skel

def joint(V, name):
    s = skeleton()[0]; return V[s['joints'][name]].mean(axis=0)
def bone_head(V, bone): return joint(V, skeleton()[0]['bones'][bone]['head'])
def bone_tail(V, bone): return joint(V, skeleton()[0]['bones'][bone]['tail'])

# --- merge MakeHuman's ~160 bones into the game rig bones
SW = {'L': 'R', 'R': 'L', '': ''}   # the game rig's L/R are mirrored relative to MakeHuman (+x is the game's R)
def game_bone(mhb):
    side = SW[mhb[-1]] if mhb.endswith(('.L', '.R')) else ''
    n = mhb[:-2] if mhb.endswith(('.L', '.R')) else mhb
    if n in ('root', 'spine05') or n.startswith('pelvis') or n.startswith('breast') and False: return 'Hips'
    if n in ('spine04', 'spine03'): return 'Spine'
    if n in ('spine02', 'spine01', 'neck01') or n.startswith(('clavicle', 'shoulder', 'breast')): return 'Chest'
    if n == 'neck02': return ('Chest', 'Head')
    if n.startswith('upperarm'): return 'Arm' + side
    if n.startswith('lowerarm'): return 'Fore' + side
    if n.startswith(('wrist', 'metacarpal', 'finger')): return 'Hand' + side
    if n.startswith('upperleg'): return 'Leg' + side
    if n.startswith('lowerleg'): return 'Shin' + side
    if n.startswith(('foot', 'toe')): return 'Foot' + side
    return 'Head'   # neck03, head, jaw, eyes, face muscles, tongue ...

def game_weights(nverts=N_BODY):
    """-> list per vertex of dict game_bone -> weight (normalised)"""
    W = [dict() for _ in range(nverts)]
    for b, lst in skeleton()[1].items():
        g = game_bone(b)
        for vi, w in lst:
            if vi >= nverts: continue
            if isinstance(g, tuple):
                for gg in g: W[vi][gg] = W[vi].get(gg, 0) + w * 0.5
            else: W[vi][g] = W[vi].get(g, 0) + w
    for d in W:
        t = sum(d.values()) or 1.0
        for k in d: d[k] /= t
    return W

def rot_between(a, b):
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); v = np.cross(a, b); c = float(np.dot(a, b)); s = np.linalg.norm(v)
    if s < 1e-9: return np.eye(3) if c > 0 else -np.eye(3)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + k + k @ k * ((1 - c) / (s * s))

def pose_arms_down(V, W, lean=0.0):
    """Rotate the arms from MakeHuman's A-pose to hang straight down (skinned with the merged weights). V metres. Returns new V (all verts)."""
    out = V.copy(); n = N_BODY
    trans = {}
    down = np.array([0.0, -1.0, lean]); down /= np.linalg.norm(down)
    for s in 'LR':
        sh = bone_head(V, f'upperarm01.{s}'); el = bone_head(V, f'lowerarm01.{s}'); wr = bone_head(V, f'wrist.{s}'); tip = bone_tail(V, f'metacarpal3.{s}') if False else None
        l1 = np.linalg.norm(el - sh); l2 = np.linalg.norm(wr - el)
        R1 = rot_between(el - sh, down); el2 = sh + down * l1
        R2 = rot_between(wr - el, down); wr2 = el2 + down * l2
        g = SW[s]; trans['Arm' + g] = (sh, sh, R1); trans['Fore' + g] = (el, el2, R2); trans['Hand' + g] = (wr, wr2, R2)
    joints = {}
    for g in 'LR': joints['Arm' + g] = trans['Arm' + g][1]; joints['Fore' + g] = trans['Fore' + g][1]; joints['Hand' + g] = trans['Hand' + g][1]
    for i in range(n):
        acc = np.zeros(3); tw = 0.0; p = V[i]
        for b, w in W[i].items():
            if b in trans: h, h2, R = trans[b]; acc += w * (h2 + R @ (p - h))
            else: acc += w * p
        out[i] = acc
    return out, joints
