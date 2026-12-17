"""Download CC0 Poly Haven assets (https://polyhaven.com, CC0) into tools/assetgen/ext/ (cached, not committed)."""
import json, os, sys, urllib.request, concurrent.futures as cf
API = 'https://api.polyhaven.com/files/'
OUT = os.path.join(os.path.dirname(__file__), 'ext')

def get(url, dest):
    if os.path.exists(dest) and os.path.getsize(dest) > 0: return
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    for i in range(3):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers={'User-Agent': 'hollow-asset-fetch'}), timeout=60) as r, open(dest, 'wb') as f: f.write(r.read())
            return
        except Exception as e: err = e
    print('FAILED', url, err)

def texture(aid, res='1k'):
    j = json.load(urllib.request.urlopen(urllib.request.Request(API + aid, headers={'User-Agent': 'hollow'})))
    jobs = []
    for m, fmt in (('Diffuse', 'jpg'), ('nor_gl', 'jpg'), ('Rough', 'jpg'), ('AO', 'jpg'), ('Displacement', 'jpg')):
        try: u = j[m][res][fmt]['url']
        except KeyError: continue
        jobs.append((u, os.path.join(OUT, 'tex', aid, m + '.jpg')))
    return jobs

def model(aid, res='1k'):
    j = json.load(urllib.request.urlopen(urllib.request.Request(API + aid, headers={'User-Agent': 'hollow'})))
    g = j['gltf'][res]['gltf']; jobs = [(g['url'], os.path.join(OUT, 'models', aid, os.path.basename(g['url'])))]
    for rel, inc in g['include'].items(): jobs.append((inc['url'], os.path.join(OUT, 'models', aid, rel)))
    return jobs

def hdri(aid, res='2k'):
    j = json.load(urllib.request.urlopen(urllib.request.Request(API + aid, headers={'User-Agent': 'hollow'})))
    u = j['hdri'][res]['hdr']['url']; return [(u, os.path.join(OUT, 'hdri', aid + '.hdr'))]

if __name__ == '__main__':
    kind, ids = sys.argv[1], sys.argv[2:]
    fn = {'tex': texture, 'model': model, 'hdri': hdri}[kind]
    jobs = []
    for a in ids:
        try: jobs += fn(a)
        except Exception as e: print('SKIP', a, e)
    with cf.ThreadPoolExecutor(6) as ex: list(ex.map(lambda x: get(*x), jobs))
    print(kind, len(ids), 'assets,', len(jobs), 'files')
