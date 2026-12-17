"""Realistic human character meshes built from the MakeHuman CC0 base mesh: morphing, arm-down pose, fitted clothing shells, hair, eyes.
All results are skinned to the game rig bones (Hips Spine Chest Head ArmL ForeL HandL LegL ShinL FootL ...) via merged MakeHuman weights."""
import math, os
import numpy as np
import mh
from glb import Mesh, MATS

TARGET_H = 1.80
SKINBONES = ('Hips', 'Spine', 'Chest', 'Head', 'ArmL', 'ForeL', 'HandL', 'ArmR', 'ForeR', 'HandR', 'LegL', 'ShinL', 'FootL', 'LegR', 'ShinR', 'FootR')

MATS['mhskin'] = ('mh_skin', 0.5, 0.58, 0.0, 0.55, False)
MATS['mhhair'] = ('mh_hair', 0.4, 0.45, 0.0, 0.8, True)
MATS['mheye'] = ('mh_eye', 0.1, 0.12, 0.0, 0.0, False)

def vc(t):
    """tint (1.0 = texture unchanged) -> vertex colour value that the client's x2 material boost turns into that tint"""
    return tuple(max(0.0, min(1.0, (0.5 * c) ** (1 / 2.2))) for c in t)

def srgb_to_lin(c): return tuple(x ** 2.2 for x in c)

def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

class Body:
    """A morphed, posed, scaled MakeHuman body plus helpers."""
    def __init__(self, spec):
        self.spec = spec
        V = mh.body_verts(spec.get('gender', 1.0), spec.get('age', 0.5), spec.get('muscle', 0.5), spec.get('weight', 0.5), spec.get('race', (0, 0, 1)), spec.get('detail')) * 0.1
        self.W = mh.game_weights()
        V, self.ajoints = mh.pose_arms_down(V, self.W, spec.get('lean', 0.0))
        body = V[:mh.N_BODY]
        y0 = body[:, 1].min(); V[:, 1] -= y0
        for k in self.ajoints: self.ajoints[k] = self.ajoints[k] - np.array([0, y0, 0])
        # scale uniformly about the origin (feet stay on the ground)
        s = spec.get('height', TARGET_H) / (V[:mh.N_BODY, 1].max())
        V *= s; self.s = s; self.V = V; self.P = V[:mh.N_BODY]
        for k in self.ajoints: self.ajoints[k] = self.ajoints[k] * s
        _, self.uv, self.F = mh.base()
        self.dom = [max(w.items(), key=lambda kv: kv[1])[0] for w in self.W]
        self.adj = None
        self.normals = self._normals()
        self.J = self._joints()

    def _normals(self):
        P = self.P; N = np.zeros_like(P)
        for tri in self.F:
            a, b, c = (t[0] for t in tri)
            n = np.cross(P[b] - P[a], P[c] - P[a]); N[a] += n; N[b] += n; N[c] += n
        l = np.linalg.norm(N, axis=1, keepdims=True); l[l == 0] = 1; return N / l

    def _joints(self):
        V = self.V; g = lambda b: mh.bone_head(V, b)
        J = {'Hips': g('spine05'), 'Spine': g('spine04'), 'Chest': g('spine02'), 'Head': g('neck02')}
        for sd in 'LR':
            gs = mh.SW[sd]; J['Leg' + gs] = g(f'upperleg01.{sd}'); J['Shin' + gs] = g(f'lowerleg01.{sd}'); J['Foot' + gs] = g(f'foot.{sd}')
        J.update(self.ajoints)    # posed arm joints (hanging straight down)
        return {k: tuple(float(x) for x in v) for k, v in J.items()}

    # ---- vertex adjacency (for mask dilation)
    def dilate(self, mask, n=1):
        if self.adj is None:
            self.adj = [set() for _ in range(mh.N_BODY)]
            for tri in self.F:
                a, b, c = (t[0] for t in tri); self.adj[a] |= {b, c}; self.adj[b] |= {a, c}; self.adj[c] |= {a, b}
        m = mask.copy()
        for _ in range(n):
            nm = m.copy()
            for i in np.nonzero(m)[0]: nm[list(self.adj[i])] = True
            m = nm
        return m

    def dommask(self, bones): return np.array([d in bones for d in self.dom])

    # ---- mesh builders
    def _mk(self, mat, jitter=0.0):
        m = Mesh(1, None, jitter); pid = m._prim(False, False); return m, pid

    def skin_mesh(self, tint, extra_color=None):
        m, pid = self._mk('mhskin'); P = self.P; key = {}; w = []
        for tri in self.F:
            ids = []
            for vi, ti in tri:
                k = (vi, ti)
                if k not in key:
                    key[k] = len(m.v); col = tuple(float(x) for x in np.clip(np.array(tint) * 0.765 * (1.0 if extra_color is None else extra_color[vi]), 0, 1))
                    m.v.append([tuple(P[vi]), (self.uv[ti][0], 1 - self.uv[ti][1]), col, 'mhskin', pid, None]); w.append(self.W[vi])
                ids.append(key[k])
            m.f.append((ids[0], ids[1], ids[2], pid))
        m.w = [[(b, x) for b, x in d.items()] for d in w]; return m

    def shell(self, mask, offset, mat, color, uvscale=2.8, hem=None, jitter=0.05, flat_extra=None, noise=0.0, off_fn=None):
        """Offset copy of the faces whose vertices are all in mask. box-projected UVs (uvscale tiles per metre)."""
        m, pid = self._mk(mat, jitter); P = self.P; N = self.normals; w = []
        for tri in self.F:
            ids = [t[0] for t in tri]
            if not (mask[ids[0]] and mask[ids[1]] and mask[ids[2]]): continue
            pts = []
            for i in ids:
                o = offset if off_fn is None else offset * off_fn(i)
                pts.append(P[i] + N[i] * o)
            n = np.cross(pts[1] - pts[0], pts[2] - pts[0]); ax = int(np.argmax(np.abs(n)))
            base = len(m.v)
            for i, p in zip(ids, pts):
                u, v = {0: (p[2], p[1]), 1: (p[0], p[2]), 2: (p[0], p[1])}[ax]
                m.v.append([tuple(p), (u * uvscale, -v * uvscale), color, mat, pid, None]); w.append(self.W[i])
            m.f.append((base, base + 1, base + 2, pid))
        if not m.f: return None
        m.w = [[(b, x) for b, x in d.items()] for d in w]; return m

    # ---- landmarks
    def eyes_center(self):
        return np.array([0.0, mh.bone_head(self.V, 'eye.L')[1], mh.bone_head(self.V, 'eye.L')[2]]), mh.bone_head(self.V, 'eye.L'), mh.bone_head(self.V, 'eye.R')

    def eye_meshes(self, iris=(1.0, 1.0, 1.0)):
        """MakeHuman high-poly eyes, bound to the head via the proxy's vertex references."""
        d = os.path.join(mh.MH, 'eyes'); refs = []; scale = {}
        sec = False
        for l in open(os.path.join(d, 'high-poly.mhclo')):
            p = l.split()
            if not p: continue
            if p[0] in ('x_scale', 'y_scale', 'z_scale'): scale[p[0][0]] = (int(p[1]), int(p[2]), float(p[3])); continue
            if p[0] == 'verts': sec = True; continue
            if sec and len(p) == 9: refs.append(([int(p[0]), int(p[1]), int(p[2])], [float(p[3]), float(p[4]), float(p[5])], [float(p[6]), float(p[7]), float(p[8])]))
        Vd = mh.body_verts(self.spec.get('gender', 1.0), self.spec.get('age', 0.5), self.spec.get('muscle', 0.5), self.spec.get('weight', 0.5), self.spec.get('race', (0, 0, 1)), self.spec.get('detail'))
        sc = {k: abs(Vd[a][{'x': 0, 'y': 1, 'z': 2}[k]] - Vd[b][{'x': 0, 'y': 1, 'z': 2}[k]]) / dist for k, (a, b, dist) in scale.items()}
        Pw = self.V; pts = []; wts = []
        for (ids, ws, off) in refs:
            base = sum(Pw[i] * w for i, w in zip(ids, ws))
            o = np.array([off[0] * sc['x'], off[1] * sc['y'], off[2] * sc['z']]) * 0.1 * self.s
            pts.append(base + o)
            wts.append({'Head': 1.0})
        V, VT, F = [], [], []
        for l in open(os.path.join(d, 'high-poly.obj')):
            if l.startswith('vt '): VT.append([float(x) for x in l.split()[1:3]])
            elif l.startswith('f '): c = [tuple(int(i) - 1 for i in q.split('/')[:2]) for q in l.split()[1:]]; [F.append([c[0], c[k], c[k + 1]]) for k in range(1, len(c) - 1)]
        m, pid = self._mk('mheye'); key = {}; w = []
        for tri in F:
            ids = []
            for vi, ti in tri:
                if (vi, ti) not in key:
                    key[(vi, ti)] = len(m.v); m.v.append([tuple(pts[vi]), (VT[ti][0], 1 - VT[ti][1]), vc(iris), 'mheye', pid, None]); w.append(wts[vi])
                ids.append(key[(vi, ti)])
            m.f.append((ids[0], ids[1], ids[2], pid))
        m.w = [[('Head', 1.0)] for _ in m.v]
        return m

