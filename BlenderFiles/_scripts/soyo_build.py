# Soyo Oyun Durağı 5: konsol (gövde + durak çatısı) + kablosuz kol + kutu. Ortak yardımcılar saat_build.py'den.
# MARKER soyo_v4
import bpy, bmesh, math
from mathutils import Matrix, Vector

_H = {}
exec(open(r"D:\Egitim\GitHub\AlmostOriginal\BlenderFiles\_scripts\saat_build.py", encoding="utf-8").read(), _H)
for _k in ('clear', 'mat_tex', 'mat_col', 'UV', 'new_obj', 'fill_uv', 'map_quad', 'add_box', 'add_cyl', 'add_torus',
           'rrect', 'quad', 'export', 'preview', 'ITEMS', 'BL'):
    globals()[_k] = _H[_k]

# ---------------- konsol ----------------
PU = UV(4096)
P = {'ust': (0, 0, 1700, 1200), 'alt': (1750, 0, 1700, 1200), 'on': (0, 1250, 2000, 350), 'arka': (2050, 1250, 2000, 350),
     'sol': (0, 1650, 1900, 600), 'sag': (2000, 1650, 1900, 600), 'kenar': (0, 2300, 2000, 140), 'kol': (0, 2500, 1500, 1040)}
def psw(i): return PU.px(100 + i * 130 + 60, 3760)
S_GRA, S_CAN, S_VENT, S_CY, S_DARK, S_GREY, S_LIGHT, S_MID = [psw(i) for i in range(8)]
BW, BD = 0.260, 0.180          # gövde
CW, CD = 0.272, 0.192          # durak çatısı (6 mm taşar)
ZF, ZB1, ZC1 = 0.002, 0.046, 0.058
CAN_FR = 0.205                 # yan görsellerde çatının kapladığı üst pay

def uvset(bm, f, region, u, v):
    lay = bm.loops.layers.uv.verify(); rx, ry, rw, rh = region
    for l in f.loops:
        c = l.vert.co; l[lay].uv = PU.px(rx + min(max(u(c), 0), 1) * rw, ry + min(max(v(c), 0), 1) * rh)

