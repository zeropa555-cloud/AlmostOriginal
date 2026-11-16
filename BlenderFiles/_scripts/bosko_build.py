# Bosko Pro 18V matkap seti: matkap + yedek batarya + şarj aleti, kitap gibi iki yana açılan iki kapaklı siyah çanta.
# MARKER bosko_v3
import bpy, bmesh, math
from mathutils import Matrix, Vector

_H = {}
exec(open(r"D:\Egitim\GitHub\AlmostOriginal\BlenderFiles\_scripts\saat_build.py", encoding="utf-8").read(), _H)
for _k in ('clear', 'mat_tex', 'UV', 'new_obj', 'fill_uv', 'add_box', 'add_cyl', 'preview', 'rrect', 'quad', 'export', 'preview', 'ITEMS', 'BL'):
    globals()[_k] = _H[_k]

PU = UV(4096)
P = {'sag': (0, 0, 1800, 2029), 'sol': (1850, 0, 1800, 2016), 'bat_yan': (0, 2100, 1100, 480), 'bat_on': (1150, 2100, 760, 474),
     'bat_ust': (1950, 2100, 620, 890), 'sj_ust': (0, 2650, 1150, 817), 'sj_on': (1200, 2650, 850, 470), 'sj_yan': (2100, 3050, 1050, 470)}
R = {'kapak': (0, 0, 1400, 1167), 'alt': (1450, 0, 1400, 1167), 'tepsi': (2900, 0, 1150, 958), 'kolyani': (0, 1250, 2000, 667),
     'altkenar': (2050, 1250, 2000, 667), 'kisa': (0, 1950, 2000, 667), 'sol_ic': (2050, 1950, 600, 1000), 'sag_ic': (2700, 1950, 600, 1000),
     'muhur': (0, 2700, 1000, 500)}
def sw(i): return PU.px(100 + i * 130 + 60, 3960)
S_DK, S_RUB, S_BLK, S_OR, S_MET, S_GRY = [sw(i) for i in range(6)]
S_CELIK, S_ALTIN, S_SARI, S_KIRMIZI, S_MAVI, S_BEYAZ, S_BUZLU = [sw(i) for i in range(6, 13)]

def uvset(bm, faces, region, u, v):
    lay = bm.loops.layers.uv.verify(); rx, ry, rw, rh = region
    for f in faces:
        for l in f.loops:
            c = l.vert.co; l[lay].uv = PU.px(rx + min(max(u(c), 0), 1) * rw, ry + min(max(v(c), 0), 1) * rh)