# ---------------------------------------------------------------- stoop / arm length tweaks (applied to a Body after construction)
def apply_stoop(b, hunch, armlen):
    if not hunch and armlen == 1.0: return
    P = b.V
    if hunch:
        ang = hunch * 1.6; piv = np.array(b.J['Hips'])
        c, s = math.cos(ang), math.sin(ang)
        def bend(p):
            t = float(smooth(1.0, 1.5, p[1])); a = ang * t; cc, ss = math.cos(a), math.sin(a)
            q = p - piv; return piv + np.array([q[0], q[1] * cc + q[2] * ss, -q[1] * ss + q[2] * cc])
        # forward = +z; bending forward moves upper body toward +z
        for i in range(len(P)): P[i] = bend(P[i])
        b.J = {k: tuple(float(x) for x in bend(np.array(v))) for k, v in b.J.items()}
    if armlen != 1.0:
        ex = (armlen - 1.0) * 0.58
        for i in range(mh.N_BODY):
            w = b.W[i]; d = 0.5 * (w.get('ForeL', 0) + w.get('ForeR', 0)) + (w.get('HandL', 0) + w.get('HandR', 0))
            P[i, 1] -= ex * d
        for sd in 'LR':
            J = b.J; J['Hand' + sd] = (J['Hand' + sd][0], J['Hand' + sd][1] - ex, J['Hand' + sd][2]); J['Fore' + sd] = (J['Fore' + sd][0], J['Fore' + sd][1] - ex * 0.5, J['Fore' + sd][2])
    b.P = P[:mh.N_BODY]; b.normals = b._normals()
