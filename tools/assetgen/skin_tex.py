"""Procedural skin / hair textures for the MakeHuman-based characters (neutral albedo, tinted per character via vertex colour)."""
import os, shutil
import numpy as np, cv2
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, '..', '..', 'client', 'assets', 'textures')
rng = np.random.default_rng(7)

def noise(n, scale, seed):
    r = np.random.default_rng(seed); g = r.random((max(2, n // scale), max(2, n // scale))).astype(np.float32)
    return cv2.resize(g, (n, n), interpolation=cv2.INTER_CUBIC)
def fbm(n, base, octs, seed):
    t = np.zeros((n, n), np.float32); a = 1.0; s = 0
    for o in range(octs): t += a * noise(n, max(2, base // (2 ** o)), seed + o); s += a; a *= 0.5
    return t / s
def normal_from_height(h, k):
    gx = cv2.Sobel(h, cv2.CV_32F, 1, 0, ksize=3); gy = cv2.Sobel(h, cv2.CV_32F, 0, 1, ksize=3)
    n = np.dstack([-gx * k, gy * k, np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)

def skin(n=2048):
    big = fbm(n, 24, 4, 11); mid = fbm(n, 96, 3, 21); fine = fbm(n, 512, 2, 31)
    red = fbm(n, 12, 3, 41)
    base = np.array([0.93, 0.84, 0.79], np.float32)
    img = np.ones((n, n, 3), np.float32) * base
    img *= (0.93 + 0.14 * big)[..., None]
    img[..., 1] *= 1 - 0.07 * (red - 0.5); img[..., 2] *= 1 - 0.10 * (red - 0.5)          # blotchy redness
    pores = fbm(n, 1024, 2, 51); img *= (0.96 + 0.08 * pores)[..., None]
    fr = (noise(n, 200, 61) > 0.78) * (noise(n, 80, 62) > 0.5); img *= (1 - 0.10 * cv2.GaussianBlur(fr.astype(np.float32), (0, 0), 1.2))[..., None]   # freckles
    out = (np.clip(img, 0, 1) * 255).astype(np.uint8)
    h = cv2.GaussianBlur(fbm(n, 900, 2, 71), (0, 0), 0.7) * 0.8 + fbm(n, 300, 3, 81) * 0.35
    return out[..., ::-1], normal_from_height(h, 2.2)[..., ::-1]

def hair(n=1024):
    cols = np.random.default_rng(3).random((1, n)).astype(np.float32)
    col = cv2.resize(cols, (n, n), interpolation=cv2.INTER_NEAREST)
    streak = cv2.GaussianBlur(col, (0, 0), sigmaX=0.7, sigmaY=40)            # long vertical strands
    streak = (streak - streak.min()) / (streak.max() - streak.min())
    fine = cv2.GaussianBlur(np.random.default_rng(4).random((n, n)).astype(np.float32), (0, 0), sigmaX=0.6, sigmaY=14)
    fine = (fine - fine.min()) / (fine.max() - fine.min())
    v = 0.30 + 0.45 * streak + 0.35 * fine + 0.25 * fbm(n, 64, 3, 5)
    v = np.clip(v, 0, 1.2) / 1.2
    img = (np.dstack([v, v, v]) * 255).astype(np.uint8)
    h = streak * 0.7 + fine * 0.5
    return img, normal_from_height(h, 3.0)

if __name__ == '__main__':
    a, n = skin(); cv2.imwrite(os.path.join(OUT, 'mh_skin.png'), cv2.resize(a, (2048, 2048))); cv2.imwrite(os.path.join(OUT, 'mh_skin_n.png'), n)
    a, n = hair(); cv2.imwrite(os.path.join(OUT, 'mh_hair.png'), a); cv2.imwrite(os.path.join(OUT, 'mh_hair_n.png'), n)
    shutil.copy(os.path.join(HERE, 'ext', 'makehuman', 'eyes', 'brown_eye.png'), os.path.join(OUT, 'mh_eye.png'))
    cv2.imwrite(os.path.join(OUT, 'mh_eye_n.png'), np.full((8, 8, 3), (255, 128, 128), np.uint8))
    print('ok')
