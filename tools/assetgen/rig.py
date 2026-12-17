"""Skeleton + skin-weight generation. Converts the part-based character hierarchy into a skinned rig:
every body part becomes a skinned mesh (model space) weighted to bones with smooth blends at the joints;
props (weapon, shield, glow nodes) are parented to bone nodes."""
import math
from glb import Node, Mesh

def sstep(a, b, x):
    if a == b: return 1.0 if x >= a else 0.0
    t = min(1.0, max(0.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)

def chain(s, bones, edges):
    """Blend along a chain of bones by scalar s. edges[i] = (lo, hi) transition between bones[i] and bones[i+1]."""
    w = {b: 0.0 for b in bones}; rem = 1.0
    for i in range(len(bones) - 1):
        t = sstep(edges[i][0], edges[i][1], s)
        w[bones[i]] += rem * (1 - t); rem *= t
    w[bones[-1]] += rem
    return [(b, x) for b, x in w.items() if x > 1e-4]

class Skel:
    def __init__(self): self.bones = {}; self.order = []
    def add(self, name, parent, world):
        self.bones[name] = (parent, world); self.order.append(name)
    def build(self, root):
        nodes = {}
        for name in self.order:
            parent, w = self.bones[name]; pw = self.bones[parent][1] if parent else (0, 0, 0)
            n = Node(name, None, (w[0] - pw[0], w[1] - pw[1], w[2] - pw[2])); n.joint = True; nodes[name] = n
            (nodes[parent] if parent else root).add(n)
        return nodes
    def world(self, name): return self.bones[name][1]

def _walk(n, off, out):
    w = (off[0] + n.t[0], off[1] + n.t[1], off[2] + n.t[2]); out.append((n, w))
    for c in n.children: _walk(c, w, out)

def _sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])

def humanoid_rig(old, hunch=0.0, armlen=1.0, bulk=1.0):
    mhd = getattr(old, 'mh', None)
    """old: root Node from humanoid()+equipment. Returns new root (same name/scale) with skeleton and skinned parts."""
    L = armlen; b = bulk
    root = Node(old.name, None, old.t, old.s)
    sk = Skel()
    if mhd:
        J = mhd['J']
        sk.add('Hips', None, J['Hips']); sk.add('Spine', 'Hips', J['Spine']); sk.add('Chest', 'Spine', J['Chest'])
        sk.add('Head', 'Chest', J['Head']); sk.add('Cape', 'Chest', (0, 1.5, J['Chest'][2] - 0.19))
        for s in 'LR':
            sk.add('Arm' + s, 'Chest', J['Arm' + s]); sk.add('Fore' + s, 'Arm' + s, J['Fore' + s]); sk.add('Hand' + s, 'Fore' + s, J['Hand' + s])
            sk.add('Leg' + s, 'Hips', J['Leg' + s]); sk.add('Shin' + s, 'Leg' + s, J['Shin' + s]); sk.add('Foot' + s, 'Shin' + s, J['Foot' + s])
    else:
        sk.add('Hips', None, (0, 0.95, 0)); sk.add('Spine', 'Hips', (0, 1.06, 0)); sk.add('Chest', 'Spine', (0, 1.30, 0.0))
        sk.add('Head', 'Chest', (0, 1.58, hunch * 0.15)); sk.add('Cape', 'Chest', (0, 1.5, -0.16))
        for s, sx in (('L', -1), ('R', 1)):
            a = (sx * 0.27 * b, 1.49, 0.0)
            sk.add('Arm' + s, 'Chest', a); sk.add('Fore' + s, 'Arm' + s, (a[0], a[1] - 0.3 * L, a[2] + 0.01)); sk.add('Hand' + s, 'Fore' + s, (a[0], a[1] - 0.58 * L, a[2] + 0.03))
            l = (sx * 0.095 * b, 0.95, 0.0)
            sk.add('Leg' + s, 'Hips', l); sk.add('Shin' + s, 'Leg' + s, (l[0], l[1] - 0.46, l[2] + 0.015)); sk.add('Foot' + s, 'Shin' + s, (l[0], l[1] - 0.88, l[2] + 0.0))
    nodes = sk.build(root)
    items = []; _walk(old, (0, 0, 0), items)
    wmap = {id(n): w for n, w in items}
    skinned_children = []

    def body_w(p):
        y = p[1]
        if y > 1.46: return chain(y, ['Chest', 'Head'], [(1.50, 1.60)])
        return chain(y, ['Hips', 'Spine', 'Chest'], [(0.96, 1.08), (1.16, 1.32)])
    def head_w(p): return [('Head', 1.0)]
    def arm_w(side):
        def f(p):
            s = 1.49 - p[1]
            return chain(s, ['Arm' + side, 'Fore' + side, 'Hand' + side], [(0.3 * L - 0.045, 0.3 * L + 0.045), (0.58 * L - 0.02, 0.58 * L + 0.02)])
        return f
    def leg_w(side):
        def f(p):
            s = 0.95 - p[1]
            return chain(s, ['Leg' + side, 'Shin' + side, 'Foot' + side], [(0.46 - 0.06, 0.46 + 0.06), (0.83, 0.9)])
        return f
    def paul_w(p):
        side = 'L' if p[0] < 0 else 'R'; return [('Chest', 0.5), ('Arm' + side, 0.5)]
    def cape_w(p):
        s = (1.52 - p[1])
        if s < 0.0: return [('Chest', 1.0)]
        return chain(s, ['Chest', 'Cape'], [(0.03, 0.4)])

    attach = {'Weapon': 'HandR', 'Tool': 'HandR', 'Hammer': 'HandR', 'Censer': 'HandR', 'Shield': 'ForeL', 'GlowOrb': 'HandR', 'GlowCenser': 'HandR', 'GlowHeart': 'Chest', 'GlowVisor': 'Head'}
    for n, w in items:
        if n is old: continue
        nm = n.name
        base = nm.rstrip('LR') if nm.startswith(('Arm', 'Leg')) else nm
        if nm.startswith('Glow'):
            bone = attach.get(nm, 'Head' if nm.startswith('GlowEye') else 'Chest')
        elif nm in attach: bone = attach[nm]
        else: bone = None
        if bone:   # rigid prop on a bone: keep as child of the bone node with local offset
            rel = _sub(w, sk.world(bone))
            n2 = Node(nm, n.mesh, rel, n.s)
            nodes[bone].add(n2); continue
        if n.mesh is None or not n.mesh.f: continue
        m = n.mesh; m.translate(w)
        if nm == 'Body': fn = body_w
        elif nm == 'Head': fn = head_w
        elif nm in ('ArmL', 'ArmR'): fn = arm_w(nm[-1])
        elif nm in ('LegL', 'LegR'): fn = leg_w(nm[-1])
        elif nm == 'Pauldrons': fn = paul_w
        elif nm in ('Cape', 'Veil'): fn = cape_w
        else: fn = lambda p: [('Chest', 1.0)]
        m.set_weights(fn); sn = Node(nm + 'Mesh', m); sn.skinned = True; skinned_children.append(sn)
    if mhd:
        for nm, m in mhd['meshes']:
            sn = Node('MH' + nm, m); sn.skinned = True; skinned_children.append(sn)
    # children of props (e.g. glow nodes under Weapon) were carried along; nested old nodes with their own meshes under attached props are already handled
    for sn in skinned_children: root.add(sn)
    return root

