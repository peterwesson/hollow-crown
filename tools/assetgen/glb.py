"""Tiny low-poly model builder that writes binary glTF (.glb) with flat shading + vertex colours."""
import json, math, random, struct

def hexc(h):
    h = h.lstrip('#'); return tuple(int(h[i:i+2], 16) / 255.0 for i in (0, 2, 4))

def mul(c, f): return tuple(min(1.0, max(0.0, x * f)) for x in c)

class Mesh:
    def __init__(self, seed=1):
        self.pos, self.nrm, self.col, self.idx = [], [], [], []
        self.rng = random.Random(seed)

    ctr = None
    def tri(self, a, b, c, color, jitter=0.06):
        if self.ctr is not None:
            cx, cy, cz = [(a[i] + b[i] + c[i]) / 3 - self.ctr[i] for i in range(3)]
            ux, uy, uz = (b[i] - a[i] for i in range(3)); vx, vy, vz = (c[i] - a[i] for i in range(3))
            nx, ny, nz = uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx
            if nx * cx + ny * cy + nz * cz < 0: b, c = c, b
        ux, uy, uz = (b[i] - a[i] for i in range(3)); vx, vy, vz = (c[i] - a[i] for i in range(3))
        n = (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx)
        l = math.sqrt(sum(x * x for x in n)) or 1.0; n = tuple(x / l for x in n)
        f = 1.0 + (self.rng.random() - 0.5) * 2 * jitter
        col = mul(color, f)
        base = len(self.pos)
        for p in (a, b, c): self.pos.append(p); self.nrm.append(n); self.col.append(col)
        self.idx += [base, base + 1, base + 2]

    def quad(self, a, b, c, d, color, jitter=0.06):
        self.tri(a, b, c, color, jitter); self.tri(a, c, d, color, jitter)

    def extend(self, other, offset=(0, 0, 0)):
        base = len(self.pos)
        self.pos += [(p[0] + offset[0], p[1] + offset[1], p[2] + offset[2]) for p in other.pos]
        self.nrm += other.nrm; self.col += other.col; self.idx += [i + base for i in other.idx]

def _rot(p, rot):
    rx, ry, rz = (math.radians(a) for a in rot)
    x, y, z = p
    y, z = y * math.cos(rx) - z * math.sin(rx), y * math.sin(rx) + z * math.cos(rx)
    x, z = x * math.cos(ry) + z * math.sin(ry), -x * math.sin(ry) + z * math.cos(ry)
    x, y = x * math.cos(rz) - y * math.sin(rz), x * math.sin(rz) + y * math.cos(rz)
    return (x, y, z)

def _place(pts, c, rot): return [tuple(_rot(p, rot)[i] + c[i] for i in range(3)) for p in pts]

def box(m, c, s, color, rot=(0, 0, 0), taper=1.0, jitter=0.06):
    """Box centred at c, size s=(x,y,z). taper scales the top face."""
    m.ctr = c
    sx, sy, sz = s[0] / 2, s[1] / 2, s[2] / 2
    t = taper
    v = [(-sx, -sy, -sz), (sx, -sy, -sz), (sx, -sy, sz), (-sx, -sy, sz), (-sx * t, sy, -sz * t), (sx * t, sy, -sz * t), (sx * t, sy, sz * t), (-sx * t, sy, sz * t)]
    v = _place(v, c, rot)
    for q in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
        m.quad(v[q[0]], v[q[1]], v[q[2]], v[q[3]], color, jitter)
    m.ctr = None

def cyl(m, c, r0, r1, h, color, sides=6, rot=(0, 0, 0), cap=True, jitter=0.06, twist=0.0):
    """Frustum along Y: radius r0 at bottom, r1 at top, centred at c."""
    m.ctr = c
    bot = [(r0 * math.cos(2 * math.pi * i / sides + twist), -h / 2, r0 * math.sin(2 * math.pi * i / sides + twist)) for i in range(sides)]
    top = [(r1 * math.cos(2 * math.pi * i / sides + twist), h / 2, r1 * math.sin(2 * math.pi * i / sides + twist)) for i in range(sides)]
    bot, top = _place(bot, c, rot), _place(top, c, rot)
    for i in range(sides):
        j = (i + 1) % sides
        m.quad(bot[i], top[i], top[j], bot[j], color, jitter)
    if cap:
        cb = _place([(0, -h / 2, 0)], c, rot)[0]; ct = _place([(0, h / 2, 0)], c, rot)[0]
        for i in range(sides):
            j = (i + 1) % sides
            if r0 > 0: m.tri(cb, bot[i], bot[j], color, jitter)
            if r1 > 0: m.tri(ct, top[j], top[i], color, jitter)
    m.ctr = None

def cone(m, c, r, h, color, sides=6, rot=(0, 0, 0), jitter=0.06):
    cyl(m, c, r, 0.0, h, color, sides, rot, True, jitter)