def prism(bm, pts, z0, z1, bev=0.0, bottom=True):
    A = [bm.verts.new((x, y, z0)) for x, y in pts]; B = [bm.verts.new((x, y, z1)) for x, y in pts]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n; bm.faces.new([A[i], A[j], B[j], B[i]])
    bm.faces.new(B); bm.faces.new(A[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bev > 0:
        rims = [e for e in bm.edges if (bottom and e.verts[0] in A and e.verts[1] in A) or (e.verts[0] in B and e.verts[1] in B)]
        bmesh.ops.bevel(bm, geom=rims, offset=bev, segments=3, profile=0.5, affect='EDGES', clamp_overlap=True)
    caps = [f for f in bm.faces if len(f.verts) > 4]
    bmesh.ops.triangulate(bm, faces=caps)
    bm.normal_update()

# ---------------- matkap ----------------
POLY = [(0.6587, 0.9933), (0.0497, 0.9933), (0.0184, 0.9655), (0.0140, 0.9559), (0.0162, 0.8199), (0.0227, 0.8103), (0.0691, 0.7711), (0.1015, 0.7615), (0.1091, 0.7548), (0.1199, 0.7337), (0.1436, 0.7165), (0.1523, 0.7031), (0.1501, 0.6667), (0.1544, 0.6628), (0.1523, 0.6513), (0.1566, 0.6437), (0.1544, 0.6322), (0.1587, 0.6245), (0.1566, 0.6149), (0.1609, 0.6111), (0.1587, 0.6034), (0.1631, 0.5996), (0.1609, 0.5920), (0.1652, 0.5881), (0.1631, 0.5805), (0.1674, 0.5766), (0.1652, 0.5709), (0.1695, 0.5670), (0.1695, 0.5536), (0.1739, 0.5498), (0.1717, 0.5460), (0.1760, 0.5421), (0.1739, 0.5364), (0.1847, 0.5115), (0.1825, 0.5077), (0.1890, 0.4981), (0.1933, 0.4713), (0.2041, 0.4502), (0.2041, 0.4368), (0.2084, 0.4330), (0.2063, 0.3985), (0.1857, 0.3764), (0.1685, 0.3688), (0.1080, 0.3707), (0.1037, 0.3669), (0.0994, 0.3688), (0.0821, 0.3630), (0.0626, 0.3515), (0.0205, 0.3142), (0.0054, 0.2950), (0.0054, 0.1073), (0.0313, 0.0766), (0.0821, 0.0393), (0.1058, 0.0316), (0.1166, 0.0335), (0.1210, 0.0297), (0.2721, 0.0297), (0.2797, 0.0230), (0.2819, 0.0115), (0.2916, 0.0048), (0.4384, 0.0048), (0.4460, 0.0134), (0.4438, 0.0230), (0.4536, 0.0316), (0.5680, 0.0297), (0.6004, 0.0393), (0.6523, 0.0718), (0.7408, 0.0699), (0.7505, 0.0766), (0.7527, 0.3238), (0.7408, 0.3343), (0.6523, 0.3324), (0.6199, 0.3534), (0.5983, 0.3764), (0.5896, 0.3784), (0.5821, 0.3851), (0.5842, 0.3889), (0.5691, 0.4023), (0.5583, 0.4253), (0.5583, 0.4904), (0.5400, 0.5029), (0.4903, 0.5029), (0.4546, 0.5326), (0.4482, 0.5479), (0.4503, 0.5536), (0.4460, 0.5575), (0.4482, 0.5651), (0.4438, 0.5690), (0.4460, 0.5766), (0.4417, 0.5805), (0.4417, 0.5977), (0.4374, 0.6015), (0.4395, 0.6092), (0.4330, 0.6245), (0.4352, 0.6322), (0.4309, 0.6360), (0.4330, 0.6418), (0.4266, 0.6552), (0.4287, 0.6628), (0.4179, 0.6954), (0.4222, 0.7107), (0.4320, 0.7193), (0.4708, 0.7251), (0.4946, 0.7443), (0.5162, 0.7481), (0.5810, 0.7481), (0.6048, 0.7634), (0.6220, 0.7634), (0.6458, 0.7768), (0.6857, 0.8103), (0.6944, 0.8238), (0.6944, 0.9598), (0.6879, 0.9693)]
CH = {'u0': 0.7538, 'u1': 0.8942, 'ub': 1.0, 'vc': 0.1877, 'r0': 0.1054, 'r1': 0.0575, 'rb': 0.0192}
DH = 0.22; DL = DH * 463 / 522; DW = 0.065

def drill_bm():
    pts = [((u - 0.5) * DL, (1 - v) * DH) for u, v in POLY]      # (x, z)
    area = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
    if area < 0: pts.reverse()
    bm = bmesh.new()
    # siluet XZ düzleminde: önce XY'de kur, sonra döndür
    prism(bm, pts, -DW / 2, DW / 2, 0.009)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))   # y -> z, z -> -y
    bm.normal_update()
    sag = lambda c: c.x / DL + 0.5
    vz = lambda c: 1 - c.z / DH
    fa = list(bm.faces)
    uvset(bm, [f for f in fa if f.normal.y < -0.25], P['sag'], sag, vz)
    uvset(bm, [f for f in fa if f.normal.y > 0.25], P['sol'], lambda c: 0.5 - c.x / DL, vz)
    fill_uv(bm, [f for f in fa if abs(f.normal.y) <= 0.25], S_DK)
    # mandren (koni) ve uç
    zc = (1 - CH['vc']) * DH; x0 = (CH['u0'] - 0.5) * DL; x1 = (CH['u1'] - 0.5) * DL; xb = (CH['ub'] - 0.5) * DL
    rot = Matrix.Rotation(math.pi / 2, 4, 'Y')
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=CH['r0'] * DH, radius2=CH['r1'] * DH, depth=x1 - x0,
                              matrix=Matrix.Translation(((x0 + x1) / 2, 0, zc)) @ rot)
    fs = [f for f in bm.faces if all(v in r['verts'] for v in f.verts)]
    r2 = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=CH['rb'] * DH, radius2=CH['rb'] * DH * 0.4, depth=xb - x1,
                               matrix=Matrix.Translation(((x1 + xb) / 2, 0, zc)) @ rot)
    fs += [f for f in bm.faces if all(v in r2['verts'] for v in f.verts)]
    bm.normal_update()
    uvset(bm, fs, P['sag'], sag, vz)
    for f in bm.faces: f.smooth = True
    return bm

