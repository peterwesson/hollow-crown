"""Model builder v2: indexed smooth/flat geometry with UVs, per-vertex colour tint, textured PBR materials, binary glTF out.

Primitives: rbox (rounded/chamfered box), squad (superquadric ellipsoid/capsule), lathe (surface of revolution),
tube (swept circle along a path), sheet (free-form grid), plus displace() for organic noise.
"""
import json, math, struct, random

def hexc(h):
    h = h.lstrip('#'); return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))
def mul(c, f): return tuple(min(1.0, max(0.0, x * f)) for x in c)
def mix(a, b, t): return tuple(a[i] * (1 - t) + b[i] * t for i in range(3))

# name: (texture, tile size in metres, roughness, metallic, normal scale, double sided)
MATS = {
    'plain': (None, 1, 0.9, 0.0, 1, False),
    'stone': ('stone', 1.6, 0.95, 0.0, 1.0, False), 'ashlar': ('ashlar', 2.0, 0.92, 0.0, 1.0, False), 'plaster': ('plaster', 2.4, 0.95, 0.0, 0.8, False),
    'planks': ('planks', 1.2, 0.85, 0.0, 1.0, False), 'bark': ('bark', 1.3, 0.95, 0.0, 1.2, False), 'shingles': ('shingles', 2.0, 0.9, 0.0, 1.0, False),
    'thatch': ('thatch', 1.5, 1.0, 0.0, 1.0, False), 'cloth': ('cloth', 0.45, 0.95, 0.0, 0.7, True), 'cloth1': ('cloth', 0.45, 0.95, 0.0, 0.7, False),
    'leather': ('leather', 0.4, 0.62, 0.0, 0.8, False), 'metal': ('metal', 0.7, 0.42, 0.4, 0.8, False), 'skin': ('skin', 0.5, 0.62, 0.0, 0.4, False),
    'bone': ('bone', 0.6, 0.7, 0.0, 0.9, False), 'fur': ('fur', 0.5, 0.9, 0.0, 0.8, False), 'hollow': ('hollowskin', 0.6, 0.85, 0.0, 1.0, False),
    'obsidian': ('obsidian', 0.8, 0.35, 0.1, 1.0, False), 'ground': ('g_ash', 2.0, 1.0, 0.0, 1.0, False), 'moss': ('g_moss', 1.2, 1.0, 0.0, 1.0, False),
    'glow': (None, 1, 1.0, 0.0, 1, False),
}

def _hash3(x, y, z):
    return (math.sin(x * 12.9898 + y * 78.233 + z * 37.719) * 43758.5453) % 1.0
def vnoise(x, y, z):
    xi, yi, zi = math.floor(x), math.floor(y), math.floor(z); fx, fy, fz = x - xi, y - yi, z - zi
    fx, fy, fz = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy), fz * fz * (3 - 2 * fz)
    def l(a, b, t): return a + (b - a) * t
    return l(l(l(_hash3(xi, yi, zi), _hash3(xi + 1, yi, zi), fx), l(_hash3(xi, yi + 1, zi), _hash3(xi + 1, yi + 1, zi), fx), fy),
             l(l(_hash3(xi, yi, zi + 1), _hash3(xi + 1, yi, zi + 1), fx), l(_hash3(xi, yi + 1, zi + 1), _hash3(xi + 1, yi + 1, zi + 1), fx), fy), fz)
def fbm3(x, y, z, o=3):
    t, a, f = 0.0, 1.0, 1.0; s = 0
    for _ in range(o): t += a * vnoise(x * f, y * f, z * f); s += a; a *= 0.5; f *= 2.03
    return t / s

def _rot(p, rot):
    if rot == (0, 0, 0): return p
    rx, ry, rz = (math.radians(a) for a in rot); x, y, z = p
    y, z = y * math.cos(rx) - z * math.sin(rx), y * math.sin(rx) + z * math.cos(rx)
    x, z = x * math.cos(ry) + z * math.sin(ry), -x * math.sin(ry) + z * math.cos(ry)
    x, y = x * math.cos(rz) - y * math.sin(rz), x * math.sin(rz) + y * math.cos(rz)
    return (x, y, z)