def _ico(sub=1):
    t = (1 + 5 ** 0.5) / 2
    v = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
    v = [tuple(x / math.sqrt(sum(y * y for y in p)) for x in p) for p in v]
    f = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    for _ in range(sub):
        cache, nf = {}, []
        def mid(a, b):
            k = (min(a, b), max(a, b))
            if k not in cache:
                p = tuple((v[a][i] + v[b][i]) / 2 for i in range(3)); l = math.sqrt(sum(x * x for x in p)); v.append(tuple(x / l for x in p)); cache[k] = len(v) - 1
            return cache[k]
        for a, b, c in f:
            ab, bc, ca = mid(a, b), mid(b, c), mid(c, a); nf += [(a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca)]
        f = nf
    return v, f

def blob(m, c, s, color, sub=1, rot=(0, 0, 0), jitter=0.08, squash=None):
    """Low-poly ellipsoid centred at c with radii s=(x,y,z)."""
    v, f = _ico(sub)
    v = [(p[0] * s[0], p[1] * s[1], p[2] * s[2]) for p in v]; v = _place(v, c, rot)
    m.ctr = c
    for a, b, d in f: m.tri(v[a], v[d], v[b], color, jitter)
    m.ctr = None

def prism(m, c, s, color, rot=(0, 0, 0), jitter=0.05):
    """Gable-roof prism: length along X, base width Z, height Y."""
    sx, sy, sz = s[0] / 2, s[1] / 2, s[2] / 2
    v = [(-sx, -sy, -sz), (sx, -sy, -sz), (sx, -sy, sz), (-sx, -sy, sz), (-sx, sy, 0), (sx, sy, 0)]
    v = _place(v, c, rot); m.ctr = c
    m.quad(v[0], v[4], v[5], v[1], color, jitter); m.quad(v[2], v[5], v[4], v[3], color, jitter)
    m.tri(v[0], v[3], v[4], color, jitter); m.tri(v[1], v[5], v[2], color, jitter); m.quad(v[0], v[1], v[2], v[3], color, jitter)
    m.ctr = None

class Node:
    def __init__(self, name, mesh=None, t=(0, 0, 0), s=(1, 1, 1)):
        self.name, self.mesh, self.t, self.s, self.children = name, mesh, t, s, []
    def add(self, n): self.children.append(n); return n

def write_glb(root, path):
    bin_chunks, views, accessors, meshes, nodes = bytearray(), [], [], [], []
    def push(data, target=None):
        while len(bin_chunks) % 4: bin_chunks.append(0)
        off = len(bin_chunks); bin_chunks.extend(data); views.append({"buffer": 0, "byteOffset": off, "byteLength": len(data), **({"target": target} if target else {})}); return len(views) - 1
    def acc(view, ctype, count, typ, mn=None, mx=None):
        a = {"bufferView": view, "componentType": ctype, "count": count, "type": typ}
        if mn: a["min"], a["max"] = mn, mx
        accessors.append(a); return len(accessors) - 1
    def emit(n):
        d = {"name": n.name}
        if n.t != (0, 0, 0): d["translation"] = list(n.t)
        if n.s != (1, 1, 1): d["scale"] = list(n.s)
        if n.mesh and n.mesh.idx:
            m = n.mesh; P = [x for p in m.pos for x in p]
            pa = acc(push(struct.pack(f'<{len(P)}f', *P), 34962), 5126, len(m.pos), 'VEC3', [min(p[i] for p in m.pos) for i in range(3)], [max(p[i] for p in m.pos) for i in range(3)])
            N = [x for p in m.nrm for x in p]; na = acc(push(struct.pack(f'<{len(N)}f', *N), 34962), 5126, len(m.nrm), 'VEC3')
            Cc = [x for c in m.col for x in (*(max(0.0, min(1.0, ch)) ** 1.7 for ch in c), 1.0)]; ca = acc(push(struct.pack(f'<{len(Cc)}f', *Cc), 34962), 5126, len(m.col), 'VEC4')
            ia = acc(push(struct.pack(f'<{len(m.idx)}I', *m.idx), 34963), 5125, len(m.idx), 'SCALAR')
            meshes.append({"primitives": [{"attributes": {"POSITION": pa, "NORMAL": na, "COLOR_0": ca}, "indices": ia, "material": 0}]}); d["mesh"] = len(meshes) - 1
        idx = len(nodes); nodes.append(d)
        kids = [emit(c) for c in n.children]
        if kids: d["children"] = kids
        return idx
    r = emit(root)
    doc = {"asset": {"version": "2.0", "generator": "hollow-assetgen"}, "scene": 0, "scenes": [{"nodes": [r]}], "nodes": nodes, "meshes": meshes,
           "materials": [{"name": "vcol", "pbrMetallicRoughness": {"baseColorFactor": [1, 1, 1, 1], "metallicFactor": 0.0, "roughnessFactor": 0.95}}],
           "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": len(bin_chunks)}]}
    js = json.dumps(doc, separators=(',', ':')).encode();
    while len(js) % 4: js += b' '
    while len(bin_chunks) % 4: bin_chunks.append(0)
    total = 12 + 8 + len(js) + 8 + len(bin_chunks)
    with open(path, 'wb') as f:
        f.write(struct.pack('<III', 0x46546C67, 2, total)); f.write(struct.pack('<II', len(js), 0x4E4F534A)); f.write(js)
        f.write(struct.pack('<II', len(bin_chunks), 0x004E4942)); f.write(bytes(bin_chunks))