def place(bm, lay_flat, off):
    if lay_flat:   # sağ yüz (sağ görünüş) yukarı bakar, üst kenar +Y'ye
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(-math.pi / 2, 3, 'X'))
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector(off))

def battery_bm():
    L_, W_, H_ = 0.105, 0.077, 0.057
    bm = bmesh.new(); fs = add_box(bm, (0, 0, H_ / 2), (L_, W_, H_)); bm.normal_update()
    bmesh.ops.bevel(bm, geom=list({e for f in fs for e in f.edges}), offset=0.005, segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)
    bm.normal_update(); fa = list(bm.faces)
    uvset(bm, [f for f in fa if f.normal.z > 0.6], P['bat_ust'], lambda c: (W_ / 2 - c.y) / W_, lambda c: (L_ / 2 - c.x) / L_)
    uvset(bm, [f for f in fa if f.normal.y < -0.6], P['bat_yan'], lambda c: (c.x + L_ / 2) / L_, lambda c: (H_ - c.z) / H_)
    uvset(bm, [f for f in fa if f.normal.y > 0.6], P['bat_yan'], lambda c: (L_ / 2 - c.x) / L_, lambda c: (H_ - c.z) / H_)
    uvset(bm, [f for f in fa if abs(f.normal.x) > 0.6], P['bat_on'], lambda c: (c.y + W_ / 2) / W_ if c.x > 0 else (W_ / 2 - c.y) / W_, lambda c: (H_ - c.z) / H_)
    fill_uv(bm, [f for f in fa if f.normal.z < -0.6 or (max(abs(f.normal.x), abs(f.normal.y), abs(f.normal.z)) <= 0.6)], S_DK)
    return bm

def charger_bm():
    L_, W_, H_ = 0.14, 0.088, 0.05
    bm = bmesh.new(); fs = add_box(bm, (0, 0, H_ / 2), (L_, W_, H_)); bm.normal_update()
    bmesh.ops.bevel(bm, geom=list({e for f in fs for e in f.edges}), offset=0.006, segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)
    bm.normal_update(); fa = list(bm.faces)
    uvset(bm, [f for f in fa if f.normal.z > 0.6], P['sj_ust'], lambda c: (c.x + L_ / 2) / L_, lambda c: (W_ / 2 - c.y) / W_)
    uvset(bm, [f for f in fa if abs(f.normal.y) > 0.6], P['sj_yan'], lambda c: (c.x + L_ / 2) / L_ if c.y < 0 else (L_ / 2 - c.x) / L_, lambda c: (H_ - c.z) / H_)
    uvset(bm, [f for f in fa if abs(f.normal.x) > 0.6], P['sj_on'], lambda c: (W_ / 2 - c.y) / W_ if c.x < 0 else (c.y + W_ / 2) / W_, lambda c: (H_ - c.z) / H_)
    fill_uv(bm, [f for f in fa if f.normal.z < -0.6 or (max(abs(f.normal.x), abs(f.normal.y), abs(f.normal.z)) <= 0.6)], S_DK)
    return bm

def prod_mat(): return mat_tex('MAT_BoskoMatkap', 'T_BoskoProMatkap.png', 0.55, 0.0)

# ---------------- çanta ----------------
CW, CD, ZB, ZT = 0.42, 0.36, 0.05, 0.10          # genişlik, derinlik, gövde üstü, kapak üstü
CHAM = 0.022; SEAM = 0.0008
def tuv(u, v): return ((u - 0.5) * CW, (0.5 - v) * CD)
IW, IH = 1374.0, 1145.0
def tpx(px, py): return tuv(px / IW, py / IH)
DRILL_C = tpx(495, 437); BAT_C = tpx(1107, 252); BAT_S = (0.108, 0.099); SJ_C = tpx(1010, 595); SJ_S = (0.168, 0.094)
FLOOR = 0.010

def outline(): return rrect(CW, CD, 0.028, 6)
def body_outline(): return rrect(CW - 0.006, CD - 0.006, 0.025, 6)     # gövde kapaktan 3 mm içeride: arada gölge çizgisi