class Mesh:
    def __init__(self, seed=1, grad=None, jitter=0.07):
        self.v = []      # [pos, uv, col, mat, pid, nrm|None]
        self.f = []      # (a,b,c,pid)
        self.prims = []  # dict(flat, outward)
        self.seed = seed; self.grad = grad; self.jitter = jitter

    def _prim(self, flat=False, outward=True):
        self.prims.append({'flat': flat, 'outward': outward}); return len(self.prims) - 1

    def add_grid(self, pts, nu, nv, wrap_u, mat, color, tile=None, uvoff=(0, 0), outward=True, uvscale=1.0):
        """pts[j*(nu+1)+i] positions for a (nu+1) x (nv+1) grid; wrap_u means the last column duplicates the first for UV."""
        pid = self._prim(False, outward); base = len(self.v)
        tl = tile or MATS[mat][1]
        # physical extents for UVs
        def dist(a, b): return math.dist(a, b)
        jm = nv // 2
        row = [pts[jm * (nu + 1) + i] for i in range(nu + 1)]
        U = sum(dist(row[i], row[i + 1]) for i in range(nu));
        U = max(U, max(sum(dist(pts[j * (nu + 1) + i], pts[j * (nu + 1) + i + 1]) for i in range(nu)) for j in range(0, nv + 1)))
        col0 = [pts[j * (nu + 1) + nu // 2] for j in range(nv + 1)]
        V = sum(dist(col0[j], col0[j + 1]) for j in range(nv))
        un = max(1, round(U / tl * uvscale)) if wrap_u else U / tl * uvscale
        vn = V / tl * uvscale
        for j in range(nv + 1):
            for i in range(nu + 1):
                p = pts[j * (nu + 1) + i]
                self.v.append([p, (uvoff[0] + i / nu * un, uvoff[1] + j / nv * vn), color, mat, pid, None])
        for j in range(nv):
            for i in range(nu):
                a = base + j * (nu + 1) + i; b = a + 1; c = a + nu + 1; d = c + 1
                if self.v[a][0] != self.v[c][0] or self.v[a][0] != self.v[b][0]:  # skip degenerate (poles)
                    if math.dist(self.v[a][0], self.v[b][0]) > 1e-7 and math.dist(self.v[a][0], self.v[c][0]) > 1e-7 and math.dist(self.v[b][0], self.v[c][0]) > 1e-7: self.f.append((a, c, b, pid))
                if math.dist(self.v[b][0], self.v[d][0]) > 1e-7 and math.dist(self.v[c][0], self.v[d][0]) > 1e-7 and math.dist(self.v[b][0], self.v[c][0]) > 1e-7: self.f.append((b, c, d, pid))
        return pid

    def add_flat_quad(self, p4, mat, color, uv4=None, tile=None):
        pid = self._prim(True, False); base = len(self.v)
        uv4 = uv4 or ((0, 0), (1, 0), (1, 1), (0, 1))
        for p, uv in zip(p4, uv4): self.v.append([p, uv, color, mat, pid, None])
        self.f.append((base, base + 1, base + 2, pid)); self.f.append((base, base + 2, base + 3, pid))

    def extend(self, o, offset=(0, 0, 0)):
        vb = len(self.v); pb = len(self.prims)
        for p, uv, c, m, pid, n in o.v: self.v.append([(p[0] + offset[0], p[1] + offset[1], p[2] + offset[2]), uv, c, m, pid + pb, n])
        self.f += [(a + vb, b + vb, c + vb, pid + pb) for a, b, c, pid in o.f]; self.prims += o.prims

    def displace(self, fn):
        for v in self.v: v[0] = fn(v[0])

    def translate(self, d):
        for v in self.v: v[0] = (v[0][0] + d[0], v[0][1] + d[1], v[0][2] + d[2])

    def set_weights(self, fn):
        """fn(pos) -> [(bone_name, weight), ...]; stored parallel to the vertex list."""
        self.w = [fn(v[0]) for v in self.v]

    # -------- finalisation --------
    def finalize(self):
        nrm = [[0.0, 0.0, 0.0] for _ in self.v]; key = {}
        # outward fix per primitive
        by_prim = {}
        for fc in self.f: by_prim.setdefault(fc[3], []).append(fc)
        flip = set()
        for pid, fcs in by_prim.items():
            if not self.prims[pid]['outward']: continue
            pts = [self.v[i][0] for a, b, c, _ in fcs for i in (a, b, c)]
            cx = sum(p[0] for p in pts) / len(pts); cy = sum(p[1] for p in pts) / len(pts); cz = sum(p[2] for p in pts) / len(pts)
            s = 0.0
            for a, b, c, _ in fcs:
                pa, pb, pc = self.v[a][0], self.v[b][0], self.v[c][0]
                n = _cross(_sub(pb, pa), _sub(pc, pa)); g = ((pa[0] + pb[0] + pc[0]) / 3 - cx, (pa[1] + pb[1] + pc[1]) / 3 - cy, (pa[2] + pb[2] + pc[2]) / 3 - cz)
                s += n[0] * g[0] + n[1] * g[1] + n[2] * g[2]
            if s < 0: flip.add(pid)
        faces = []
        for a, b, c, pid in self.f:
            if pid in flip: b, c = c, b
            faces.append((a, b, c, pid))
        self.f = faces
        for a, b, c, pid in faces:
            pa, pb, pc = self.v[a][0], self.v[b][0], self.v[c][0]
            n = _cross(_sub(pb, pa), _sub(pc, pa))
            for i in (a, b, c):
                if self.prims[pid]['flat']: k = i
                else:
                    p = self.v[i][0]; k = (pid, round(p[0] * 4000), round(p[1] * 4000), round(p[2] * 4000))
                    k = key.setdefault(k, i)
                nrm[k][0] += n[0]; nrm[k][1] += n[1]; nrm[k][2] += n[2]
        out = []
        for i, (p, uv, col, mat, pid, _) in enumerate(self.v):
            if self.prims[pid]['flat']: k = i
            else: k = key.get((pid, round(p[0] * 4000), round(p[1] * 4000), round(p[2] * 4000)), i)
            n = nrm[k]; l = math.sqrt(n[0] ** 2 + n[1] ** 2 + n[2] ** 2) or 1.0
            out.append((n[0] / l, n[1] / l, n[2] / l))
        # colour: jitter noise + vertical gradient (fake AO)
        cols = []
        for (p, uv, col, mat, pid, _) in self.v:
            f = 1.0 + (fbm3(p[0] * 2.3 + self.seed, p[1] * 2.3, p[2] * 2.3, 2) - 0.5) * 2 * self.jitter
            if self.grad:
                y0, y1, k = self.grad; t = max(0.0, min(1.0, (p[1] - y0) / (y1 - y0))); f *= k + (1 - k) * t * t * (3 - 2 * t)
            cols.append(tuple(max(0.0, min(1.0, ch * f)) for ch in col))
        return out, cols

def _sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def _cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def _norm(a): l = math.sqrt(a[0] ** 2 + a[1] ** 2 + a[2] ** 2) or 1.0; return (a[0] / l, a[1] / l, a[2] / l)
def _xf(p, c, rot): q = _rot(p, rot); return (q[0] + c[0], q[1] + c[1], q[2] + c[2])

# ---------------- primitives ----------------
def rbox(m, c, s, color, mat='plain', r=0.02, rot=(0, 0, 0), taper=1.0, round_edges=False, taper_z=None, uvscale=1.0, shear=(0, 0)):
    """Rounded / chamfered box centred at c with size s. taper scales the top face (x and z); shear shifts the top (x, z)."""
    hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2; r = min(r, hx * 0.98, hy * 0.98, hz * 0.98)
    def coords(h):
        if round_edges and h - r > 0.0005: return [-h, -h + r * 0.5, -h + r, 0.0, h - r, h - r * 0.5, h]
        return [-h, -h + r, h - r, h] if h - r > 0.0005 else [-h, 0.0, h]
    cx, cy, cz = coords(hx), coords(hy), coords(hz)
    tz = taper if taper_z is None else taper_z
    def surf(p):
        inner = (max(-hx + r, min(hx - r, p[0])), max(-hy + r, min(hy - r, p[1])), max(-hz + r, min(hz - r, p[2])))
        d = _sub(p, inner); l = math.sqrt(d[0] ** 2 + d[1] ** 2 + d[2] ** 2)
        q = (inner[0] + d[0] / l * r, inner[1] + d[1] / l * r, inner[2] + d[2] / l * r) if l > 1e-9 else inner
        t = (q[1] + hy) / (2 * hy); k = 1 + (taper - 1) * t; kz = 1 + (tz - 1) * t
        return (q[0] * k + shear[0] * t, q[1], q[2] * kz + shear[1] * t)
    tl = MATS[mat][1] / uvscale; pid = m._prim(False, True); base = len(m.v)
    faces = (('x+', 1), ('x-', -1), ('y+', 1), ('y-', -1), ('z+', 1), ('z-', -1))
    for fi, (name, sg) in enumerate(faces):
        axis = 'xyz'.index(name[0]); h = (hx, hy, hz)
        a1, a2 = [a for a in range(3) if a != axis]; g1 = (cx, cy, cz)[a1]; g2 = (cx, cy, cz)[a2]
        n1, n2 = len(g1) - 1, len(g2) - 1; fb = len(m.v)
        for j, v2 in enumerate(g2):
            for i, v1 in enumerate(g1):
                p = [0.0, 0.0, 0.0]; p[axis] = sg * h[axis]; p[a1] = v1; p[a2] = v2
                P = surf(tuple(p)); m.v.append([_xf(P, c, rot), ((v1 + h[a1]) / tl + fi * 0.37, (v2 + h[a2]) / tl + fi * 0.21), color, mat, pid, None])
        for j in range(n2):
            for i in range(n1):
                a = fb + j * (n1 + 1) + i; b = a + 1; cc = a + n1 + 1; d = cc + 1
                m.f.append((a, cc, b, pid)); m.f.append((b, cc, d, pid))
    # rbox faces overlap in position along edges; weld handles smooth normals within pid

def squad(m, c, r, color, mat='plain', e=(1.0, 1.0), seg=(14, 9), rot=(0, 0, 0), taper=None, bend=None, uvscale=1.0, cut=(0.0, 1.0)):
    """Superquadric: e=(1,1) ellipsoid, small e -> box-like. r=(rx,ry,rz). taper=(bottom_scale, top_scale) in xz. cut=(v0,v1) fraction of pole-to-pole."""
    nu, nv = seg
    def sp(a, ex): s = math.sin(a) if a == a else 0; return math.copysign(abs(s) ** ex, s)
    def cp(a, ex): s = math.cos(a); return math.copysign(abs(s) ** ex, s)
    pts = []
    for j in range(nv + 1):
        v = -math.pi / 2 + math.pi * (cut[0] + (cut[1] - cut[0]) * j / nv)
        for i in range(nu + 1):
            u = 2 * math.pi * i / nu
            x = cp(v, e[0]) * cp(u, e[1]); z = cp(v, e[0]) * sp(u, e[1]); y = sp(v, e[0])
            px, py, pz = x * r[0], y * r[1], z * r[2]
            if taper: t = (y + 1) / 2; k = taper[0] + (taper[1] - taper[0]) * t; px *= k; pz *= k
            if bend: px += bend[0] * (y + 1) ** 2; pz += bend[1] * (y + 1) ** 2
            pts.append(_xf((px, py, pz), c, rot))
    m.add_grid(pts, nu, nv, True, mat, color, uvscale=uvscale)

def lathe(m, c, profile, color, mat='plain', sides=14, rot=(0, 0, 0), phase=0.0, uvscale=1.0, scale_z=1.0, wob=None):
    """Surface of revolution about Y. profile = [(radius, y), ...] bottom to top. radius 0 gives closed poles."""
    nv = len(profile) - 1; pts = []
    for (rad, y) in profile:
        for i in range(sides + 1):
            a = phase + 2 * math.pi * i / sides; rr = rad * (wob(a, y) if wob else 1.0)
            pts.append(_xf((math.cos(a) * rr, y, math.sin(a) * rr * scale_z), c, rot))
    m.add_grid(pts, sides, nv, True, mat, color, uvscale=uvscale)

def tube(m, path, radii, color, mat='plain', sides=8, uvscale=1.0, cap=True, wob=0.0):
    """Sweep a circle along a polyline path with per-point radii (list or scalar)."""
    n = len(path); radii = radii if isinstance(radii, (list, tuple)) else [radii] * n
    pts = []; prev_n = None
    for k in range(n):
        t = _norm(_sub(path[min(k + 1, n - 1)], path[max(k - 1, 0)]))
        if prev_n is None:
            ref = (0, 0, 1) if abs(t[2]) < 0.9 else (1, 0, 0); a = _norm(_cross(t, ref))
        else:  # parallel transport: project previous frame vector onto the new normal plane
            d = prev_n[0] * t[0] + prev_n[1] * t[1] + prev_n[2] * t[2]; a = _norm((prev_n[0] - t[0] * d, prev_n[1] - t[1] * d, prev_n[2] - t[2] * d))
        b = _norm(_cross(t, a)); prev_n = a
        for i in range(sides + 1):
            ang = 2 * math.pi * i / sides; rr = radii[k] * (1 + wob * (vnoise(k * 1.7, i % sides * 0.9, 3.1) - 0.5))
            pts.append((path[k][0] + (a[0] * math.cos(ang) + b[0] * math.sin(ang)) * rr, path[k][1] + (a[1] * math.cos(ang) + b[1] * math.sin(ang)) * rr, path[k][2] + (a[2] * math.cos(ang) + b[2] * math.sin(ang)) * rr))
    if cap:  # close ends with a pole ring of zero radius
        end0 = [path[0]] * (sides + 1); end1 = [path[-1]] * (sides + 1); pts = end0 + pts + end1; n += 2
    m.add_grid(pts, sides, n - 1, True, mat, color, uvscale=uvscale)

def sheet(m, fn, nu, nv, color, mat='cloth', uvscale=1.0, rot=(0, 0, 0), c=(0, 0, 0)):
    """Free-form open surface: fn(u, v) with u,v in [0,1] -> position. Double-sided material recommended."""
    pts = [_xf(fn(i / nu, j / nv), c, rot) for j in range(nv + 1) for i in range(nu + 1)]
    m.add_grid(pts, nu, nv, False, mat, color, uvscale=uvscale, outward=False)

def cone(m, c, r, h, color, mat='plain', sides=8, rot=(0, 0, 0)):
    lathe(m, c, [(r, -h / 2), (r * 0.5, 0), (0, h / 2)], color, mat, sides, rot)

def gable(m, c, w, d, h, color, mat='shingles', overhang=0.3, thick=0.14):
    """Two thick roof slabs (ridge along X) plus a ridge cap. c is the centre of the eave line at roof base."""
    ang = math.degrees(math.atan2(h, d / 2)); L = math.hypot(h, d / 2) + overhang
    for sg in (-1, 1):
        rbox(m, (c[0], c[1] + h / 2, c[2] + sg * (d / 4)), (w + overhang * 2, thick, L), color, mat, 0.03, rot=(sg * ang, 0, 0))
    rbox(m, (c[0], c[1] + h + 0.03, c[2]), (w + overhang * 2 + 0.1, 0.2, 0.3), mix(color, (0.1, 0.1, 0.1), 0.3), 'stone', 0.04)

def gable_wall(m, c, w, d, h, color, mat='plaster'):
    """Triangular gable-end filler: triangle section in the Z/Y plane extruded along X."""
    x0, x1 = c[0] - w / 2, c[0] + w / 2; y0 = c[1]
    A, B, C = (0, y0, c[2] - d / 2), (0, y0, c[2] + d / 2), (0, y0 + h, c[2])
    for x, sg in ((x0, -1), (x1, 1)):
        m.add_flat_quad([(x, A[1], A[2]), (x, B[1], B[2]), (x, C[1], C[2]), (x, C[1], C[2])] if sg > 0 else [(x, B[1], B[2]), (x, A[1], A[2]), (x, C[1], C[2]), (x, C[1], C[2])], mat, color, ((0, 0), (d / 2.4, 0), (d / 4.8, h / 2.4), (d / 4.8, h / 2.4)))

def _add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])

