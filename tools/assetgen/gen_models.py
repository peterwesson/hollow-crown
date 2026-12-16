import os, sys, time
from glb import write_glb
from gen_chars import CHARS
from gen_props import PROPS

OUT = sys.argv[1] if len(sys.argv) > 1 else '../../client/assets/models'
only = set(sys.argv[2:])
os.makedirs(OUT, exist_ok=True)
def _walk(n):
    yield n
    for c in n.children: yield from _walk(c)
MODELS = {**CHARS, **PROPS}
n = 0
for name, fn in MODELS.items():
    if only and name not in only: continue
    t = time.time(); root = fn(); write_glb(root, os.path.join(OUT, name + '.glb')); n += 1
    sz = os.path.getsize(os.path.join(OUT, name + '.glb'))
    tris = sum(len(n_.mesh.f) for n_ in _walk(root) if n_.mesh)
    print(f'{name:28s} {tris:6d} tris {sz/1024:7.0f} KB  {time.time()-t:5.1f}s', flush=True)
print(n, 'models written to', OUT)