def side_uv(bm, faces):
    vz = lambda c: (ZT - c.z) / ZT
    for f in faces:
        n = f.normal
        if abs(n.z) > 0.7: continue
        if abs(n.y) >= abs(n.x):
            if n.y > 0: uvset(bm, [f], R['kolyani'], lambda c: (CW / 2 - c.x) / CW, vz)
            else: uvset(bm, [f], R['altkenar'], lambda c: (c.x + CW / 2) / CW, vz)
        else:
            if n.x < 0: uvset(bm, [f], R['kisa'], lambda c: (CD / 2 - c.y) / CD, vz)
            else: uvset(bm, [f], R['kisa'], lambda c: (c.y + CD / 2) / CD, vz)

def door_pts(sx, t=0.0):
    o = rrect(CW - 2 * t, CD - 2 * t, 0.028 - t * 0.8, 6); sm = SEAM + t; hy = CD / 2 - t
    if sx < 0:
        tl = [p for p in o if p[0] < 0 and p[1] > 0]; bl = [p for p in o if p[0] < 0 and p[1] < 0]
        return tl + bl + [(-sm, -hy), (-sm, hy)]
    br = [p for p in o if p[0] > 0 and p[1] < 0]; tr = [p for p in o if p[0] > 0 and p[1] > 0]
    return br + tr + [(sm, hy), (sm, -hy)]

ZI = ZT - 0.008; RIM = 0.008          # kapak içi çukur: tabanı ZI'de, kenar duvarı RIM kalınlığında

# ---------------- çantadaki aksesuarlar (gerçek parça) ----------------
def cone_y(bm, x, y0, y1, z, r0, r1, seg):
    """y0'dan y1'e (y1 > y0 ya da < y0) uzanan koni/silindir."""
    L = abs(y1 - y0); ang = -math.pi / 2 if y1 > y0 else math.pi / 2
    res = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r0, radius2=r1, depth=L,
                                matrix=Matrix.Translation((x, (y0 + y1) / 2, z)) @ Matrix.Rotation(ang, 4, 'X'))
    return [f for f in bm.faces if all(v in res['verts'] for v in f.verts)]

def paint(bm, fs, uv, mi):
    fill_uv(bm, fs, uv)
    for f in fs: f.material_index = mi; f.smooth = True

def bevel_faces(bm, fs, off):
    ed = list({e for f in fs for e in f.edges}); before = set(bm.faces) - set(fs)
    bmesh.ops.bevel(bm, geom=ed, offset=off, segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)
    return [f for f in bm.faces if f not in before]

def bit(bm, x, yb, yt, zc, d, kind):
    """Yatık uç: yb şaft ucu, yt kesici uç. zc eksen yüksekliği. kind: matkap / tornavida / lokma."""
    r = d / 2; s = 1 if yt > yb else -1; L = abs(yt - yb); fs = []
    if kind == 'matkap':
        fs += cone_y(bm, x, yb, yb + s * L * 0.86, zc, r, r, 10)
        fs += cone_y(bm, x, yb + s * L * 0.86, yt, zc, r, r * 0.12, 10)
        # helis izlenimi: gövde boyunca ince halkalar
        n = max(3, int(L * 0.86 / (d * 2.2)))
        for i in range(n):
            yy = yb + s * L * 0.30 + s * (L * 0.54) * i / max(n - 1, 1)
            fs += cone_y(bm, x, yy, yy + s * d * 0.5, zc, r * 1.06, r * 1.06, 10)
    elif kind == 'tornavida':
        fs += cone_y(bm, x, yb, yb + s * L * 0.62, zc, r, r, 6)
        fs += cone_y(bm, x, yb + s * L * 0.62, yb + s * L * 0.72, zc, r * 0.9, r * 0.55, 8)
        fs += cone_y(bm, x, yb + s * L * 0.72, yt, zc, r * 0.55, r * 0.16, 4)
    else:
        fs += cone_y(bm, x, yb, yb + s * L * 0.45, zc, r * 0.78, r * 0.78, 12)
        fs += cone_y(bm, x, yb + s * L * 0.45, yt, zc, r, r, 6)
    return fs

