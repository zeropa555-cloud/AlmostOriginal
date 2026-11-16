# Kayısı Defter Air: dizüstü + kutu. Ortak yardımcılar saat_build.py'den gelir.
# MARKER defter_v9
import bpy, bmesh, math
from mathutils import Matrix, Vector

_H = {}
exec(open(r"D:\Egitim\GitHub\AlmostOriginal\BlenderFiles\_scripts\saat_build.py", encoding="utf-8").read(), _H)
for _k in ('clear', 'mat_tex', 'mat_col', 'UV', 'new_obj', 'fill_uv', 'map_quad', 'add_box', 'add_cyl',
           'add_torus', 'rrect', 'quad', 'export', 'preview', 'ITEMS', 'BL'):
    globals()[_k] = _H[_k]

# ---------------- klavye yerleşimi (doku betiğiyle aynı) ----------------
KU = 0.0185; KG = 0.0025; KTOP = 0.0975
_ROWS = [
    (0.55, [1.5] + [1] * 13),
    (1, [1] * 13 + [1.5]),
    (1, [1.5] + [1] * 13),
    (1, [1.75] + [1] * 11 + [1.75]),
    (1, [2.25] + [1] * 10 + [2.25]),
    (1, [1, 1, 1, 1.25, 5, 1.25, 1, 1, 'UPDN', 1]),
]
KEYS = []
_y = KTOP
for _h, _ks in _ROWS:
    _tw = sum(1 if w == 'UPDN' else w for w in _ks); _x = -_tw * KU / 2; _rh = _h * KU
    for _w in _ks:
        ww = 1 if _w == 'UPDN' else _w
        x0, x1 = _x + KG / 2, _x + ww * KU - KG / 2
        y1, y0 = _y - KG / 2, _y - _rh + KG / 2
        if _w == 'UPDN':
            ym = (y0 + y1) / 2
            KEYS.append((x0, ym + KG / 4, x1, y1)); KEYS.append((x0, y0, x1, ym - KG / 4))
        else:
            KEYS.append((x0, y0, x1, y1))
        _x += ww * KU
    _y -= _rh

# ---------------- dizüstü ----------------
W, D = 0.304, 0.215
Z_BASE, Z_KEY, Z_SCR, Z_LID0, Z_LID1 = 0.0065, 0.0070, 0.00715, 0.0073, 0.0110
PIVOT = Vector((0, D / 2 - 0.004, 0.0069))
LU = UV(4096)
REG = {'deck': (0, 0, 2000, 1414), 'lid': (2048, 0, 2000, 1414), 'bezel': (0, 1450, 2000, 1414), 'alt': (2048, 1450, 2000, 1414)}
def lsw(i): return LU.px(100 + i * 130 + 60, 3060)
S_AL, S_KEY, S_BLACK, S_WHITE, S_GREY, S_RUB, S_PORT, S_PAD = [lsw(i) for i in range(8)]

def pmap(bm, faces, region, fn):
    lay = bm.loops.layers.uv.verify(); rx, ry, rw, rh = region
    for f in faces:
        for l in f.loops:
            u, v = fn(l.vert.co); l[lay].uv = LU.px(rx + u * rw, ry + v * rh)

F_TOP = lambda c: ((c.x + W / 2) / W, (D / 2 - c.y) / D)
F_BEZ = lambda c: ((c.x + W / 2) / W, (c.y + D / 2) / D)
F_BOT = lambda c: ((W / 2 - c.x) / W, (D / 2 - c.y) / D)