def slab(bm, w, d, r, z0, z1, bev):
    vs = [bm.verts.new((x, y, z0)) for x, y in rrect(w, d, r, 8)]
    f = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    nv = [e for e in ext['geom'] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=nv, vec=(0, 0, z1 - z0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ring = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-7]
    bmesh.ops.bevel(bm, geom=ring, offset=bev, segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)
    bm.normal_update()

def map_sides(bm, faces, w, d, ztop, zbot, front, back, v0, v1, side_l, side_r):
    """Yan yüzleri baskın eksene göre eşler. v0-v1: görseldeki dikey pay (çatı/gövde)."""
    vz = lambda c: v0 + (ztop - c.z) / (ztop - zbot) * (v1 - v0)
    for f in faces:
        n = f.normal
        if abs(n.z) > 0.9: continue
        if abs(n.y) >= abs(n.x):
            if n.y < 0: uvset(bm, f, front[0], lambda c: (c.x + w / 2) / w, front[1])
            else: uvset(bm, f, back[0], lambda c: (w / 2 - c.x) / w, back[1])
        else:
            if n.x < 0: uvset(bm, f, side_l, lambda c: (d / 2 - c.y) / d, vz)
            else: uvset(bm, f, side_r, lambda c: (c.y + d / 2) / d, vz)

def build_console(off, parent, mat):
    off = Vector(off)
    # gövde
    bm = bmesh.new(); slab(bm, BW, BD, 0.012, ZF, ZB1, 0.0015)
    fv = lambda c: (ZB1 - c.z) / (ZB1 - ZF)
    map_sides(bm, bm.faces, BW, BD, ZB1, ZF, (P['on'], fv), (P['arka'], fv), CAN_FR, 1.0, P['sol'], P['sag'])
    for f in bm.faces:
        if f.normal.z < -0.9: uvset(bm, f, P['alt'], lambda c: (BW / 2 - c.x) / BW, lambda c: (BD / 2 - c.y) / BD)
        elif f.normal.z > 0.9: fill_uv(bm, [f], S_DARK)
    for u, v in ((0.076, 0.115), (0.922, 0.115), (0.076, 0.883), (0.922, 0.883)):     # lastik ayaklar
        x, y = BW / 2 - u * BW, BD / 2 - v * BD
        fill_uv(bm, add_cyl(bm, (x, y, ZF / 2 + 0.0002), 0.0085, ZF, 'Z', 16), S_DARK)
    bmesh.ops.translate(bm, verts=bm.verts, vec=off)
    g = new_obj('SM_Soyo_Govde', bm, [mat], parent)
    add_ports(g, off, mat)
    # durak çatısı
    bm = bmesh.new(); slab(bm, CW, CD, 0.015, ZB1, ZC1, 0.003)
    kv = lambda c: (ZC1 - c.z) / (ZC1 - ZB1)
    map_sides(bm, bm.faces, CW, CD, ZC1, ZB1, (P['kenar'], kv), (P['kenar'], kv), 0.0, CAN_FR, P['sol'], P['sag'])
    for f in bm.faces:
        if f.normal.z > 0.9: uvset(bm, f, P['ust'], lambda c: (c.x + CW / 2) / CW, lambda c: (CD / 2 - c.y) / CD)
        elif f.normal.z < -0.9: fill_uv(bm, [f], S_CAN)
    bmesh.ops.translate(bm, verts=bm.verts, vec=off)
    c = new_obj('SM_Soyo_Cati', bm, [mat], parent)
    return [g, c]


# ---------------- gerçek portlar ----------------
# Dokudaki portların yeri (gövde ön/arka görselinde u0,u1,v0,v1). Delik boolean ile gerçekten oyulur,
# kenarına kabarık metal çerçeve, içine bağlantı dili / pim konur.
S_BLUE = PU.px(2448, 1398)
PORTS = {'on': [('usbc', .057, .124, .388, .604), ('usbc', .150, .216, .388, .604), ('btn', .867, .943, .175, .810)],
         'arka': [('hdmi', .048, .131, .347, .556), ('usb', .168, .236, .347, .556), ('usb', .271, .339, .347, .556),
                  ('lan', .375, .444, .253, .588), ('jack', .481, .531, .297, .557)]}
HB = ZB1 - ZF

def outline(kind, w, h, n=24):
    if kind == 'btn':   # dokuda dikeyde gerilmiş daire: elips
        return [(w / 2 * math.cos(2 * math.pi * k / n), h / 2 * math.sin(2 * math.pi * k / n)) for k in range(n)]
    if kind == 'jack':
        r = min(w, h) / 2; return [(r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n)) for k in range(n)]
    if kind == 'usbc':
        hr = h / 2; dx = max(w / 2 - hr, 0); pts = []
        for k in range(n // 2 + 1):
            a = -math.pi / 2 + math.pi * k / (n // 2); pts.append((dx + hr * math.cos(a), hr * math.sin(a)))
        for k in range(n // 2 + 1):
            a = math.pi / 2 + math.pi * k / (n // 2); pts.append((-dx + hr * math.cos(a), hr * math.sin(a)))
        return pts
    if kind == 'hdmi':   # yamuk: alt köşeler pahlı
        return [(w / 2, h / 2), (-w / 2, h / 2), (-w / 2, -h * 0.05), (-w / 2 + h * 0.38, -h / 2), (w / 2 - h * 0.38, -h / 2), (w / 2, -h * 0.05)]
    r = min(w, h) * 0.12
    return rrect(w, h, r, 3)

def port_frames(off):
    off = Vector(off); out = []
    for side, lst in PORTS.items():
        for kind, u0, u1, v0, v1 in lst:
            uc, vc = (u0 + u1) / 2, (v0 + v1) / 2; w, h = (u1 - u0) * BW, (v1 - v0) * HB
            z = ZB1 - vc * HB
            if side == 'on': c = Vector((-BW / 2 + uc * BW, -BD / 2, z)); right, n = Vector((1, 0, 0)), Vector((0, -1, 0))
            else: c = Vector((BW / 2 - uc * BW, BD / 2, z)); right, n = Vector((-1, 0, 0)), Vector((0, 1, 0))
            out.append((side, kind, c + off, right, n, w, h))
    return out

def P3(c, right, n, a, b, d=0.0): return c + right * a + Vector((0, 0, 1)) * b + n * d

def prism(bm, pts, c, right, n, d0, d1, uv):
    """2B dış hat, yüz düzleminde; d0..d1 normal yönünde (eksi = içeri)."""
    A = [bm.verts.new(P3(c, right, n, a, b, d0)) for a, b in pts]; B = [bm.verts.new(P3(c, right, n, a, b, d1)) for a, b in pts]
    fs = [bm.faces.new([A[i], A[(i + 1) % len(A)], B[(i + 1) % len(B)], B[i]]) for i in range(len(A))]
    fs.append(bm.faces.new(A)); fs.append(bm.faces.new(B[::-1]))
    bmesh.ops.recalc_face_normals(bm, faces=fs); fill_uv(bm, fs, uv); return fs

def tube_loop(bm, pts, c, right, n, r, lift, uv, ring=6):
    P = [P3(c, right, n, a, b, lift) for a, b in pts]; m = len(P); rings = []
    for k in range(m):
        t = (P[(k + 1) % m] - P[k - 1]).normalized(); bb = t.cross(n).normalized()
        rings.append([bm.verts.new(P[k] + r * (math.cos(2 * math.pi * j / ring) * n + math.sin(2 * math.pi * j / ring) * bb)) for j in range(ring)])
    fs = []
    for k in range(m):
        a_, c_ = rings[k], rings[(k + 1) % m]
        for j in range(ring):
            f = bm.faces.new([a_[j], a_[(j + 1) % ring], c_[(j + 1) % ring], c_[j]]); f.smooth = True; fs.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=fs); fill_uv(bm, fs, uv); return fs

def add_ports(obj, off, mat):
    frames = port_frames(off)
    # 1) delikler: kesici prizmalar + EXACT boolean
    cutters = []
    for side, kind, c, right, n, w, h in frames:
        hw, hh = {'usbc': (.80, .58), 'usb': (.82, .60), 'hdmi': (.80, .58), 'lan': (.76, .70), 'jack': (.70, .70), 'btn': (.88, .88)}[kind]
        bm = bmesh.new(); prism(bm, outline(kind, w * hw, h * hh), c, right, n, 0.003, -0.005, S_VENT)
        co = new_obj('_kesici', bm, [mat]); co.display_type = 'WIRE'; cutters.append(co)
        md = obj.modifiers.new('bool', 'BOOLEAN'); md.operation = 'DIFFERENCE'; md.solver = 'EXACT'; md.object = co
        try: md.material_mode = 'TRANSFER'
        except Exception: pass
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(obj.evaluated_get(dg))
    old = obj.data; obj.modifiers.clear(); obj.data = me; me.name = old.name; bpy.data.meshes.remove(old)
    for co in cutters:
        md_ = co.data; bpy.data.objects.remove(co); bpy.data.meshes.remove(md_)
    # 2) çerçeveler, diller, pimler, güç düğmesi
    bm = bmesh.new(); bm.from_mesh(obj.data)
    for side, kind, c, right, n, w, h in frames:
        if kind == 'btn':
            tube_loop(bm, outline('btn', w * 0.95, h * 0.95), c, right, n, 0.0005, 0.0002, S_LIGHT)
            fs = prism(bm, outline('btn', w * 0.80, h * 0.80), c, right, n, 0.0009, -0.003, S_DARK)
            reg = P['on']
            for f in fs:
                f.normal_update()
                if f.normal.dot(n) > 0.9:   # düğmenin yüzü: dokudaki güç simgesi
                    lay = bm.loops.layers.uv.verify()
                    for l in f.loops:
                        q = l.vert.co - off_v(off); u = (q.x + BW / 2) / BW; v = (ZB1 - q.z) / HB
                        l[lay].uv = PU.px(reg[0] + u * reg[2], reg[1] + v * reg[3])
            continue
        if kind == 'jack':
            r = min(w, h) / 2
            tube_loop(bm, outline('jack', r * 2 * 0.86, r * 2 * 0.86), c, right, n, 0.0004, 0.0001, S_LIGHT)
            fill_uv(bm, add_cyl_dir(bm, c - n * 0.0022, n, r * 0.22, 0.004), S_LIGHT)   # orta pim
            continue
        tw, th = {'usbc': (.93, .82), 'usb': (.95, .84), 'hdmi': (.95, .84), 'lan': (.94, .90)}[kind]
        tube_loop(bm, outline(kind, w * tw, h * th), c, right, n, min(w, h) * 0.035, 0.00015, S_LIGHT)
        if kind == 'usbc': prism(bm, outline('lan', w * 0.48, h * 0.13), c, right, n, -0.0012, -0.0045, S_GREY)
        elif kind == 'hdmi': prism(bm, outline('lan', w * 0.58, h * 0.14), c + Vector((0, 0, h * 0.06)), right, n, -0.0015, -0.0045, S_GREY)
        elif kind == 'usb': prism(bm, outline('lan', w * 0.66, h * 0.16), c + Vector((0, 0, h * 0.08)), right, n, -0.0012, -0.0045, S_BLUE)
        elif kind == 'lan':
            prism(bm, outline('lan', w * 0.52, h * 0.10), c + Vector((0, 0, h * 0.24)), right, n, -0.0030, -0.0045, S_LIGHT)   # pin sırası
    bm.to_mesh(obj.data); bm.free()

def off_v(off): return Vector(off)

def add_cyl_dir(bm, base, n, r, L, seg=12):
    rot = n.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    res = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=L, matrix=Matrix.Translation(base + n * (L / 2)) @ rot)
    return [f for f in bm.faces if all(v in res['verts'] for v in f.verts)]

# ---------------- kablosuz kol ----------------
POLY = [(0.8730, 1.0009), (0.8442, 1.0009), (0.8207, 0.9916), (0.7906, 0.9654), (0.7690, 0.9345), (0.7441, 0.8820), (0.7009, 0.7491), (0.6806, 0.7144), (0.6754, 0.7088), (0.6571, 0.7144), (0.6257, 0.7107), (0.5969, 0.6919), (0.5825, 0.6732), (0.4241, 0.6751), (0.4071, 0.6957), (0.3835, 0.7107), (0.3455, 0.7144), (0.3298, 0.7088), (0.3030, 0.7491), (0.2716, 0.8502), (0.2441, 0.9195), (0.2055, 0.9747), (0.1715, 0.9972), (0.1348, 1.0009), (0.1073, 0.9916), (0.0772, 0.9691), (0.0452, 0.9251), (0.0229, 0.8689), (0.0059, 0.7884), (-0.0007, 0.7060), (0.0046, 0.6124), (0.0229, 0.5000), (0.0072, 0.3858), (0.0072, 0.3015), (0.0203, 0.2228), (0.0504, 0.1404), (0.0903, 0.0777), (0.1296, 0.0384), (0.1741, 0.0122), (0.2199, 0.0009), (0.7762, -0.0009), (0.8037, 0.0028), (0.8429, 0.0178), (0.8717, 0.0365), (0.8979, 0.0609), (0.9326, 0.1067), (0.9588, 0.1573), (0.9771, 0.2097), (0.9889, 0.2659), (0.9928, 0.2996), (0.9941, 0.3633), (0.9902, 0.4120), (0.9771, 0.4944), (0.9954, 0.6049), (1.0007, 0.7097), (0.9902, 0.8165), (0.9771, 0.8708), (0.9627, 0.9101), (0.9496, 0.9363), (0.9202, 0.9747), (0.8979, 0.9916)]
FEAT = {'sticks': ((0.3599, 0.5749), (0.6479, 0.5749)), 'stick_r': 0.0864, 'buttons': ((0.8089, 0.2097), (0.7186, 0.3371), (0.8966, 0.3371), (0.8102, 0.4682)), 'btn_r': 0.0432, 'dpad': (0.199, 0.3315), 'dpad_arm': (0.1099, 0.0393), 'aspect': 0.699}
KL = 0.150; KW = KL * FEAT['aspect']; KT = 0.022

def build_pad(off, rot, parent, mat, name='SM_Soyo_Kol'):
    pts = [((u - 0.5) * KL, (0.5 - v) * KW) for u, v in POLY]
    area = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
    if area < 0: pts.reverse()
    bm = bmesh.new()
    bot = [bm.verts.new((x, y, 0.0)) for x, y in pts]; top = [bm.verts.new((x, y, KT)) for x, y in pts]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n; bm.faces.new([bot[i], bot[j], top[j], top[i]])
    ft = bm.faces.new(top); fb = bm.faces.new(list(reversed(bot)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    rims = [e for e in bm.edges if (e.verts[0] in top and e.verts[1] in top) or (e.verts[0] in bot and e.verts[1] in bot)]
    bmesh.ops.bevel(bm, geom=rims, offset=0.0055, segments=3, profile=0.5, affect='EDGES', clamp_overlap=True)
    caps = [f for f in bm.faces if len(f.verts) > 4]
    bmesh.ops.triangulate(bm, faces=caps)
    bm.normal_update()
    lay = bm.loops.layers.uv.verify(); rx, ry, rw, rh = P['kol']
    def topmap(faces):
        for f in faces:
            for l in f.loops:
                c = l.vert.co; u = c.x / KL + 0.5; v = 0.5 - c.y / KW
                l[lay].uv = PU.px(rx + min(max(u, 0), 1) * rw, ry + min(max(v, 0), 1) * rh)
    body = list(bm.faces)
    topmap([f for f in body if f.normal.z > 0.35])
    fill_uv(bm, [f for f in body if -0.35 <= f.normal.z <= 0.35], S_GRA)
    fill_uv(bm, [f for f in body if f.normal.z < -0.35], S_MID)
    feat = []
    for (u, v) in FEAT['sticks']:
        x, y = (u - 0.5) * KL, (0.5 - v) * KW; r = FEAT['stick_r'] * KL
        feat += add_cyl(bm, (x, y, KT + 0.0015), r * 0.98, 0.004, 'Z', 24)      # halka
        feat += add_cyl(bm, (x, y, KT + 0.006), r * 0.62, 0.007, 'Z', 20)       # çubuk
    for (u, v) in FEAT['buttons']:
        x, y = (u - 0.5) * KL, (0.5 - v) * KW
        feat += add_cyl(bm, (x, y, KT + 0.0008), FEAT['btn_r'] * KL, 0.0024, 'Z', 16)
    du, dv = FEAT['dpad']; dx, dy = (du - 0.5) * KL, (0.5 - dv) * KW; la, wa = FEAT['dpad_arm']
    feat += add_box(bm, (dx, dy, KT + 0.0006), (2 * la * KL, 2 * wa * KL, 0.002))
    feat += add_box(bm, (dx, dy, KT + 0.0006), (2 * wa * KL, 2 * la * KL, 0.002))
    bm.normal_update(); topmap(feat)
    for sx in (-1, 1):   # omuz tuşları (arka kenar)
        fill_uv(bm, add_box(bm, (sx * 0.040, KW / 2 - 0.007, KT - 0.004), (0.026, 0.010, 0.007)), S_GREY)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(rot, 3, 'Z'))
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector(off))
    for f in bm.faces: f.smooth = True
    return new_obj(name, bm, [mat], parent)

def prod_mat():
    return mat_tex('MAT_Soyo', 'T_SoyoOyunDuragi5.png', 0.5, 0.0)

# ---------------- kutu ----------------
BU = UV(4096)
R = {'on': (0, 0, 1400, 1018), 'arka': (1450, 0, 1400, 1018), 'kapakici': (2900, 0, 1100, 800), 'ust': (0, 1060, 2000, 636), 'alt': (2050, 1060, 2000, 636),
     'sol': (0, 1740, 1460, 640), 'sag': (1500, 1740, 1460, 640), 'tepsi': (0, 2420, 1400, 1018), 'kitap': (1450, 2420, 600, 900), 'muhur': (0, 3500, 3000, 150)}
def bsw(i): return BU.px(100 + i * 130 + 60, 3860)
X, Y, Z, ZB = 0.22, 0.16, 0.14, 0.0015
TX, TY = X - 0.0015, Y - 0.0015
BEDT = 0.070
IMW, IMH = 1470.0, 1070.0
def txy(px, py): return ((px / IMW - 0.5) * 2 * TX, (0.5 - py / IMH) * 2 * TY)
POCKETS = {'konsol': ((60, 92, 1006, 768), 0.030), 'kol': ((1032, 128, 1414, 746), 0.040), 'bolme': ((57, 808, 1415, 1000), 0.040)}
def pocket_center(k):
    (a, b, c, d), fl = POCKETS[k]; x0, y1 = txy(a, b); x1, y0 = txy(c, d); return ((x0 + x1) / 2, (y0 + y1) / 2, fl), (x1 - x0, y1 - y0)

def tray_uv(bm, faces):
    lay = bm.loops.layers.uv.verify(); rx, ry, rw, rh = R['tepsi']
    for f in faces:
        for l in f.loops:
            c = l.vert.co; l[lay].uv = BU.px(rx + (c.x + TX) / (2 * TX) * rw, ry + (TY - c.y) / (2 * TY) * rh)

def build_tray(mk, root):
    bm = bmesh.new()
    outer = [bm.verts.new(p) for p in ((-TX, -TY, BEDT), (TX, -TY, BEDT), (TX, TY, BEDT), (-TX, TY, BEDT))]
    edges = [bm.edges.new((outer[i], outer[(i + 1) % 4])) for i in range(4)]
    loops = []
    for k, ((a, b, c, d), fl) in POCKETS.items():
        x0, y1 = txy(a, b); x1, y0 = txy(c, d)
        pts = [(x + (x0 + x1) / 2, y + (y0 + y1) / 2) for x, y in rrect(x1 - x0, y1 - y0, 0.008, 6)]
        vs = [bm.verts.new((x, y, BEDT)) for x, y in pts]
        edges += [bm.edges.new((vs[i], vs[(i + 1) % len(vs)])) for i in range(len(vs))]
        loops.append((vs, fl))
    res = bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=edges)
    topf = res['geom'] and [g for g in res['geom'] if isinstance(g, bmesh.types.BMFace)]
    for f in topf:
        f.normal_update()
        if f.normal.z < 0: f.normal_flip()
    tray_uv(bm, topf)
    for vs, fl in loops:
        vb = [bm.verts.new((v.co.x, v.co.y, fl)) for v in vs]; n = len(vs); walls = []
        for i in range(n):
            j = (i + 1) % n; walls.append(bm.faces.new([vs[i], vs[j], vb[j], vb[i]]))
        flo = bm.faces.new(vb); flo.normal_update()
        if flo.normal.z < 0: flo.normal_flip()
        for w in walls:
            w.normal_update()
            cx = sum(v.co.x for v in vs) / n; cy = sum(v.co.y for v in vs) / n
            fc = w.calc_center_median()
            if w.normal.dot(Vector((cx - fc.x, cy - fc.y, 0))) < 0: w.normal_flip()   # duvar çukurun içine baksın
        fill_uv(bm, walls, bsw(1)); tray_uv(bm, [flo])
    for a, b in (((-TX, -TY), (TX, -TY)), ((TX, -TY), (TX, TY)), ((TX, TY), (-TX, TY)), ((-TX, TY), (-TX, -TY))):
        f = quad(bm, (a[0], a[1], ZB), (b[0], b[1], ZB), (b[0], b[1], BEDT), (a[0], a[1], BEDT)); fill_uv(bm, [f], bsw(2))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-7)
    return new_obj('SM_Kutu_Tepsi', bm, [mk], root)