def door_tools(bm, sx, mi_m, mi_k):
    """Kapak içindeki aletler. Kapalıyken çukur tavanından aşağı sarkar; kapak açılınca yukarı bakar."""
    if sx < 0: X = lambda u: -u * CW / 2
    else: X = lambda u: CW / 2 * (1 - u)
    Y = lambda v: CD / 2 - v * CD
    down = lambda h: ZI - h            # çukur tabanından h kadar içeri
    if sx < 0:
        # sol kapak: 8 matkap ucu (incelen/kalınlaşan) + tutucu çubuk + 3 panç
        bar = add_box(bm, (X(0.5), Y(0.54), down(0.0045)), (CW / 2 * 0.84, CD * 0.06, 0.009))
        paint(bm, bevel_faces(bm, bar, 0.003), S_RUB, mi_k)
        for i, u in enumerate((0.14, 0.24, 0.34, 0.44, 0.54, 0.65, 0.76, 0.87)):
            d = 0.003 + i * 0.001; top = 0.19 - i * 0.012
            paint(bm, bit(bm, X(u), Y(0.56), Y(top), down(d / 2 + 0.0015), d, 'matkap'), S_CELIK, mi_m)
        for u in (0.2, 0.5, 0.8):
            c = (X(u), Y(0.76), down(0.011)); R = 0.022
            fs = add_cyl(bm, c, R, 0.022, 'Z', 28)
            paint(bm, fs, S_ALTIN, mi_m)
            lay = bm.loops.layers.uv.verify()
            # dişli ağız: ağız kenarında küçük dişler
            for k in range(14):
                a = 2 * math.pi * k / 14
                t = bmesh.ops.create_cone(bm, cap_ends=True, segments=3, radius1=0.0028, radius2=0.0002, depth=0.004,
                                          matrix=Matrix.Translation((c[0] + R * 0.93 * math.cos(a), c[1] + R * 0.93 * math.sin(a), down(0.024))) @ Matrix.Rotation(math.pi, 4, 'X'))
                paint(bm, [f for f in bm.faces if all(v in t['verts'] for v in f.verts)], S_ALTIN, mi_m)
            hole = add_cyl(bm, (c[0], c[1], down(0.0222)), R * 0.86, 0.0006, 'Z', 28)      # içi koyu: oyuk görünümü
            paint(bm, hole, S_BLK, mi_k)
            arb = add_cyl(bm, (c[0], c[1], down(0.0235)), 0.0035, 0.0035, 'Z', 10)
            paint(bm, arb, S_CELIK, mi_m)
    else:
        rows = (0.165, 0.33, 0.49, 0.65, 0.815)
        us = [0.15 + i * 0.112 for i in range(7)]
        for ri, v in enumerate(rows):
            vb = v + 0.075
            bar = add_box(bm, (X(0.5), Y(vb), down(0.0035)), (CW / 2 * 0.84, CD * 0.04, 0.007))
            paint(bm, bevel_faces(bm, bar, 0.0025), S_RUB, mi_k)
            for j, u in enumerate(us):
                if ri < 3: d, kind, top = 0.0078, 'tornavida', v - 0.03
                elif ri == 3: d, kind, top = 0.0082, 'tornavida', v - 0.01
                else: d, kind, top = 0.011 + j * 0.0009, 'lokma', v - j * 0.004
                paint(bm, bit(bm, X(u), Y(vb), Y(top), down(d / 2 + 0.0012), d, kind), S_CELIK, mi_m)

