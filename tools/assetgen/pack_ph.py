"""Decimate + pack Poly Haven (CC0) models into client/assets/models/ph_*.glb (needs `npm i gltfpack`)."""
import os, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'client', 'assets', 'models')
GP = os.environ.get('GLTFPACK', '/tmp/gp/node_modules/.bin/gltfpack')
# out name : (polyhaven id, keep ratio)
PACK = {
 'ph_boulder': ('boulder_01', 0.025), 'ph_boulder2': ('namaqualand_boulder_02', 0.016), 'ph_rock_s': ('rock_07', 0.1),
 'ph_log': ('dead_tree_trunk', 0.012), 'ph_log2': ('dead_tree_trunk_02', 0.016), 'ph_stump': ('tree_stump_01', 0.03),
 'ph_roots': ('pine_roots', 0.01), 'ph_snag': ('dead_quiver_trunk', 0.1),
 'ph_barrel2': ('barrel_03', 1.0), 'ph_barrels': ('wooden_barrels_01', 0.07),
 'ph_crate': ('wooden_crate_01', 0.7), 'ph_crate2': ('wooden_crate_02', 0.8), 'ph_bucket': ('wooden_bucket_01', 0.8),
 'ph_lantern': ('wooden_lantern_01', 0.6), 'ph_firepit': ('stone_fire_pit', 1.0), 'ph_ladder': ('wooden_ladder_02', 0.8),
 'ph_chest': ('treasure_chest', 0.03), 'ph_statue': ('gothic_statue', 0.2), 'ph_shield': ('kite_shield', 0.5),
 'ph_mace': ('ornate_medieval_mace', 0.4), 'ph_axe': ('wooden_axe_02', 1.0), 'ph_hammer': ('cross_pein_hammer', 1.0),
}
for out, (aid, ratio) in PACK.items():
    d = os.path.join(HERE, 'ext', 'models', aid); src = os.path.join(d, aid + '_1k.gltf')
    if not os.path.exists(src): print('missing', aid); continue
    cmd = [GP, '-i', src, '-o', os.path.join(OUT, out + '.glb'), '-noq']
    if ratio < 1: cmd += ['-si', str(ratio), '-se', '0.03']
    r = subprocess.run(cmd, capture_output=True, text=True, cwd=d)
    print(out, os.path.getsize(os.path.join(OUT, out + '.glb')) // 1024, 'KB', r.stderr.strip()[-80:])
