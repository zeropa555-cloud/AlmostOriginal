# Samsara Nebula Saat: yuvarlak saat + kare kutu. Ortak yardımcılar saat_build.py'den gelir.
import bpy, bmesh, math
from mathutils import Matrix, Vector

_H = {}
exec(open(r"D:\Egitim\GitHub\AlmostOriginal\BlenderFiles\_scripts\saat_build.py", encoding="utf-8").read(), _H)
for _k in ('clear', 'mat_tex', 'mat_col', 'UV', 'new_obj', 'fill_uv', 'map_quad', 'planar', 'add_box', 'add_cyl',
           'add_torus', 'rrect', 'smooth', 'sweep', 'pill_profile', 'quad', 'export', 'preview', 'ITEMS', 'BL'):
    globals()[_k] = _H[_k]

WU = UV(2048)
def sw(i): return WU.px(1045 + (i % 5) * 100, 1045 + (i // 5) * 100)
S_CASE, S_BAND, S_BTN, S_BLACK, S_WHITE, S_SILVER, S_DPUR, S_BEZEL, S_PUR, S_METAL = [sw(i) for i in range(10)]

CR, CT = 0.0215, 0.0095          # kasa yarıçapı, kalınlık
BI, BO, BTOP = 0.0172, 0.0222, CT + 0.0022   # çerçeve iç/dış yarıçap, üst
LA, LB, LN, LT, LW = 0.028, 0.026, 3.0, 0.0025, 0.020
LUG_Y, LUG_Z = 0.0235, 0.0045
def se(t):
    c, s = math.cos(t), math.sin(t)
    return (LA * math.copysign(abs(c) ** (2/LN), c), LB * math.copysign(abs(s) ** (2/LN), s))
T0 = math.acos((LUG_Y / LA) ** (LN / 2))
LZC = LUG_Z - se(T0)[1]
ZOFF = -(LZC - LB - LT / 2)

def ring_verts(bm, r, z, n, knurl=0.0):
    return [bm.verts.new(((r - (knurl if k % 2 else 0)) * math.cos(2*math.pi*k/n), (r - (knurl if k % 2 else 0)) * math.sin(2*math.pi*k/n), z)) for k in range(n)]

def bridge(bm, a, b):
    n = len(a); return [bm.faces.new([a[k], a[(k+1) % n], b[(k+1) % n], b[k]]) for k in range(n)]

def build_watch(M, parent, mats):
    ms, me_, mc = mats; out = []
    def fin(name, bm, ml):
        smooth(bm); bm.transform(M); o = new_obj(name, bm, ml, parent); out.append(o); return o
    L = Matrix.Translation((0, 0, ZOFF))
    # kasa: yuvarlak, alt ve üst kenar yuvarlatılmış + 4 kulak
    bm = bmesh.new(); fs = add_cyl(bm, (0, 0, CT/2), CR, CT, 'Z', 72); bm.normal_update()
    rim = [e for e in bm.edges if len(e.link_faces) == 2 and abs(e.link_faces[0].normal.z) + abs(e.link_faces[1].normal.z) > 0.9
           and min(abs(e.link_faces[0].normal.z), abs(e.link_faces[1].normal.z)) < 0.1]
    bmesh.ops.bevel(bm, geom=rim, offset=0.0018, segments=4, profile=0.5, affect='EDGES'); bm.normal_update()
    fill_uv(bm, bm.faces, S_CASE)
    planar(bm, [f for f in bm.faces if f.normal.z < -0.99 and f.calc_center_median().z < 0.0005], (0, 0, 800, 800), WU, -CR, CR, -CR, CR, flipx=True)
    for sx in (-1, 1):
        for sy in (-1, 1):
            lug = add_box(bm, (sx * (LW/2 + 0.0023), sy * 0.0222, LUG_Z - 0.0003), (0.0040, 0.0068, 0.0050))
    bm.normal_update()
    for f in bm.faces:
        if f.calc_center_median().length > CR * 0.98 and abs(f.calc_center_median().y) > 0.018:
            for l in f.loops: l[bm.loops.layers.uv.active].uv = S_CASE
    bm.transform(L); fin('SM_Sam_Kasa', bm, [ms])
    # dönen çerçeve: tırtıklı dış kenar, üstünde çentikler (doku)
    bm = bmesh.new(); n = 120
    ob = ring_verts(bm, BO, CT - 0.0004, n, 0.0003); ot = ring_verts(bm, BO - 0.0003, BTOP, n, 0.0003)
    it = ring_verts(bm, BI, BTOP - 0.0002, n); ib = ring_verts(bm, BI, CT - 0.0004, n)
    side = bridge(bm, ob, ot); topf = bridge(bm, ot, it); inner = bridge(bm, it, ib); bot = bridge(bm, ib, ob)
    fill_uv(bm, side + inner + bot, S_BEZEL)
    planar(bm, topf, (800, 0, 800, 800), WU, -0.0218, 0.0218, -0.0218, 0.0218)
    bm.transform(L); fin('SM_Sam_Cerceve', bm, [ms])
    # ekran: hafif kubbeli cam, UV 0-1 (işletim sistemi buraya)
    bm = bmesh.new(); lay = bm.loops.layers.uv.verify()
    rs = [ring_verts(bm, BI, CT + 0.0010, 72), ring_verts(bm, BI * 0.9, CT + 0.0016, 72), ring_verts(bm, BI * 0.6, CT + 0.0019, 72)]
    bridge(bm, rs[0], rs[1]); bridge(bm, rs[1], rs[2]); bm.faces.new(rs[2])
    for f in bm.faces:
        for l in f.loops: l[lay].uv = ((l.vert.co.x + BI) / (2*BI), (l.vert.co.y + BI) / (2*BI))
    bm.transform(L); fin('SM_Sam_Ekran', bm, [me_])
    # sensör: iki kademeli kubbe, alt yüzü arka kapak dokusundan
    bm = bmesh.new(); fs = add_cyl(bm, (0, 0, -0.0004), 0.0152, 0.0008, 'Z', 64) + add_cyl(bm, (0, 0, -0.0012), 0.0128, 0.0008, 'Z', 64)
    bm.normal_update(); fill_uv(bm, fs, S_SILVER)
    planar(bm, [f for f in fs if f.normal.z < -0.99], (0, 0, 800, 800), WU, -CR, CR, -CR, CR, flipx=True)
    bm.transform(L); fin('SM_Sam_Sensor', bm, [mc])
    # düğmeler: saat 2 ve 4 yönünde iki hap düğme + mikrofon deliği
    bm = bmesh.new()
    for ang in (30, -30):
        a = math.radians(ang)
        bt = add_cyl(bm, (0, 0, 0), 0.0019, 0.0030, 'X', 24)
        bt += add_cyl(bm, (0.0016, 0, 0), 0.0015, 0.0004, 'X', 24)
        fill_uv(bm, [f for f in bm.faces if all(v.co.length < 0.006 for v in f.verts)], S_BTN)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(((CR + 0.0009) * math.cos(a), (CR + 0.0009) * math.sin(a), CT/2)) @ Matrix.Rotation(a, 4, 'Z'),
                            verts=[v for v in bm.verts if v.co.length < 0.006])
    mic = add_box(bm, (-CR - 0.0001, 0, CT/2), (0.0005, 0.0012, 0.0012)); fill_uv(bm, mic, S_BLACK)
    bm.transform(L); fin('SM_Sam_Tuslar', bm, [ms])
    # kayış: yuvarlak kesitli halka + gümüş toka halkası
    bm = bmesh.new()
    N = 120; ts = [T0 - (math.pi + 2*T0) * i / N for i in range(N + 1)]
    path = [Vector((0, *se(t))) + Vector((0, 0, LZC)) for t in ts]
    path = [Vector((0, LUG_Y - 0.0035, LUG_Z)), Vector((0, LUG_Y - 0.0015, LUG_Z))] + path + [Vector((0, -LUG_Y + 0.0015, LUG_Z)), Vector((0, -LUG_Y + 0.0035, LUG_Z))]
    def prof(i, n):
        e = min(i, n - 1 - i); return pill_profile(LW - 0.0012 if e < 3 else LW, LT, 5)
    def uvb(x, s): return WU.px(1650 + (x + LW/2) / LW * 256, s * 1024)
    sweep(bm, path, Vector((0, 0, LZC)), prof, Vector((1, 0, 0)), uvb)
    bp = path[len(path)//2]; kw, kt = LW + 0.0030, LT + 0.0026
    st = pill_profile(kw, kt, 8); lay = bm.loops.layers.uv.verify(); vs = []
    for x, z in st:
        cx = max(-kw/2 + kt/2, min(kw/2 - kt/2, x)); rad = Vector((x - cx, 0, z)).normalized()
        base = Vector((x, bp.y, bp.z + z))
        vs.append([bm.verts.new(base + Vector((0, dy, 0)) + rad * dr) for dy, dr in ((-0.0032, 0), (-0.0034, 0.0006), (0.0034, 0.0006), (0.0032, 0))])
    for k in range(len(vs)):
        a2, b2 = vs[k], vs[(k+1) % len(vs)]
        for j in range(3):
            f = bm.faces.new([a2[j], a2[j+1], b2[j+1], b2[j]])
            for l in f.loops: l[lay].uv = S_SILVER
    bm.transform(L); fin('SM_Sam_Kayis', bm, [ms])
    return out

# ---------------- KUTU ----------------
BU = UV(4096)
def bsw(i): return BU.px(100 + i * 130 + 60, 3560)
R = {'on': (0, 0, 1200, 1200), 'arka': (1200, 0, 1200, 1200), 'kapakici': (2400, 0, 1200, 1200),
     'sol': (0, 1300, 1100, 800), 'sag': (0, 2150, 1100, 800), 'ust': (1150, 1300, 1100, 800), 'alt': (1150, 2150, 1100, 800),
     'tepsi': (2300, 1300, 1200, 1200), 'kitap': (3550, 1300, 450, 600), 'muhur': (3800, 2000, 76, 1453)}
X, Y, Z, ZB, FLOOR, WATCH_Y = 0.055, 0.055, 0.08, 0.0015, 0.02, 0.017

def build_box(mk, mm, root):
    bm = bmesh.new(); i = 0.001
    top = quad(bm, (-X, -Y, Z), (X, -Y, Z), (X, Y, Z), (-X, Y, Z))
    map_quad(bm, top, R['on'], BU, [(-X, -Y, Z), (X, -Y, Z), (X, Y, Z), (-X, Y, Z)])
    sides = {'sol': [(-X, Y, ZB), (-X, -Y, ZB), (-X, -Y, Z), (-X, Y, Z)], 'sag': [(X, -Y, ZB), (X, Y, ZB), (X, Y, Z), (X, -Y, Z)],
             'ust': [(X, Y, ZB), (-X, Y, ZB), (-X, Y, Z), (X, Y, Z)], 'alt': [(-X, -Y, ZB), (X, -Y, ZB), (X, -Y, Z), (-X, -Y, Z)]}
    for k, c in sides.items(): map_quad(bm, quad(bm, *c), R[k], BU, c)
    xi, yi, zi = X - i, Y - i, Z - i
    it = quad(bm, (-xi, yi, zi), (xi, yi, zi), (xi, -yi, zi), (-xi, -yi, zi))
    map_quad(bm, it, R['kapakici'], BU, [(xi, -yi, zi), (-xi, -yi, zi), (-xi, yi, zi), (xi, yi, zi)])
    rest = [quad(bm, (-xi, -yi, ZB), (-xi, -yi, zi), (xi, -yi, zi), (xi, -yi, ZB)), quad(bm, (xi, -yi, ZB), (xi, -yi, zi), (xi, yi, zi), (xi, yi, ZB)),
            quad(bm, (xi, yi, ZB), (xi, yi, zi), (-xi, yi, zi), (-xi, yi, ZB)), quad(bm, (-xi, yi, ZB), (-xi, yi, zi), (-xi, -yi, zi), (-xi, -yi, ZB)),
            quad(bm, (-X, -Y, ZB), (-xi, -yi, ZB), (xi, -yi, ZB), (X, -Y, ZB)), quad(bm, (X, -Y, ZB), (xi, -yi, ZB), (xi, yi, ZB), (X, Y, ZB)),
            quad(bm, (X, Y, ZB), (xi, yi, ZB), (-xi, yi, ZB), (-X, Y, ZB)), quad(bm, (-X, Y, ZB), (-xi, yi, ZB), (-xi, -yi, ZB), (-X, -Y, ZB))]
    fill_uv(bm, rest, bsw(1)); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    new_obj('SM_Kutu_Kapak', bm, [mk], root)
    bm = bmesh.new(); fs = add_box(bm, (0, 0, ZB/2), (2*X, 2*Y, ZB)); bm.normal_update(); fill_uv(bm, fs, bsw(1))
    for f in fs:
        if f.normal.z < -0.99: map_quad(bm, f, R['arka'], BU, [(X, -Y, 0), (-X, -Y, 0), (-X, Y, 0), (X, Y, 0)])
    new_obj('SM_Kutu_Taban', bm, [mk], root)
    bm = bmesh.new(); tx, ty, tw, zt = X - 0.0015, Y - 0.0015, 0.002, 0.074
    fl = add_box(bm, (0, 0, (ZB + FLOOR)/2), (2*tx - 2*tw, 2*ty - 2*tw, FLOOR - ZB)); bm.normal_update(); fill_uv(bm, fl, bsw(2))
    a, b = tx - tw, ty - tw
    for f in fl:
        if f.normal.z > 0.99: map_quad(bm, f, R['tepsi'], BU, [(-a, -b, FLOOR), (a, -b, FLOOR), (a, b, FLOOR), (-a, b, FLOOR)])
    for c, s in (((0, ty - tw/2, (ZB+zt)/2), (2*tx, tw, zt-ZB)), ((0, -ty + tw/2, (ZB+zt)/2), (2*tx, tw, zt-ZB)),
                 ((tx - tw/2, 0, (ZB+zt)/2), (tw, 2*ty - 2*tw, zt-ZB)), ((-tx + tw/2, 0, (ZB+zt)/2), (tw, 2*ty - 2*tw, zt-ZB))):
        fill_uv(bm, add_box(bm, c, s), bsw(0))
    fill_uv(bm, add_box(bm, (0, -0.015, FLOOR + 0.004), (2*a, 0.002, 0.008)), bsw(0))
    new_obj('SM_Kutu_Tepsi', bm, [mk], root)
    # yastık: kayış halkasının içini doldurur ama saatin altında biter (saat yastığa gömülmesin)
    ztop = FLOOR + ZOFF - 0.0016; zbot = FLOOR + ZOFF + LZC - LB + LT/2 + 0.0004
    bm = bmesh.new(); add_box(bm, (0, WATCH_Y, (ztop + zbot) / 2), (0.080, 2*(LA - LT) - 0.004, ztop - zbot))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.007, segments=4, profile=0.5, affect='EDGES'); fill_uv(bm, bm.faces, bsw(6))
    new_obj('SM_Kutu_Yastik', bm, [mk], root)
    # kablosuz şarj diski (aksesuar, tek parça)
    bm = bmesh.new(); sx, sy = -0.025, -0.032
    fill_uv(bm, add_cyl(bm, (sx, sy, FLOOR + 0.003), 0.0115, 0.006, 'Z', 48), bsw(3))
    fill_uv(bm, add_cyl(bm, (sx, sy, FLOOR + 0.0061), 0.0085, 0.0003, 'Z', 48), bsw(7))
    fill_uv(bm, add_torus(bm, (sx, sy, FLOOR + 0.0010), 0.0133, 0.0010, 48, 8), bsw(3))
    fill_uv(bm, add_box(bm, (sx + 0.016, sy + 0.002, FLOOR + 0.0016), (0.008, 0.0042, 0.003)), bsw(3))
    fill_uv(bm, add_box(bm, (sx + 0.0213, sy + 0.002, FLOOR + 0.0016), (0.0026, 0.0034, 0.0018)), bsw(9))
    bm.normal_update(); smooth(bm, 40)
    new_obj('SM_SarjDisk', bm, [mk], root)
    # kılavuz
    bm = bmesh.new(); kx, ky = 0.025, -0.032
    fs = add_box(bm, (kx, ky, FLOOR + 0.001), (0.024, 0.030, 0.002)); bm.normal_update(); fill_uv(bm, fs, bsw(1))
    for f in fs:
        if f.normal.z > 0.99:
            z = FLOOR + 0.002
            map_quad(bm, f, R['kitap'], BU, [(kx-0.012, ky-0.015, z), (kx+0.012, ky-0.015, z), (kx+0.012, ky+0.015, z), (kx-0.012, ky+0.015, z)])
    new_obj('SM_Kitapcik', bm, [mk], root)
    # uzun mühür
    bm = bmesh.new(); x0, x1, e, zt2, z0 = 0.0358, 0.0498, 0.0003, Z + 0.0003, ZB + 0.0003
    Ly = 2 * (Y + e); Lz = zt2 - z0; tot = 2 * Lz + Ly; mx, my, mw, mh = R['muhur']
    def seg(a_, b_, c_, d_, v0, v1):
        f = quad(bm, a_, b_, c_, d_); lay = bm.loops.layers.uv.verify()
        for l, (u, v) in zip(f.loops, ((mx, v0), (mx + mw, v0), (mx + mw, v1), (mx, v1))): l[lay].uv = BU.px(u, my + v / tot * mh)
    seg((x0, -Y - e, z0), (x1, -Y - e, z0), (x1, -Y - e, zt2), (x0, -Y - e, zt2), 0, Lz)
    seg((x0, -Y - e, zt2), (x1, -Y - e, zt2), (x1, Y + e, zt2), (x0, Y + e, zt2), Lz, Lz + Ly)
    seg((x0, Y + e, zt2), (x1, Y + e, zt2), (x1, Y + e, z0), (x0, Y + e, z0), Lz + Ly, tot)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    new_obj('SM_Muhur_Uzun', bm, [mm], root)

def watch_mats():
    return (mat_tex('MAT_Samsara', 'T_SamsaraNebulaSaat.png', 0.45, 0.3), mat_col('MAT_Samsara_Ekran', (0.01, 0.01, 0.012), 0.08),
            mat_tex('MAT_Samsara_Cam', 'T_SamsaraNebulaSaat.png', 0.1))

def make_product():
    clear()
    root = bpy.data.objects.new('SamsaraNebulaSaat', None); bpy.context.scene.collection.objects.link(root)
    build_watch(Matrix(), root, watch_mats())
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\SamsaraNebulaSaat.blend")

def make_box():
    clear()
    root = bpy.data.objects.new('SamsaraNebulaSaat_Kutu', None); bpy.context.scene.collection.objects.link(root)
    build_box(mat_tex('MAT_Karton_SamsaraKutu', 'T_SamsaraNebulaSaat_Kutu.png', 0.7),
              mat_tex('MAT_Muhur_Samsara', 'T_SamsaraNebulaSaat_Kutu.png', 0.2), root)
    build_watch(Matrix.Translation((0, WATCH_Y, FLOOR)), root, watch_mats())
    up = bpy.data.objects.new('Yon_Yukari', None); up.location = (0, Y, Z / 2); up.parent = root
    bpy.context.scene.collection.objects.link(up)
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\SamsaraNebulaSaat_Kutu.blend")