class Node:
    def __init__(self, name, mesh=None, t=(0, 0, 0), s=(1, 1, 1), rot=None):
        self.name, self.mesh, self.t, self.s, self.children = name, mesh, t, s, []
        self.joint = False; self.skinned = False
    def add(self, n): self.children.append(n); return n

def write_glb(root, path, tex_prefix='../textures/'):
    bin_chunks, views, accessors, meshes, nodes = bytearray(), [], [], [], []
    mat_index, materials, textures, images = {}, [], [], []
    def image(name):
        uri = tex_prefix + name + '.png'
        for i, im in enumerate(images):
            if im['uri'] == uri: return i
        images.append({'uri': uri}); return len(images) - 1
    def tex_index(name):
        i = image(name); textures.append({'source': i, 'sampler': 0}); return len(textures) - 1
    def material(name):
        if name in mat_index: return mat_index[name]
        tex, tile, rough, metal, ns, ds = MATS[name]
        d = {'name': name, 'pbrMetallicRoughness': {'baseColorFactor': [1, 1, 1, 1], 'metallicFactor': metal, 'roughnessFactor': rough}}
        if tex:
            d['pbrMetallicRoughness']['baseColorTexture'] = {'index': tex_index(tex)}
            d['normalTexture'] = {'index': tex_index(tex + '_n'), 'scale': ns}
        if ds: d['doubleSided'] = True
        materials.append(d); mat_index[name] = len(materials) - 1; return mat_index[name]
    def push(data, target=None):
        while len(bin_chunks) % 4: bin_chunks.append(0)
        off = len(bin_chunks); bin_chunks.extend(data); views.append({'buffer': 0, 'byteOffset': off, 'byteLength': len(data), **({'target': target} if target else {})}); return len(views) - 1
    def acc(view, ctype, count, typ, mn=None, mx=None):
        a = {'bufferView': view, 'componentType': ctype, 'count': count, 'type': typ}
        if mn: a['min'], a['max'] = mn, mx
        accessors.append(a); return len(accessors) - 1
    joints = []   # joint nodes in DFS order
    jworld = {}
    def collect(n, off):
        w = (off[0] + n.t[0], off[1] + n.t[1], off[2] + n.t[2])
        if n.joint: joints.append(n); jworld[id(n)] = w
        for c in n.children: collect(c, w)
    collect(root, (0, 0, 0))
    jindex = {j.name: i for i, j in enumerate(joints)}
    node_idx = {}; skinned_nodes = []
    def emit(n):
        d = {'name': n.name}
        if n.t != (0, 0, 0): d['translation'] = list(n.t)
        if n.s != (1, 1, 1): d['scale'] = list(n.s)
        if n.mesh and n.mesh.f:
            m = n.mesh; nrm, cols = m.finalize(); prims = []
            by_mat = {}
            for a, b, c, pid in m.f: by_mat.setdefault(m.v[a][3], []).append((a, b, c))
            for mname, fcs in by_mat.items():
                remap, P, N, UV, C, I, JW, WW = {}, [], [], [], [], [], [], []
                for tri in fcs:
                    for i in tri:
                        if i not in remap:
                            remap[i] = len(P) // 3; p = m.v[i][0]; P += p; N += nrm[i]; UV += m.v[i][1]
                            if n.skinned:
                                ws = sorted(m.w[i], key=lambda x: -x[1])[:4]; tot = sum(x[1] for x in ws) or 1.0
                                ws = [(jindex[b], w / tot) for b, w in ws] + [(0, 0.0)] * (4 - len(ws)); JW += [j for j, _ in ws]; WW += [w for _, w in ws]
                            if mname == 'glow': C += (*cols[i], 1.0)
                            else: C += (*(ch ** 2.2 for ch in cols[i]), 1.0)
                        I.append(remap[i])
                cnt = len(P) // 3
                pa = acc(push(struct.pack(f'<{len(P)}f', *P), 34962), 5126, cnt, 'VEC3', [min(P[i::3]) for i in range(3)], [max(P[i::3]) for i in range(3)])
                na = acc(push(struct.pack(f'<{len(N)}f', *N), 34962), 5126, cnt, 'VEC3')
                ta = acc(push(struct.pack(f'<{len(UV)}f', *UV), 34962), 5126, cnt, 'VEC2')
                ca = acc(push(struct.pack(f'<{len(C)}f', *C), 34962), 5126, cnt, 'VEC4')
                ia = acc(push(struct.pack(f'<{len(I)}I', *I), 34963), 5125, len(I), 'SCALAR')
                attrs = {'POSITION': pa, 'NORMAL': na, 'TEXCOORD_0': ta, 'COLOR_0': ca}
                if n.skinned:
                    attrs['JOINTS_0'] = acc(push(struct.pack(f'<{len(JW)}B', *JW), 34962), 5121, cnt, 'VEC4')
                    attrs['WEIGHTS_0'] = acc(push(struct.pack(f'<{len(WW)}f', *WW), 34962), 5126, cnt, 'VEC4')
                prims.append({'attributes': attrs, 'indices': ia, 'material': material(mname)})
            meshes.append({'primitives': prims}); d['mesh'] = len(meshes) - 1
        idx = len(nodes); nodes.append(d); node_idx[id(n)] = idx
        if n.skinned: skinned_nodes.append(idx)
        kids = [emit(c) for c in n.children]
        if kids: d['children'] = kids
        return idx
    r = emit(root)
    skins = []
    if joints:
        ibm = bytearray()
        for j in joints:
            w = jworld[id(j)]; ibm += struct.pack('<16f', 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -w[0], -w[1], -w[2], 1)
        ia_ = acc(push(bytes(ibm)), 5126, len(joints), 'MAT4')
        skins.append({'joints': [node_idx[id(j)] for j in joints], 'inverseBindMatrices': ia_, 'skeleton': node_idx[id(joints[0])]})
        for k in skinned_nodes: nodes[k]['skin'] = 0
    doc = {'asset': {'version': '2.0', 'generator': 'hollow-assetgen-v2'}, 'scene': 0, 'scenes': [{'nodes': [r]}], 'nodes': nodes, 'meshes': meshes,
           'materials': materials, 'textures': textures, 'images': images, 'samplers': [{'magFilter': 9729, 'minFilter': 9987, 'wrapS': 10497, 'wrapT': 10497}],
           'accessors': accessors, 'bufferViews': views, 'buffers': [{'byteLength': len(bin_chunks)}]}
    if skins: doc['skins'] = skins
    js = json.dumps(doc, separators=(',', ':')).encode()
    while len(js) % 4: js += b' '
    while len(bin_chunks) % 4: bin_chunks.append(0)
    total = 12 + 8 + len(js) + 8 + len(bin_chunks)
    with open(path, 'wb') as f:
        f.write(struct.pack('<III', 0x46546C67, 2, total)); f.write(struct.pack('<II', len(js), 0x4E4F534A)); f.write(js)
        f.write(struct.pack('<II', len(bin_chunks), 0x004E4942)); f.write(bytes(bin_chunks))
