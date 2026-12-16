import cairocffi as cairo, math, os, sys, random
OUT = sys.argv[1] if len(sys.argv) > 1 else '../../client/assets/ui'
os.makedirs(OUT, exist_ok=True)
def hexc(h): h = h.lstrip('#'); return tuple(int(h[i:i+2], 16) / 255 for i in (0, 2, 4))
S = 64

def icon(name, bg, border, draw):
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, S, S); c = cairo.Context(s)
    g = cairo.RadialGradient(32, 28, 4, 32, 32, 44); g.add_color_stop_rgb(0, *[min(1, x * 1.6) for x in hexc(bg)]); g.add_color_stop_rgb(1, *[x * 0.55 for x in hexc(bg)])
    c.rectangle(0, 0, S, S); c.set_source(g); c.fill()
    draw(c)
    c.set_source_rgb(*hexc(border)); c.set_line_width(3); c.rectangle(1.5, 1.5, S - 3, S - 3); c.stroke()
    c.set_source_rgba(0, 0, 0, 0.5); c.set_line_width(1); c.rectangle(4, 4, S - 8, S - 8); c.stroke()
    s.write_to_png(os.path.join(OUT, name + '.png'))

def poly(c, pts, fill, stroke='1b1b20', lw=1.5):
    c.move_to(*pts[0]); [c.line_to(*p) for p in pts[1:]]; c.close_path(); c.set_source_rgb(*hexc(fill)); c.fill_preserve(); c.set_source_rgb(*hexc(stroke)); c.set_line_width(lw); c.stroke()
def circ(c, x, y, r, fill, stroke='1b1b20', lw=1.5):
    c.arc(x, y, r, 0, 2 * math.pi); c.set_source_rgb(*hexc(fill)); c.fill_preserve(); c.set_source_rgb(*hexc(stroke)); c.set_line_width(lw); c.stroke()
def flame(c, x, y, sc, col='ff7a2a', inner='ffd37a'):
    for k, f in ((col, 1), (inner, 0.55)):
        c.move_to(x, y - 22 * sc * f); c.curve_to(x + 14 * sc * f, y - 6 * sc * f, x + 16 * sc * f, y + 12 * sc * f, x, y + 16 * sc * f); c.curve_to(x - 16 * sc * f, y + 12 * sc * f, x - 12 * sc * f, y - 6 * sc * f, x, y - 22 * sc * f)
        c.set_source_rgb(*hexc(k)); c.fill()
def sword_shape(c, ang=-45, col='c0c6cf'):
    c.save(); c.translate(32, 32); c.rotate(math.radians(ang))
    poly(c, [(-3, -26), (3, -26), (4, 8), (-4, 8)], col); poly(c, [(-11, 8), (11, 8), (11, 12), (-11, 12)], '8a6a3a'); poly(c, [(-2.5, 12), (2.5, 12), (2.5, 24), (-2.5, 24)], '5a3a22'); circ(c, 0, 26, 3, '8a6a3a'); c.restore()

def cleave(c): sword_shape(c, -40); sword_shape(c, 40, 'a9b0ba')
def bash(c):
    poly(c, [(14, 10), (50, 10), (50, 34), (32, 56), (14, 34)], '8d949c'); poly(c, [(20, 16), (44, 16), (44, 32), (32, 48), (20, 32)], 'a8532b'); circ(c, 32, 30, 5, 'c0c6cf')
    c.set_source_rgb(1, .9, .5); c.set_line_width(2.5)
    for a in (-30, 0, 30): c.move_to(32 + 20 * math.cos(math.radians(a - 90)), 6 + 4 * math.sin(math.radians(a))); c.line_to(32 + 28 * math.cos(math.radians(a - 90)), 2); c.stroke()
def shield(c): poly(c, [(12, 10), (52, 10), (52, 30), (32, 58), (12, 30)], '5c626b'); poly(c, [(18, 16), (46, 16), (46, 29), (32, 49), (18, 29)], 'b9c1cc'); poly(c, [(30, 16), (34, 16), (34, 44), (30, 44)], '5c626b'); poly(c, [(18, 26), (46, 26), (46, 30), (18, 30)], '5c626b')
def rally(c):
    circ(c, 32, 32, 18, '7a2a2a'); c.set_source_rgb(*hexc('e8d9a8')); c.set_line_width(5); c.move_to(32, 20); c.line_to(32, 44); c.move_to(20, 32); c.line_to(44, 32); c.stroke()
    c.set_source_rgba(1, .8, .4, .8); c.set_line_width(2); c.arc(32, 32, 24, 0.3, 5.9); c.stroke()
