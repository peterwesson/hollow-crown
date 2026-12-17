"""Convert downloaded Poly Haven (CC0) scans into the texture names the model generator / client use."""
import os, sys
from PIL import Image, ImageEnhance
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, '..', '..', 'client', 'assets', 'textures')
# (gain, saturation) colour grade for a dark, desaturated palette
GRADE = {'g_ash': (0.55, 0.7), 'g_dirt': (0.5, 0.55), 'g_rock': (0.8, 0.7), 'g_mud': (0.75, 0.75), 'g_moss': (0.6, 0.9), 'plaster': (0.8, 0.7), 'thatch': (0.75, 0.8), 'shingles': (0.8, 0.8), 'planks': (0.8, 0.8)}
MAP = {'ashlar': 'castle_brick_01', 'stone': 'old_stone_wall', 'plaster': 'grey_plaster_02', 'planks': 'old_planks_02', 'bark': 'bark_brown_02',
       'shingles': 'grey_roof_tiles_02', 'thatch': 'reed_roof_03', 'cloth': 'hessian_230', 'leather': 'brown_leather', 'metal': 'metal_plate',
       'g_ash': 'forrest_ground_01', 'g_dirt': 'dirt_floor', 'g_rock': 'dark_rock_02', 'g_mud': 'brown_mud_03', 'g_moss': 'forest_ground_06'}
for name, aid in MAP.items():
    d = os.path.join(HERE, 'ext', 'tex', aid)
    for src, dst in (('Diffuse', name), ('nor_gl', name + '_n')):
        im = Image.open(os.path.join(d, src + '.jpg')).convert('RGB')
        if im.size != (1024, 1024): im = im.resize((1024, 1024), Image.LANCZOS)
        if src == 'Diffuse' and name in GRADE:
            g, sat = GRADE[name]; im = ImageEnhance.Color(im).enhance(sat); im = ImageEnhance.Brightness(im).enhance(g)
        im.save(os.path.join(OUT, dst + '.png'))
    print(name, '<-', aid)