def wolf_rig(old):
    root = Node(old.name, None, old.t, old.s); sk = Skel()
    sk.add('Pelvis', None, (0, 0.62, -0.45)); sk.add('Spine', 'Pelvis', (0, 0.64, -0.05)); sk.add('Chest', 'Spine', (0, 0.66, 0.32))
    sk.add('Neck', 'Chest', (0, 0.74, 0.55)); sk.add('Head', 'Neck', (0, 0.78, 0.7)); sk.add('Jaw', 'Head', (0, 0.7, 0.76))
    sk.add('Tail1', 'Pelvis', (0, 0.78, -0.7)); sk.add('Tail2', 'Tail1', (0, 0.68, -0.92)); sk.add('Tail3', 'Tail2', (0, 0.52, -1.1))
    for n, x, z, fr, par in (('FL', -0.17, 0.42, 1, 'Chest'), ('FR', 0.17, 0.42, 1, 'Chest'), ('BL', -0.17, -0.45, 0, 'Pelvis'), ('BR', 0.17, -0.45, 0, 'Pelvis')):
        sk.add('Up' + n, par, (x, 0.56, z)); sk.add('Lo' + n, 'Up' + n, (x, 0.56 - (0.24 if fr else 0.28), z + (0.01 if fr else -0.04))); sk.add('Paw' + n, 'Lo' + n, (x, 0.56 - 0.47, z + 0.02))
    nodes = sk.build(root)
    items = []; _walk(old, (0, 0, 0), items)
    out = []
    for n, w in items:
        if n is old: continue
        nm = n.name
        if nm.startswith('Glow'):
            rel = _sub(w, sk.world('Head')); n2 = Node(nm, n.mesh, rel, n.s); nodes['Head'].add(n2); continue
        if n.mesh is None or not n.mesh.f: continue
        m = n.mesh; m.translate(w)
        if nm == 'Body':
            def fn(p):
                z = p[2]
                return chain(-z, ['Chest', 'Spine', 'Pelvis'], [(-0.3, -0.1), (0.15, 0.35)])
        elif nm == 'Head':
            hw = sk.world('Head')
            def fn(p, hw=hw):
                yl = p[1] - hw[1]; z = p[2] - hw[2]
                j = sstep(-0.06, -0.09, yl) * sstep(0.0, 0.1, z)
                return [('Head', 1 - j), ('Jaw', j)] if j > 0.01 else [('Head', 1.0)]
        elif nm == 'Tail':
            def fn(p): return chain(-p[2], ['Tail1', 'Tail2', 'Tail3'], [(0.78, 0.95), (1.05, 1.2)])
        elif nm.startswith('Leg'):
            tag = nm[3:]; fr = tag.startswith('F')
            def fn(p, tag=tag, fr=fr):
                s = 0.56 - p[1]
                return chain(s, ['Up' + tag, 'Lo' + tag, 'Paw' + tag], [((0.24 if fr else 0.28) - 0.05, (0.24 if fr else 0.28) + 0.05), (0.43, 0.5)])
        else: fn = lambda p: [('Chest', 1.0)]
        m.set_weights(fn); sn = Node(nm + 'Mesh', m); sn.skinned = True; out.append(sn)
    for sn in out: root.add(sn)
    return root