def bolt(c): flame(c, 36, 34, 1.1); c.set_source_rgba(1, .55, .15, .7); c.set_line_width(3); c.move_to(8, 52); c.line_to(26, 40); c.stroke()
def veil(c):
    for i, (x, y) in enumerate(((16, 40), (30, 22), (46, 36), (24, 52), (44, 52), (36, 10))):
        c.save(); c.translate(x, y); c.rotate(i); poly(c, [(-7, -3), (7, -3), (5, 4), (-5, 4)], ['6b6b72', '8a8a90', '55555c'][i % 3], lw=1); c.restore()
    circ(c, 32, 32, 22, '000000', 'b9b4c8', 2)
def flare(c):
    c.set_source_rgb(*hexc('ff7a2a')); c.set_line_width(4)
    for i in range(10):
        a = i * math.pi / 5; c.move_to(32 + 8 * math.cos(a), 32 + 8 * math.sin(a)); c.line_to(32 + 26 * math.cos(a), 32 + 26 * math.sin(a)); c.stroke()
    circ(c, 32, 32, 11, 'ffd37a', 'ff7a2a', 3)
def snuff(c):
    for i, (x, y, r) in enumerate(((22, 30, 12), (38, 26, 14), (30, 42, 13), (46, 40, 9))): circ(c, x, y, r, ['6b6b72', '8a8a90', '55555c', '77777f'][i], '2b2b30')
    c.set_source_rgb(*hexc('ff7a2a')); c.arc(32, 32, 3, 0, 6.3); c.fill()
def token(c): circ(c, 32, 32, 16, '3a3430', '8a7a5a', 3); circ(c, 32, 32, 8, '1b1815', '5a4a38', 2); poly(c, [(30, 12), (34, 12), (34, 20), (30, 20)], '8a7a5a')
def ore(c): poly(c, [(12, 44), (20, 22), (36, 14), (52, 26), (50, 46), (28, 52)], '77777f'); poly(c, [(22, 28), (36, 20), (46, 30), (30, 36)], 'c6c6d0', lw=1); c.set_source_rgba(1, 1, 1, .5); c.rectangle(24, 40, 3, 3); c.rectangle(40, 38, 3, 3); c.fill()
def pelt(c): poly(c, [(10, 22), (24, 12), (40, 14), (54, 24), (50, 44), (36, 54), (18, 50), (12, 38)], '5a4a40'); poly(c, [(22, 22), (34, 20), (44, 28), (40, 40), (26, 40)], 'a8532b', lw=1)
def bread(c): c.save(); c.translate(32, 36); c.scale(1, .65); circ(c, 0, 0, 22, 'b0763a'); c.restore(); c.set_source_rgb(*hexc('7a4a22')); c.set_line_width(2.5)
def bread2(c):
    bread(c)
    for x in (-10, 0, 10): c.move_to(32 + x - 3, 30); c.line_to(32 + x + 3, 40); c.stroke()
def sword_i(c): sword_shape(c, -45, 'a9b0ba')
def staff_i(c):
    c.save(); c.translate(32, 32); c.rotate(math.radians(40)); poly(c, [(-2.5, -10), (2.5, -10), (3, 28), (-3, 28)], '6b4e34'); c.restore(); flame(c, 21, 18, 0.7); circ(c, 22, 26, 4, '4c4c54')
def vest(c): poly(c, [(16, 12), (26, 8), (32, 14), (38, 8), (48, 12), (52, 26), (44, 28), (44, 54), (20, 54), (20, 28), (12, 26)], '6b4e34'); poly(c, [(30, 14), (34, 14), (34, 54), (30, 54)], '3f2f21', lw=1)
def mail(c): poly(c, [(16, 12), (26, 8), (32, 14), (38, 8), (48, 12), (54, 26), (44, 30), (44, 54), (20, 54), (20, 30), (10, 26)], '8d949c'); c.set_source_rgba(0, 0, 0, .3); c.set_line_width(1)
def mail2(c):
    mail(c)
    for y in range(20, 54, 6): c.move_to(20, y); c.line_to(44, y); c.stroke()
    poly(c, [(28, 20), (36, 20), (32, 34)], 'a8532b', lw=1)
def censer(c):
    c.set_source_rgb(*hexc('8a8a90')); c.set_line_width(2.5); c.move_to(32, 6); c.curve_to(14, 16, 50, 26, 32, 38); c.stroke()
    poly(c, [(22, 38), (42, 38), (38, 54), (26, 54)], '5c626b'); flame(c, 32, 44, 0.35)
def signet(c): circ(c, 32, 36, 16, 'c9a25a', '5a4a22', 3); circ(c, 32, 36, 8, '3a2a1a', '5a4a22', 2); poly(c, [(26, 18), (32, 8), (38, 18)], 'c9a25a'); flame(c, 32, 38, 0.3, 'ff7a2a')
def charm(c):
    c.set_source_rgb(*hexc('9a9aa8')); c.set_line_width(2)
    for i in range(7): c.move_to(14 + i * 6, 10); c.curve_to(10 + i * 6, 30, 30, 36, 26 + i * 2, 54); c.stroke()
    circ(c, 32, 46, 7, 'b8b8c4', '55555c', 2)

