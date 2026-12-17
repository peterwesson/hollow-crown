"""Clothing, hair and facial detail for the MakeHuman-based characters."""
import math
import numpy as np
import mh, mhchar
from mhchar import smooth, vc
from glb import MATS

TORSO = {'Hips', 'Spine', 'Chest'}; ARMS = {'ArmL', 'ArmR', 'ForeL', 'ForeR'}; HANDS = {'HandL', 'HandR'}; LEGS = {'LegL', 'LegR', 'ShinL', 'ShinR', 'FootL', 'FootR'}

def tint_of(rgb, k=1.0): return tuple(min(2.0, c * k * 2.0) for c in rgb)   # legacy colours are authored for the x2 boosted material, keep them as a tint

def mat_for(mat, color):
    """legacy (material, colour) -> garment (material, colour): plate metal on the body becomes padded cloth underneath."""
    if mat == 'metal': return 'cloth', tuple(c * 0.55 for c in color)
    if mat in ('cloth1', 'cloth'): return 'cloth', color
    return mat, color

def dress(b, a):
    """b: mhchar.Body. a: dict(skin, torso(+mat), legs(+mat), boots, sleeve(+mat), glove, hair, hair_style, beard, scar, robe, hollow)"""
    P = b.P; n = len(P); y = P[:, 1]; out = []
    E, EL, ER = b.eyes_center()
    mouth = (mh.bone_head(b.V, 'oris01') + mh.bone_head(b.V, 'oris05')) / 2
    # ---------------- skin with lip / cheek / brow colouring baked into vertex colours
    extra = np.ones((n, 3))
    front = P[:, 2] > mouth[2] - 0.035
    lip = ((P[:, 0] / 0.030) ** 2 + ((y - mouth[1]) / 0.013) ** 2 < 1.0) & front
    extra[lip] *= np.array([1.0, 0.62, 0.62]) if not a.get('hollow') else np.array([0.85, 0.8, 0.9])
    for e in (EL, ER):
        ch = np.exp(-(((P[:, 0] - e[0] * 1.15) / 0.035) ** 2 + ((y - (e[1] - 0.045)) / 0.03) ** 2)) * front
        extra *= (1 - 0.14 * ch[:, None] * np.array([0.0, 1.0, 1.0]))
        br = ((np.abs(P[:, 0] - e[0]) < 0.034) & (y > e[1] + 0.017) & (y < e[1] + 0.031) & (P[:, 2] > e[2] - 0.012))
        hc = np.array(a.get('hair') or (0.4, 0.3, 0.2)); extra[br] *= np.clip(hc * 2.6 / np.array(a['skin']), 0.15, 1.0)
    if a.get('hollow'):
        for e in (EL, ER):
            sock = np.exp(-(((P[:, 0] - e[0]) / 0.03) ** 2 + ((y - (e[1] - 0.006)) / 0.022) ** 2)) * (P[:, 2] > e[2] - 0.02)
            extra *= (1 - 0.35 * sock[:, None])
    sk = np.array(a['skin']); sk = tuple(sk * 0.7 + sk.mean() * 0.3); fm = (y < 0.11) & ~b.dommask(HANDS) & (a.get('robe') is None)
    extra[fm] *= 0.28
    skin = b.skin_mesh(sk, extra); out.append(('Skin', skin))
    out.append(('Eyes', b.eye_meshes(a.get('iris', (1.0, 1.0, 1.0)))))
    dom = b.dom
    isd = lambda S: b.dommask(S)
    torso_m = isd(TORSO) & (y > a.get('hem', 0.86)) & (y < 1.50)
    arm_m = isd(ARMS) & (y > a.get('sleeve_to', 0.0))
    legs_m = (isd(LEGS | {'Hips'})) & (y < 1.0) & ~isd({'FootL', 'FootR'})
    boots_m = (isd({'ShinL', 'ShinR', 'FootL', 'FootR'}) | ((y < 0.10) & ~isd(HANDS))) & (y < a.get('boot_top', 0.36))
    hand_m = isd(HANDS)
    jit = 0.06
    def add(name, mask, off, mat, color, **kw):
        mat, color = mat_for(mat, color) if name != 'Boots' else (mat, color)
        color = tuple(min(1.0, c * 1.15) for c in color)
        sh = b.shell(b.dilate(mask, 1), off, mat, color, uvscale=min(4.0, 1.0 / MATS[mat][1] * 1.0), jitter=jit, **kw)
        if sh: out.append((name, sh))
    if a.get('robe') is None:
        add('Trousers', legs_m, 0.007, a['legs_mat'], a['legs'])
        add('Boots', boots_m, 0.019, 'leather', a['boots'])
    add('Tunic', torso_m, 0.009, a['torso_mat'], a['torso'])
    if a['sleeve_mat'] != 'skin': add('Sleeves', arm_m, 0.0075, a['sleeve_mat'], a['sleeve'])
    if a.get('glove') is not None: add('Gloves', hand_m, 0.004, 'leather', a['glove'])
    # belt
    belt = isd({'Hips'}) & (np.abs(y - 0.99) < 0.025)
    sh = b.shell(b.dilate(belt, 0), 0.016, 'leather', (0.28, 0.2, 0.13), uvscale=3.0, jitter=0.03)
    if sh and a.get('robe') is None: out.append(('Belt', sh))
    # ---------------- hair & beard
    head = isd({'Head'}); hc = a.get('hair')
    if hc is not None: m_ = sum(hc) / 3; hc = tuple(0.45 * c + 0.55 * m_ for c in hc)
    if hc is not None and a.get('hair_style', 'short') != 'bald':
        style = a.get('hair_style', 'short')
        scalp = head & (((y > E[1] + 0.042)) | ((P[:, 2] < E[2] - 0.075) & (y > E[1] - 0.085))) & (np.abs(P[:, 0]) < 0.1)
        if style == 'long': scalp |= head & (P[:, 2] < E[2] - 0.06) & (y > E[1] - 0.12)
        side = (np.abs(P[:, 0]) > 0.062) & (y < E[1] + 0.012) & (P[:, 2] > E[2] - 0.09) & (P[:, 2] < E[2] + 0.0)    # keep ears free
        scalp &= ~side
        off = 0.012 if style == 'short' else 0.017
        sh = b.shell(scalp, off, 'mhhair', hc, uvscale=3.2, jitter=0.0)
        if sh: out.append(('Hair', sh))
    if a.get('beard') is not None:
        bc = a['beard']
        bm = head & (y < E[1] - 0.05) & (y > mouth[1] - 0.075) & (P[:, 2] > E[2] - 0.045) & (np.abs(P[:, 0]) < 0.085) & ~lip & (y < mouth[1] + 0.03)
        bm &= ~(((P[:, 0] / 0.036) ** 2 + ((y - mouth[1]) / 0.017) ** 2 < 1.0) & front)
        sh = b.shell(bm, 0.011, 'mhhair', tuple(0.45 * c + 0.55 * sum(bc) / 3 for c in bc), uvscale=3.5, jitter=0.0)
        if sh: out.append(('Beard', sh))
    return out