def tray_tools(bm, mi_m, mi_k):
    """Tepsideki uç sırası ve dübel kutusu (tepsi üstünde)."""
    X = lambda u: (u - 0.5) * CW; Y = lambda v: (0.5 - v) * CD; z0 = ZB - 0.0005
    bar = add_box(bm, (X(0.725), Y(0.865), z0 + 0.0035), (0.42 * 0.39, CD * 0.045, 0.007))
    paint(bm, bevel_faces(bm, bar, 0.0025), S_RUB, mi_k)
    for i in range(8):
        u = 0.555 + i * 0.049
        paint(bm, bit(bm, X(u), Y(0.865), Y(0.735), z0 + 0.0045, 0.0065, 'tornavida'), S_CELIK, mi_m)
    # dübel kutusu: buzlu plastik tekne, 3 ara bölme, her bölmede 2 renkli dübel
    x0, x1, y0, y1 = X(0.085), X(0.46), Y(0.93), Y(0.725); h = 0.014
    cx, cy, w, dpt = (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0
    fs = add_box(bm, (cx, cy, z0 + 0.0015), (w, dpt, 0.003))
    for yy in (y0 + 0.0015, y1 - 0.0015): fs += add_box(bm, (cx, yy, z0 + h / 2), (w, 0.003, h))
    for xx in (x0 + 0.0015, x1 - 0.0015): fs += add_box(bm, (xx, cy, z0 + h / 2), (0.003, dpt, h))
    for k in (1, 2, 3): fs += add_box(bm, (x0 + w * k / 4, cy, z0 + h / 2 - 0.001), (0.0025, dpt - 0.004, h - 0.002))
    paint(bm, bevel_faces(bm, fs, 0.0008), S_BUZLU, mi_k)
    for k, col in enumerate((S_SARI, S_KIRMIZI, S_MAVI, S_BEYAZ)):
        for j in (-1, 1):
            xx = x0 + w * (k + 0.5) / 4 + j * w * 0.055
            d = []
            d += cone_y(bm, xx, y0 + 0.008, y1 - 0.016, z0 + 0.0075, 0.0042, 0.0034, 8)
            d += cone_y(bm, xx, y1 - 0.016, y1 - 0.009, z0 + 0.0075, 0.0055, 0.0055, 8)
            for t in range(4):
                yy = y0 + 0.014 + t * (dpt - 0.032) / 3
                d += cone_y(bm, xx, yy, yy + 0.003, z0 + 0.0075, 0.0049, 0.0049, 8)
            paint(bm, d, col, mi_k)

def add_hardware(bm):
    """Gerçek kilit mandalları (ön) ve menteşe boğumları (iki kısa kenar)."""
    yf = -(CD - 0.006) / 2
    before = set(bm.faces)
    hw = []
    for x in (-0.134, 0.134):                     # dokudaki mandal izlerinin tam üstü
        hw += add_box(bm, (x, yf - 0.006, 0.034), (0.050, 0.012, 0.040))       # gövde tabanı
        hw += add_box(bm, (x, yf - 0.011, 0.058), (0.044, 0.008, 0.028))       # kapağa binen dil
    xo = (CW - 0.006) / 2
    for sx in (-1, 1):
        for y in (-0.11, 0.0, 0.11):
            hw += add_cyl(bm, (sx * (xo + 0.004), y, ZB), 0.0065, 0.05, 'Y', 16)
    for x in (-0.1, 0.1):                         # alt ayaklar
        for y in (-0.12, 0.12):
            hw += add_box(bm, (x, y, -0.0025), (0.05, 0.03, 0.005))
    ed = list({e for f in hw for e in f.edges})
    bmesh.ops.bevel(bm, geom=ed, offset=0.0025, segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)
    bm.normal_update()
    new = [f for f in bm.faces if f not in before]
    for f in new: f.smooth = True
    fill_uv(bm, new, S_RUB)
    return new

def build_case(root, mk, mseal):
    objs = []
    mmet = mat_tex('MAT_Metal_Bosko', 'T_BoskoProMatkap_Kutu.png', 0.32, 0.75)
    # gövde (üstü açık): duvarlar + alt
    bm = bmesh.new(); prism(bm, body_outline(), 0.0, ZB, 0.005)
    for f in [f for f in bm.faces if f.normal.z > 0.9 and f.calc_center_median().z > ZB - 0.001]: bm.faces.remove(f)
    fa = list(bm.faces); side_uv(bm, fa)
    uvset(bm, [f for f in fa if f.normal.z < -0.7], R['alt'], lambda c: (CW / 2 - c.x) / CW, lambda c: (CD / 2 - c.y) / CD)
    fill_uv(bm, [f for f in fa if f.normal.z > 0.7], S_BLK)
    add_hardware(bm)
    objs.append(new_obj('SM_Kutu_Taban', bm, [mk], root))
    # kapaklar
    for name, sx, inner in (('SM_Kutu_Kapak', -1, 'sol_ic'), ('SM_Kutu_Kapak2', 1, 'sag_ic')):
        bm = bmesh.new(); prism(bm, door_pts(sx), ZI, ZT, 0.006, bottom=False)
        # kenar halkası: ZB..ZI arası dış duvar, iç duvar ve alt kenar
        O = door_pts(sx); I = door_pts(sx, RIM); n = len(O); zb = ZB + 0.0015
        Ob = [bm.verts.new((x, y, zb)) for x, y in O]; Ot = [bm.verts.new((x, y, ZI)) for x, y in O]
        Ib = [bm.verts.new((x, y, zb)) for x, y in I]; It = [bm.verts.new((x, y, ZI)) for x, y in I]
        ccx = sum(p[0] for p in O) / n; ccy = sum(p[1] for p in O) / n
        def face(vs, want):
            f = bm.faces.new(vs); f.normal_update(); c = f.calc_center_median()
            out = Vector((c.x - ccx, c.y - ccy, 0))
            d = f.normal.z if want == 'down' else f.normal.dot(out) * (1 if want == 'out' else -1)
            if d < 0: f.normal_flip()
            return f
        for i in range(n):
            j = (i + 1) % n
            face([Ob[i], Ob[j], Ot[j], Ot[i]], 'out'); face([Ib[i], Ib[j], It[j], It[i]], 'in')
            face([Ob[i], Ob[j], Ib[j], Ib[i]], 'down')
        bm.normal_update()
        fa = list(bm.faces)
        seam = lambda f: abs(f.normal.x) > 0.9 and abs(f.calc_center_median().x) < 0.01
        inner_wall = lambda f: abs(f.normal.z) < 0.7 and ((f.calc_center_median().x - ccx) * f.normal.x + (f.calc_center_median().y - ccy) * f.normal.y) < 0
        side_uv(bm, [f for f in fa if not seam(f) and not inner_wall(f)])
        fill_uv(bm, [f for f in fa if seam(f) or inner_wall(f)], S_BLK)
        uvset(bm, [f for f in fa if f.normal.z > 0.7], R['kapak'], lambda c: (c.x + CW / 2) / CW, lambda c: (CD / 2 - c.y) / CD)
        hx = sx * CW / 2
        uvset(bm, [f for f in fa if f.normal.z < -0.7 and f.calc_center_median().z > ZI - 0.001], R[inner],
              (lambda c: -c.x / (CW / 2)) if sx < 0 else (lambda c: (CW / 2 - c.x) / (CW / 2)), lambda c: (CD / 2 - c.y) / CD)
        fill_uv(bm, [f for f in fa if f.normal.z < -0.7 and f.calc_center_median().z < ZI - 0.001], S_BLK)
        door_tools(bm, sx, 1, 0)
        objs.append(new_obj(name, bm, [mk, mmet], root))
        mkr = bpy.data.objects.new('Kapak_Mentese' if sx < 0 else 'Kapak2_Mentese', None); mkr.location = (hx, 0, ZB); mkr.parent = root
        bpy.context.scene.collection.objects.link(mkr)
    # tepsi: üst yüz (çukurlu) + çukur duvarları ve tabanları
    bm = bmesh.new()
    ov = [bm.verts.new((x, y, ZB - 0.0005)) for x, y in body_outline()]
    edges = [bm.edges.new((ov[i], ov[(i + 1) % len(ov)])) for i in range(len(ov))]
    holes = []
    dpts = [((u - 0.5) * DL * 1.04 + DRILL_C[0], (1 - v) * DH * 1.04 - DH * 1.04 / 2 + DRILL_C[1]) for u, v in POLY]
    holes.append((dpts, FLOOR))
    for (cx, cy), (w, h), fl in ((BAT_C, BAT_S, FLOOR), (SJ_C, SJ_S, FLOOR + 0.006)):
        holes.append(([(x + cx, y + cy) for x, y in rrect(w, h, 0.008, 4)], fl))
    loops = []
    for pts, fl in holes:
        vs = [bm.verts.new((x, y, ZB - 0.0005)) for x, y in pts]
        edges += [bm.edges.new((vs[i], vs[(i + 1) % len(vs)])) for i in range(len(vs))]
        loops.append((vs, fl))
    res = bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=edges)
    top = [g for g in res['geom'] if isinstance(g, bmesh.types.BMFace)]
    for f in top:
        f.normal_update()
        if f.normal.z < 0: f.normal_flip()
    tray = lambda fs: uvset(bm, fs, R['tepsi'], lambda c: (c.x + CW / 2) / CW, lambda c: (CD / 2 - c.y) / CD)
    tray(top)
    for vs, fl in loops:
        vb = [bm.verts.new((v.co.x, v.co.y, fl)) for v in vs]; n = len(vs); walls = []
        cx = sum(v.co.x for v in vs) / n; cy = sum(v.co.y for v in vs) / n
        for i in range(n):
            j = (i + 1) % n; w = bm.faces.new([vs[i], vs[j], vb[j], vb[i]]); w.normal_update()
            fc = w.calc_center_median()
            if w.normal.dot(Vector((cx - fc.x, cy - fc.y, 0))) < 0: w.normal_flip()
            walls.append(w)
        fill_uv(bm, walls, PU.px(100 + 4 * 130 + 60, 3960))
        res2 = bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=[e for e in bm.edges if e.verts[0] in vb and e.verts[1] in vb])
        fl_f = [g for g in res2['geom'] if isinstance(g, bmesh.types.BMFace)]
        for f in fl_f:
            f.normal_update()
            if f.normal.z < 0: f.normal_flip()
        fill_uv(bm, fl_f, PU.px(100 + 5 * 130 + 60, 3960))
    tray_tools(bm, 1, 0)
    objs.append(new_obj('SM_Kutu_Tepsi', bm, [mk, mmet], root))
    # tutma kolu (+Y kenarında, yatay)
    bm = bmesh.new(); yb = CD / 2 - 0.003
    # menteşe yuvaları (gövdenin arka duvarında) + yatık D sap
    for sx in (-1, 1):
        add_box(bm, (sx * 0.084, yb + 0.012, 0.040), (0.034, 0.024, 0.030))
        add_box(bm, (sx * 0.080, yb + 0.032, 0.066), (0.022, 0.034, 0.040))
    add_box(bm, (0, yb + 0.060, 0.080), (0.186, 0.030, 0.026))
    bm.normal_update()
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.0045, segments=3, profile=0.5, affect='EDGES', clamp_overlap=True)
    for f in bm.faces: f.smooth = True
    fill_uv(bm, bm.faces, S_RUB)
    objs.append(new_obj('SM_Canta_Kol', bm, [mk], root))
    # mühür: iki kapağın birleşim çizgisini kesen etiket (boyuna 4 dilim)
    bm = bmesh.new(); x0, x1, y0, y1, z = -0.045, 0.045, -0.075, -0.030, ZT + 0.0004
    n = 4; mx, my, mw, mh = R['muhur']
    lay = bm.loops.layers.uv.verify()
    row0 = [bm.verts.new((x0 + (x1 - x0) * i / n, y0, z)) for i in range(n + 1)]
    row1 = [bm.verts.new((x0 + (x1 - x0) * i / n, y1, z)) for i in range(n + 1)]
    for i in range(n):
        f = bm.faces.new([row0[i], row0[i + 1], row1[i + 1], row1[i]])
        for l in f.loops:
            c = l.vert.co; l[lay].uv = PU.px(mx + (c.x - x0) / (x1 - x0) * mw, my + (y1 - c.y) / (y1 - y0) * mh)
    objs.append(new_obj('SM_Muhur_Uzun', bm, [mseal], root))
    return objs