def build_box(mk, root, mseal):
    objs = []
    bm = bmesh.new(); i = 0.0015
    top = quad(bm, (-X, -Y, Z), (X, -Y, Z), (X, Y, Z), (-X, Y, Z))
    map_quad(bm, top, R['on'], BU, [(-X, -Y, Z), (X, -Y, Z), (X, Y, Z), (-X, Y, Z)])
    sides = {'sol': [(-X, Y, ZB), (-X, -Y, ZB), (-X, -Y, Z), (-X, Y, Z)], 'sag': [(X, -Y, ZB), (X, Y, ZB), (X, Y, Z), (X, -Y, Z)],
             'ust': [(X, Y, ZB), (-X, Y, ZB), (-X, Y, Z), (X, Y, Z)], 'alt': [(-X, -Y, ZB), (X, -Y, ZB), (X, -Y, Z), (-X, -Y, Z)]}
    for kk, c in sides.items():
        f = quad(bm, *c); map_quad(bm, f, R[kk], BU, c)
    xi, yi, zi = X - i, Y - i, Z - i
    ins = quad(bm, (-xi, yi, zi), (xi, yi, zi), (xi, -yi, zi), (-xi, -yi, zi))
    map_quad(bm, ins, R['kapakici'], BU, [(xi, -yi, zi), (-xi, -yi, zi), (-xi, yi, zi), (xi, yi, zi)])
    rest = [quad(bm, (-xi, -yi, ZB), (-xi, -yi, zi), (xi, -yi, zi), (xi, -yi, ZB)), quad(bm, (xi, -yi, ZB), (xi, -yi, zi), (xi, yi, zi), (xi, yi, ZB)),
            quad(bm, (xi, yi, ZB), (xi, yi, zi), (-xi, yi, zi), (-xi, yi, ZB)), quad(bm, (-xi, yi, ZB), (-xi, yi, zi), (-xi, -yi, zi), (-xi, -yi, ZB)),
            quad(bm, (-X, -Y, ZB), (-xi, -yi, ZB), (xi, -yi, ZB), (X, -Y, ZB)), quad(bm, (X, -Y, ZB), (xi, -yi, ZB), (xi, yi, ZB), (X, Y, ZB)),
            quad(bm, (X, Y, ZB), (xi, yi, ZB), (-xi, yi, ZB), (-X, Y, ZB)), quad(bm, (-X, Y, ZB), (-xi, yi, ZB), (-xi, -yi, ZB), (-X, -Y, ZB))]
    fill_uv(bm, rest, bsw(1))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    objs.append(new_obj('SM_Kutu_Kapak', bm, [mk], root))
    bm = bmesh.new(); fs = add_box(bm, (0, 0, ZB / 2), (2 * X, 2 * Y, ZB)); bm.normal_update(); fill_uv(bm, fs, bsw(1))
    for f in fs:
        if f.normal.z < -0.99: map_quad(bm, f, R['arka'], BU, [(X, -Y, 0), (-X, -Y, 0), (-X, Y, 0), (X, Y, 0)])
    objs.append(new_obj('SM_Kutu_Taban', bm, [mk], root))
    objs.append(build_tray(mk, root))
    # bölme: HDMI ve güç kablosu (sarılı) + hızlı başlangıç kitapçığı
    (cx, cy, fl), (cw, ch) = pocket_center('bolme')
    for name, kx, plug in (('SM_Soyo_HDMI', cx - 0.13, 'hdmi'), ('SM_Soyo_Guc', cx - 0.02, 'guc')):
        bm = bmesh.new()
        for k in range(3):
            fill_uv(bm, add_torus(bm, (kx, cy, fl + 0.003 + k * 0.0048), 0.019, 0.0024, 40, 6), bsw(7))
        if plug == 'hdmi':
            fill_uv(bm, add_box(bm, (kx + 0.030, cy, fl + 0.005), (0.018, 0.012, 0.006)), bsw(7))
            fill_uv(bm, add_box(bm, (kx + 0.043, cy, fl + 0.005), (0.009, 0.010, 0.0035)), bsw(3))
        else:
            fill_uv(bm, add_box(bm, (kx + 0.030, cy, fl + 0.006), (0.020, 0.016, 0.010)), bsw(7))
            for s in (-1, 1): fill_uv(bm, add_cyl(bm, (kx + 0.046, cy + s * 0.0045, fl + 0.006), 0.0012, 0.012, 'X', 8), bsw(3))
        objs.append(new_obj(name, bm, [mk], root))
    bm = bmesh.new(); kw, kh = 0.034, 0.050; kx2 = cx + 0.12
    fs = add_box(bm, (kx2, cy, fl + 0.001), (kw, kh, 0.002)); bm.normal_update(); fill_uv(bm, fs, bsw(3))
    for f in fs:
        if f.normal.z > 0.99:
            z = fl + 0.002
            map_quad(bm, f, R['kitap'], BU, [(kx2 - kw / 2, cy - kh / 2, z), (kx2 + kw / 2, cy - kh / 2, z), (kx2 + kw / 2, cy + kh / 2, z), (kx2 - kw / 2, cy + kh / 2, z)])
    objs.append(new_obj('SM_Kitapcik', bm, [mk], root))
    # mühür: ön yandan kapağın üstünden arka yana tek bant (sol kenara yakın, görseli kapatmasın)
    bm = bmesh.new(); x0, x1, e, zt2, z0 = -0.195, -0.165, 0.0003, Z + 0.0003, ZB + 0.004
    Ly = 2 * (Y + e); Lz = zt2 - z0; tot = 2 * Lz + Ly
    mx, my, mw, mh = R['muhur']
    def seg(a_, b_, c_, d_, s0, s1):
        f = quad(bm, a_, b_, c_, d_); lay = bm.loops.layers.uv.verify()
        for l, (u, v) in zip(f.loops, ((s0, mh), (s0, 0), (s1, 0), (s1, mh))):
            l[lay].uv = BU.px(mx + u / tot * mw, my + v)
    seg((x0, -Y - e, z0), (x1, -Y - e, z0), (x1, -Y - e, zt2), (x0, -Y - e, zt2), 0, Lz)
    seg((x0, -Y - e, zt2), (x1, -Y - e, zt2), (x1, Y + e, zt2), (x0, Y + e, zt2), Lz, Lz + Ly)
    seg((x0, Y + e, zt2), (x1, Y + e, zt2), (x1, Y + e, z0), (x0, Y + e, z0), Lz + Ly, tot)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    objs.append(new_obj('SM_Muhur_Uzun', bm, [mseal], root))
    return objs

def make_product():
    clear()
    root = bpy.data.objects.new('SoyoOyunDuragi5', None); bpy.context.scene.collection.objects.link(root)
    build_console((0, 0, 0), root, prod_mat())
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\SoyoOyunDuragi5.blend")

def make_box():
    clear()
    root = bpy.data.objects.new('SoyoOyunDuragi5_Kutu', None); bpy.context.scene.collection.objects.link(root)
    mp = prod_mat()
    mk = mat_tex('MAT_Karton_SoyoKutu', 'T_SoyoOyunDuragi5_Kutu.png', 0.8)
    build_box(mk, root, mat_tex('MAT_Muhur_Soyo', 'T_SoyoOyunDuragi5_Kutu.png', 0.25))
    (cx, cy, fl), _ = pocket_center('konsol'); build_console((cx, cy, fl), root, mp)
    (px, py, pf), _ = pocket_center('kol'); build_pad((px, py, pf), math.pi / 2, root, mp)
    up = bpy.data.objects.new('Yon_Yukari', None); up.location = (0, Y, Z / 2); up.parent = root
    bpy.context.scene.collection.objects.link(up)
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\SoyoOyunDuragi5_Kutu.blend")