ICONS = {
 'icon_cleave': ('5a2a2a', 'c9a25a', cleave), 'icon_bash': ('4a3a30', 'c9a25a', bash), 'icon_shield': ('2a3040', 'c9a25a', shield), 'icon_rally': ('3a2a2a', 'c9a25a', rally),
 'icon_bolt': ('4a2a1a', 'ff9a3c', bolt), 'icon_veil': ('2a2a3a', 'ff9a3c', veil), 'icon_flare': ('4a2a1a', 'ff9a3c', flare), 'icon_snuff': ('2a2a30', 'ff9a3c', snuff),
 'icon_token': ('2a2622', '8a7a5a', token), 'icon_ore': ('2a2e2e', '8a8a90', ore), 'icon_pelt': ('2a2420', '8a8a90', pelt), 'icon_bread': ('3a2a1a', '8a8a90', bread2),
 'icon_sword': ('2a2a30', '8a8a90', sword_i), 'icon_staff': ('2a2430', '8a8a90', staff_i), 'icon_vest': ('2a2420', '8a8a90', vest), 'icon_mail': ('2a2c34', '8a8a90', mail2),
 'icon_censer': ('2a2a34', 'c9a25a', censer), 'icon_signet': ('3a2a2a', 'c9a25a', signet), 'icon_charm': ('2a2a34', 'b8b8c4', charm),
}
for n, (bg, bd, fn) in ICONS.items(): icon(n, bg, bd, fn)

# ---------- title art ----------
W, Hh = 1280, 720
s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, Hh); c = cairo.Context(s)
g = cairo.LinearGradient(0, 0, 0, Hh); g.add_color_stop_rgb(0, *hexc('15121c')); g.add_color_stop_rgb(0.45, *hexc('3a2634')); g.add_color_stop_rgb(0.62, *hexc('a8532b')); g.add_color_stop_rgb(0.7, *hexc('2a2024')); g.add_color_stop_rgb(1, *hexc('0e0c10'))
c.rectangle(0, 0, W, Hh); c.set_source(g); c.fill()
rnd = random.Random(7)
for _ in range(240): c.set_source_rgba(1, .7, .4, rnd.random() * .5); c.arc(rnd.random() * W, rnd.random() * Hh * .8, rnd.random() * 1.6 + .4, 0, 7); c.fill()
rg = cairo.RadialGradient(W / 2, 380, 10, W / 2, 380, 340); rg.add_color_stop_rgba(0, 1, .55, .2, .75); rg.add_color_stop_rgba(1, 1, .4, .1, 0); c.rectangle(0, 0, W, Hh); c.set_source(rg); c.fill()
def ridge(base, amp, col, seed, step=40):
    r = random.Random(seed); c.move_to(0, Hh); x = 0
    while x <= W + step: c.line_to(x, base - r.random() * amp - 20 * math.sin(x / 130)); x += step
    c.line_to(W, Hh); c.close_path(); c.set_source_rgb(*hexc(col)); c.fill()
ridge(470, 160, '2b2230', 1); ridge(520, 90, '1d1822', 2); ridge(580, 60, '141117', 3)
# hollow crown (broken ring of spikes) above the hole in the sky
c.save(); c.translate(W / 2, 300)
c.set_source_rgb(*hexc('0e0c10')); c.set_line_width(14); c.arc(0, 0, 120, math.radians(200), math.radians(340)); c.stroke()
for i in range(7):
    a = math.radians(205 + i * 20); x0, y0 = 120 * math.cos(a), 120 * math.sin(a)
    c.move_to(x0 - 10, y0); c.line_to(x0 + (i - 3) * 2, y0 - (60 if i % 2 == 0 else 38)); c.line_to(x0 + 10, y0); c.close_path(); c.fill()
c.set_source_rgba(1, .6, .2, .9); c.set_line_width(3); c.arc(0, 0, 112, math.radians(210), math.radians(330)); c.stroke()
c.restore()
# trees and a lone figure
for _ in range(26):
    x = rnd.random() * W; y = 600 + rnd.random() * 90; h = 90 + rnd.random() * 120
    c.set_source_rgb(*hexc('0b0a0d')); c.set_line_width(5 + rnd.random() * 5); c.move_to(x, y); c.line_to(x + rnd.random() * 16 - 8, y - h); c.stroke()
    for _ in range(3): c.set_line_width(3); bx = x; by = y - h * rnd.random(); c.move_to(bx, by); c.line_to(bx + rnd.random() * 70 - 35, by - 40 * rnd.random()); c.stroke()
c.set_source_rgb(*hexc('0b0a0d')); c.rectangle(W / 2 - 8, 548, 16, 48); c.fill(); c.arc(W / 2, 540, 9, 0, 7); c.fill()
c.set_source_rgba(1, .7, .3, .9); c.arc(W / 2 + 14, 580, 5, 0, 7); c.fill()
s.write_to_png(os.path.join(OUT, 'title_bg.png'))
print('ui assets written')