def make_product():
    clear()
    root = bpy.data.objects.new('BoskoProMatkap', None); bpy.context.scene.collection.objects.link(root)
    m = prod_mat(); bm = drill_bm(); new_obj('SM_Bosko_Matkap', bm, [m], root)
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\BoskoProMatkap.blend")

def make_box():
    clear()
    root = bpy.data.objects.new('BoskoProMatkap_Kutu', None); bpy.context.scene.collection.objects.link(root)
    mp = prod_mat()
    mk = mat_tex('MAT_Canta_Bosko', 'T_BoskoProMatkap_Kutu.png', 0.75)
    build_case(root, mk, mat_tex('MAT_Muhur_Bosko', 'T_BoskoProMatkap_Kutu.png', 0.25))
    bm = drill_bm(); place(bm, True, (DRILL_C[0], DRILL_C[1] - DH / 2, FLOOR + DW / 2)); new_obj('SM_Bosko_Matkap', bm, [mp], root)
    bm = battery_bm(); bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(-math.pi / 2, 3, 'X'))
    bmesh.ops.translate(bm, verts=bm.verts, vec=(BAT_C[0], BAT_C[1] - 0.057 / 2, FLOOR + 0.077 / 2)); new_obj('SM_Bosko_Batarya', bm, [mp], root)
    bm = charger_bm(); bmesh.ops.translate(bm, verts=bm.verts, vec=(SJ_C[0], SJ_C[1], FLOOR + 0.006)); new_obj('SM_Bosko_Sarj', bm, [mp], root)
    up = bpy.data.objects.new('Yon_Yukari', None); up.location = (0, CD / 2, ZT / 2); up.parent = root
    bpy.context.scene.collection.objects.link(up)
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\BoskoProMatkap_Kutu.blend")

def open_preview(t=1.0):
    """Önizleme için kapakları menteşeden aç (oyundaki gibi)."""
    for name, mk, sx in (('SM_Kutu_Kapak', 'Kapak_Mentese', -1), ('SM_Kutu_Kapak2', 'Kapak2_Mentese', 1)):
        o = bpy.data.objects[name]; h = bpy.data.objects[mk].location
        ang = sx * math.pi * t   # sol: Y ekseni etrafında +, dışa doğru yukarı kalkar
        M = Matrix.Translation(h) @ Matrix.Rotation(ang, 4, 'Y') @ Matrix.Translation(-h)
        o.matrix_world = M