def slab(bm, w, d, r, z0, z1, bev):
    vs = [bm.verts.new((x, y, z0)) for x, y in rrect(w, d, r, 10)]
    f = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    nv = [e for e in ext['geom'] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=nv, vec=(0, 0, z1 - z0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ring = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-7]
    bmesh.ops.bevel(bm, geom=ring, offset=bev, segments=2, profile=0.5, affect='EDGES')
    bm.normal_update()

def build_laptop(off, parent, mats, open_deg=0.0):
    m_al, m_key, m_scr = mats
    off = Vector(off)
    # gövde
    bm = bmesh.new(); slab(bm, W, D, 0.010, 0.0, Z_BASE, 0.0012)
    for f in bm.faces:
        n = f.normal
        if n.z > 0.95: pmap(bm, [f], REG['deck'], F_TOP)
        elif n.z < -0.95: pmap(bm, [f], REG['alt'], F_BOT)
        else: fill_uv(bm, [f], S_AL)
    for sx in (-1, 1):
        for sy in (-1, 1):
            fill_uv(bm, add_cyl(bm, (sx * 0.125, sy * 0.085, -0.0002), 0.0065, 0.0008, 'Z', 24), S_RUB)
    # Portlar: yan yüze 0.06 mm dışarıda ince çıkartma (dokuda metal çerçeveli USB-C ve kulaklık girişi).
    def decal(x, yc, zc, w, h, region, nx):
        e = 0.00006 * nx
        vs = [bm.verts.new((x + e, yc - w / 2, zc - h / 2)), bm.verts.new((x + e, yc + w / 2, zc - h / 2)),
              bm.verts.new((x + e, yc + w / 2, zc + h / 2)), bm.verts.new((x + e, yc - w / 2, zc + h / 2))]
        f = bm.faces.new(vs); f.normal_update()
        if f.normal.x * nx < 0: bmesh.ops.reverse_faces(bm, faces=[f])
        # Yandan bakan için ekranın sağı: solda -y, sağda +y.
        pmap(bm, [f], region, lambda c: (((yc + w / 2) - c.y) / w if nx < 0 else (c.y - (yc - w / 2)) / w, ((zc + h / 2) - c.z) / h))
    for py in (0.062, 0.046):   # sol: 2 USB-C
        decal(-W / 2, py, 0.0034, 0.0092, 0.0030, (2500, 2950, 480, 156), -1)
    decal(W / 2, 0.070, 0.0034, 0.0034, 0.0034, (3000, 2950, 160, 160), 1)   # sağ: kulaklık
    # Menteşe: gövde ile kapak arasındaki arkada görünen koyu silindir
    fill_uv(bm, add_cyl(bm, (0, D / 2 - 0.0042, 0.0069), 0.0019, 0.250, 'X', 16), S_GREY)
    g = new_obj('SM_Def_Govde', bm, [m_al], parent); g.location = off
    # tuşlar
    bm = bmesh.new()
    for x0, y0, x1, y1 in KEYS:
        fs = add_box(bm, ((x0 + x1) / 2, (y0 + y1) / 2, (Z_BASE + Z_KEY) / 2), (x1 - x0, y1 - y0, Z_KEY - Z_BASE))
        bm.normal_update()
        for f in fs:
            if f.normal.z > 0.95: pmap(bm, [f], REG['deck'], F_TOP)
            elif f.normal.z < -0.95: bm.faces.remove(f)
            else: fill_uv(bm, [f], S_KEY)
    k = new_obj('SM_Def_Tuslar', bm, [m_key], parent); k.location = off
    # kapak (menteşe pivotlu)
    bm = bmesh.new(); slab(bm, W, D, 0.010, Z_LID0, Z_LID1, 0.0012)
    for f in bm.faces:
        n = f.normal
        if n.z > 0.95: pmap(bm, [f], REG['lid'], F_TOP)
        elif n.z < -0.95: pmap(bm, [f], REG['bezel'], F_BEZ)
        else: fill_uv(bm, [f], S_AL)
    # Unity'de alt nesne dönüşü bozulmasın diye mesh kök uzayında; menteşe yeri ayrı işaret (Def_Mentese).
    lid = new_obj('SM_Def_Kapak', bm, [m_al], parent); lid.location = off
    mk = bpy.data.objects.new('Def_Mentese', None); mk.location = off + PIVOT; mk.parent = parent
    bpy.context.scene.collection.objects.link(mk)
    # ekran (kapağın çocuğu, UV 0-1: işletim sistemi buraya basılır)
    sx0, sx1, sy0, sy1 = -0.140, 0.140, -0.0975, 0.0775
    bm = bmesh.new()
    f = quad(bm, (sx0, sy1, Z_SCR), (sx1, sy1, Z_SCR), (sx1, sy0, Z_SCR), (sx0, sy0, Z_SCR))   # normal -z
    lay = bm.loops.layers.uv.verify()
    for l in f.loops:
        c = l.vert.co; l[lay].uv = ((c.x - sx0) / (sx1 - sx0), 1 - (c.y - sy0) / (sy1 - sy0))
    e = new_obj('SM_Def_Ekran', bm, [m_scr], parent); e.location = off
    for o in (g, k, lid, e):   # konumu meshe göm: Unity'de alt nesneler kök uzayında, dönüşsüz kalsın
        o.data.transform(Matrix.Translation(o.location)); o.location = (0, 0, 0)
    return [g, k, lid, e]

def laptop_mats():
    return (mat_tex('MAT_Defter', 'T_KayisiDefterAir.png', 0.35, 0.5),
            mat_tex('MAT_Defter_Tus', 'T_KayisiDefterAir.png', 0.6, 0.0),
            mat_col('MAT_Defter_Ekran', (0.008, 0.008, 0.01), 0.06))

# ---------------- kutu ----------------
BU = UV(4096)
def bsw(i): return BU.px(100 + i * 130 + 60, 3560)
R = {'on': (0, 0, 1400, 1000), 'arka': (1400, 0, 1400, 1000), 'kapakici': (2800, 0, 1260, 900),
     'sol': (0, 1050, 1750, 300), 'sag': (0, 1400, 1750, 300), 'ust': (1800, 1050, 1250, 300), 'alt': (1800, 1400, 1250, 300),
     'tepsi': (0, 1750, 1400, 1000), 'kitap': (1450, 1750, 450, 600), 'muhur': (3900, 1050, 130, 1990)}
X, Y, Z, ZB = 0.175, 0.125, 0.06, 0.0015
BED = 0.040                     # dizüstü yuvasının tabanı
BEDT = 0.0515                   # yuva kenarlarının üstü
SLOT0, SLOT1 = -0.1215, -0.0985  # ön bölme (şarj aleti, kablo, kitapçık)
LAP_Y = 0.0125

def build_box(mk, root, ma):
    objs = []
    bm = bmesh.new(); i = 0.001
    top = quad(bm, (-X, -Y, Z), (X, -Y, Z), (X, Y, Z), (-X, Y, Z))
    map_quad(bm, top, R['on'], BU, [(-X, -Y, Z), (X, -Y, Z), (X, Y, Z), (-X, Y, Z)])
    sides = {
        'sol': [(-X, Y, ZB), (-X, -Y, ZB), (-X, -Y, Z), (-X, Y, Z)],
        'sag': [(X, -Y, ZB), (X, Y, ZB), (X, Y, Z), (X, -Y, Z)],
        'ust': [(X, Y, ZB), (-X, Y, ZB), (-X, Y, Z), (X, Y, Z)],
        'alt': [(-X, -Y, ZB), (X, -Y, ZB), (X, -Y, Z), (-X, -Y, Z)]}
    for kk, c in sides.items():
        f = quad(bm, *c); map_quad(bm, f, R[kk], BU, c)
    xi, yi, zi = X - i, Y - i, Z - i
    ins = quad(bm, (-xi, yi, zi), (xi, yi, zi), (xi, -yi, zi), (-xi, -yi, zi))
    map_quad(bm, ins, R['kapakici'], BU, [(xi, -yi, zi), (-xi, -yi, zi), (-xi, yi, zi), (xi, yi, zi)])
    rest = [quad(bm, (-xi, -yi, ZB), (-xi, -yi, zi), (xi, -yi, zi), (xi, -yi, ZB)),
            quad(bm, (xi, -yi, ZB), (xi, -yi, zi), (xi, yi, zi), (xi, yi, ZB)),
            quad(bm, (xi, yi, ZB), (xi, yi, zi), (-xi, yi, zi), (-xi, yi, ZB)),
            quad(bm, (-xi, yi, ZB), (-xi, yi, zi), (-xi, -yi, zi), (-xi, -yi, ZB)),
            quad(bm, (-X, -Y, ZB), (-xi, -yi, ZB), (xi, -yi, ZB), (X, -Y, ZB)),
            quad(bm, (X, -Y, ZB), (xi, -yi, ZB), (xi, yi, ZB), (X, Y, ZB)),
            quad(bm, (X, Y, ZB), (xi, yi, ZB), (-xi, yi, ZB), (-X, Y, ZB)),
            quad(bm, (-X, Y, ZB), (-xi, yi, ZB), (-xi, -yi, ZB), (-X, -Y, ZB))]
    fill_uv(bm, rest, bsw(1))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    objs.append(new_obj('SM_Kutu_Kapak', bm, [mk], root))
    # taban
    bm = bmesh.new(); fs = add_box(bm, (0, 0, ZB / 2), (2 * X, 2 * Y, ZB)); bm.normal_update(); fill_uv(bm, fs, bsw(1))
    for f in fs:
        if f.normal.z < -0.99:
            map_quad(bm, f, R['arka'], BU, [(X, -Y, 0), (-X, -Y, 0), (-X, Y, 0), (X, Y, 0)])
    objs.append(new_obj('SM_Kutu_Taban', bm, [mk], root))
    # tepsi: dizüstü yatağı (dolu blok) + ön bölme zemini + duvarlar
    bm = bmesh.new(); tx, ty, tw, zt = X - 0.0015, Y - 0.0015, 0.002, Z - 0.006
    a = tx - tw; b0, b1 = SLOT1 + 0.002, ty - tw
    fs = add_box(bm, (0, (b0 + b1) / 2, (ZB + BED) / 2), (2 * a, b1 - b0, BED - ZB)); bm.normal_update(); fill_uv(bm, fs, bsw(2))
    for f in fs:   # yuva tabanı: görselin iç (yatak) kısmı
        if f.normal.z > 0.99:
            map_quad(bm, f, (71, 1808, 1254, 875), BU, [(-a, b0, BED), (a, b0, BED), (a, b1, BED), (-a, b1, BED)])
    # yuva: dizüstü yanlardaki kenarların arasına gömülür; ortada parmak boşluğu
    px, gy = 0.1545, 0.022
    for sx in (-1, 1):
        for y0_, y1_ in ((b0, LAP_Y - gy), (LAP_Y + gy, b1)):
            fill_uv(bm, add_box(bm, (sx * (px + a) / 2, (y0_ + y1_) / 2, (BED + BEDT) / 2), (a - px, y1_ - y0_, BEDT - BED)), bsw(2))
    fill_uv(bm, add_box(bm, (0, b0 - 0.001, (ZB + BEDT) / 2), (2 * a, 0.002, BEDT - ZB)), bsw(2))   # ön bölme duvarı
    fill_uv(bm, add_box(bm, (0, (SLOT0 + SLOT1 + 0.002) / 2, ZB + 0.001), (2 * a, SLOT1 + 0.002 - SLOT0, 0.002)), bsw(2))
    for c, s in (((0, ty - tw / 2, (ZB + zt) / 2), (2 * tx, tw, zt - ZB)), ((0, -ty + tw / 2, (ZB + zt) / 2), (2 * tx, tw, zt - ZB)),
                 ((tx - tw / 2, 0, (ZB + zt) / 2), (tw, 2 * ty - 2 * tw, zt - ZB)), ((-tx + tw / 2, 0, (ZB + zt) / 2), (tw, 2 * ty - 2 * tw, zt - ZB))):
        fill_uv(bm, add_box(bm, c, s), bsw(2))
    objs.append(new_obj('SM_Kutu_Tepsi', bm, [mk], root))
    sy, fz = (SLOT0 + SLOT1) / 2, ZB + 0.002
    # şarj aleti (aksesuar)
    bm = bmesh.new(); ax, aw, ad, ah = -0.07, 0.045, 0.020, 0.045
    fs = add_box(bm, (ax, sy, fz + ah / 2), (aw, ad, ah))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.004, segments=3, profile=0.5, affect='EDGES'); bm.normal_update()
    fill_uv(bm, bm.faces, S_WHITE)
    pmap(bm, [f for f in bm.faces if f.normal.y < -0.95], (2048, 2950, 400, 400),
         lambda c: ((c.x - (ax - aw / 2)) / aw, 1 - (c.z - fz) / ah))
    fill_uv(bm, add_box(bm, (ax, sy, fz + ah + 0.0002), (0.009, 0.0035, 0.001)), S_PORT)
    objs.append(new_obj('SM_Defter_Sarj', bm, [ma], root))
    # USB-C kablo (sarılı, aksesuar)
    bm = bmesh.new(); cx, cz = 0.012, fz + 0.019
    for k in (-1, 0, 1):
        fs = add_torus(bm, (0, 0, 0), 0.016, 0.0018, 40, 6)
        vs = list({v for f in fs for v in f.verts})
        bmesh.ops.rotate(bm, verts=vs, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))
        bmesh.ops.translate(bm, verts=vs, vec=(cx, sy + k * 0.0042, cz))
        fill_uv(bm, fs, S_WHITE)
    for px in (cx - 0.006, cx + 0.006):
        fill_uv(bm, add_box(bm, (px, sy, cz - 0.002), (0.0045, 0.0032, 0.012)), S_WHITE)
        fill_uv(bm, add_box(bm, (px, sy, cz + 0.006), (0.0034, 0.0022, 0.004)), S_GREY)
    objs.append(new_obj('SM_Defter_Kablo', bm, [ma], root))
    # kitapçık (ön bölmede ayakta)
    bm = bmesh.new(); kx, kw, kh, kt = 0.105, 0.039, 0.052, 0.0016
    fs = add_box(bm, (kx, sy, fz + kh / 2), (kw, kt, kh)); bm.normal_update(); fill_uv(bm, fs, bsw(3))
    for f in fs:
        if f.normal.y < -0.99:
            yf = sy - kt / 2
            map_quad(bm, f, R['kitap'], BU, [(kx - kw / 2, yf, fz), (kx + kw / 2, yf, fz), (kx + kw / 2, yf, fz + kh), (kx - kw / 2, yf, fz + kh)])
    objs.append(new_obj('SM_Kitapcik', bm, [mk], root))
    # uzun mühür
    bm = bmesh.new(); x0, x1, e, zt2, z0 = 0.006, 0.030, 0.0003, Z + 0.0003, ZB + 0.0003
    Ly = 2 * (Y + e); Lz = zt2 - z0; tot = 2 * Lz + Ly
    mx, my, mw, mh = R['muhur']
    def seg(a_, b_, c_, d_, v0, v1):
        f = quad(bm, a_, b_, c_, d_); lay = bm.loops.layers.uv.verify()
        for l, (u, v) in zip(f.loops, ((mx, v0), (mx + mw, v0), (mx + mw, v1), (mx, v1))):
            l[lay].uv = BU.px(u, my + v / tot * mh)
    seg((x0, -Y - e, z0), (x1, -Y - e, z0), (x1, -Y - e, zt2), (x0, -Y - e, zt2), 0, Lz)
    seg((x0, -Y - e, zt2), (x1, -Y - e, zt2), (x1, Y + e, zt2), (x0, Y + e, zt2), Lz, Lz + Ly)
    seg((x0, Y + e, zt2), (x1, Y + e, zt2), (x1, Y + e, z0), (x0, Y + e, z0), Lz + Ly, tot)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    objs.append(new_obj('SM_Muhur_Uzun', bm, [mat_tex('MAT_Muhur_Defter', 'T_KayisiDefterAir_Kutu.png', 0.25)], root))
    return objs

def make_product():
    clear()
    root = bpy.data.objects.new('KayisiDefterAir', None); bpy.context.scene.collection.objects.link(root)
    build_laptop((0, 0, 0.0008), root, laptop_mats())
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\KayisiDefterAir.blend")

def make_box():
    clear()
    root = bpy.data.objects.new('KayisiDefterAir_Kutu', None); bpy.context.scene.collection.objects.link(root)
    mats = laptop_mats()
    build_box(mat_tex('MAT_Karton_DefterKutu', 'T_KayisiDefterAir_Kutu.png', 0.8), root, mats[1])
    build_laptop((0, LAP_Y, BED + 0.0008), root, mats)
    up = bpy.data.objects.new('Yon_Yukari', None); up.location = (0, Y, Z / 2); up.parent = root
    bpy.context.scene.collection.objects.link(up)
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\KayisiDefterAir_Kutu.blend")
