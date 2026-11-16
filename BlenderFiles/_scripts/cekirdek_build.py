# Kayısı Çekirdek: çekirdek biçimli şarj kutusu + 2 kulaklık + kutu. Ortak yardımcılar saat_build.py'den.
# MARKER cekirdek_v6
import bpy, bmesh, math
from mathutils import Matrix, Vector

_H = {}
exec(open(r"D:\Egitim\GitHub\AlmostOriginal\BlenderFiles\_scripts\saat_build.py", encoding="utf-8").read(), _H)
for _k in ('clear', 'mat_tex', 'mat_col', 'UV', 'new_obj', 'fill_uv', 'map_quad', 'add_box', 'add_cyl', 'add_torus', 'quad', 'export', 'preview', 'ITEMS', 'BL'):
    globals()[_k] = _H[_k]
_D = {}
exec(open(r"D:\Egitim\GitHub\AlmostOriginal\BlenderFiles\_scripts\detay_build.py", encoding="utf-8").read(), _D)
add_decals, USB = _D['add_decals'], _D['USB']
MIC = (700, 0, 80, 80)

# ---------------- şarj kutusu + kulaklıklar ----------------
RX, RY, RZ = 0.030, 0.023, 0.013          # 60 x 46 x 26 mm
ZC = RZ                                   # merkez (alt z=0'a oturur)
SPLIT = 0.0156                            # kapak çizgisi (alttan)
PU = UV(2048)
def psw(i): return PU.px(100 + i * 130 + 60, 1760)
S_WH, S_IN, S_SLOT, S_MESH, S_OR, S_MET, S_DARK = [psw(i) for i in range(7)]
EB_X, EB_Y, EB_R, EB_RZ = 0.0135, 0.002, 0.0098, 0.0083
EB_Z = SPLIT - 0.001

def pmap(bm, faces, region, fn):
    lay = bm.loops.layers.uv.verify(); rx, ry, rw, rh = region
    for f in faces:
        for l in f.loops:
            u, v = fn(l.vert.co); l[lay].uv = PU.px(rx + u * rw, ry + v * rh)

def pebble(bm):
    """Çekirdek: basık elips, üstte boyuna sırt."""
    r = bmesh.ops.create_uvsphere(bm, u_segments=48, v_segments=24, radius=1.0)
    for v in r['verts']:
        x, y, z = v.co
        zz = z * RZ
        if z > 0: zz += 0.0011 * math.exp(-(y * RY / 0.007) ** 2) * z   # sırt
        v.co = Vector((x * RX, y * RY, zz + ZC))
    return r['verts']

def surf_y(x, z):
    """Arka yüzeyin (y>0) verilen x,z'deki y değeri (elips)."""
    k = 1 - (x / RX) ** 2 - ((z - ZC) / RZ) ** 2
    return RY * math.sqrt(max(k, 0.0))

HR = 0.00085

def curved_decal(bm, xc, zc, w, h, region, mat_index, nu=8, nv=4):
    """Arka yüze (y>0) eğriyi izleyen çıkartma: ızgara, her köşe yüzeye oturtulur (0.06 mm dışarıda)."""
    lay = bm.loops.layers.uv.verify(); rx, ry, rw, rh = region
    TW_, TH_ = 1024, 512
    grid = []
    for j in range(nv + 1):
        row = []
        for i in range(nu + 1):
            u, v = i / nu, j / nv
            x = xc + (0.5 - u) * w          # arkadan bakan için sağ = -x
            z = zc + (0.5 - v) * h
            y = surf_y(x, z)
            n = Vector((x / RX ** 2, y / RY ** 2, (z - ZC) / RZ ** 2)).normalized()
            row.append((bm.verts.new(Vector((x, y, z)) + n * 0.00006), u, v))
        grid.append(row)
    for j in range(nv):
        for i in range(nu):
            q = [grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]]
            f = bm.faces.new([a[0] for a in q]); f.material_index = mat_index; f.smooth = True
            for l, (_, u, v) in zip(f.loops, q): l[lay].uv = ((rx + u * rw) / TW_, 1 - (ry + v * rh) / TH_)
            f.normal_update()
            if f.normal.y < 0: f.normal_flip()

def back_pt(x, z, lift):
    y = surf_y(x, z)
    n = Vector((x / RX ** 2, y / RY ** 2, (z - ZC) / RZ ** 2)).normalized()
    return Vector((x, y, z)) + n * lift, n

def stadium_rim(bm, xc, zc, w, h, r, lift, uv, seg=48, ring=6):
    """Arka yüzde, yüzeyi izleyen stadyum biçimli metal çerçeve (ince boru)."""
    hr = h / 2; dx = w / 2 - hr
    L = 2 * (2 * dx) + 2 * math.pi * hr
    pts = []
    for k in range(seg):
        t = L * k / seg
        if t < 2 * dx: x, z = xc - dx + t, zc + hr
        elif t < 2 * dx + math.pi * hr:
            a = (t - 2 * dx) / hr; x, z = xc + dx + hr * math.sin(a), zc + hr * math.cos(a)
        elif t < 4 * dx + math.pi * hr: x, z = xc + dx - (t - 2 * dx - math.pi * hr), zc - hr
        else:
            a = (t - 4 * dx - math.pi * hr) / hr; x, z = xc - dx - hr * math.sin(a), zc - hr * math.cos(a)
        pts.append((x, z))
    rings = []
    for k, (x, z) in enumerate(pts):
        p, n = back_pt(x, z, lift)
        q, _ = back_pt(*pts[(k + 1) % seg], lift)
        t = (q - p).normalized(); b = t.cross(n).normalized()
        rings.append([bm.verts.new(p + r * (math.cos(2 * math.pi * j / ring) * n + math.sin(2 * math.pi * j / ring) * b)) for j in range(ring)])
    fs = []
    for k in range(seg):
        a, c = rings[k], rings[(k + 1) % seg]
        for j in range(ring):
            f = bm.faces.new([a[j], a[(j + 1) % ring], c[(j + 1) % ring], c[j]]); f.smooth = True; fs.append(f)
    fill_uv(bm, fs, uv)
    return fs

def tongue(bm, xc, zc, w, h, d, uv):
    """USB-C dili: yuvanın ortasında ince koyu plaka, yüzeye neredeyse gömülü."""
    p, n = back_pt(xc, zc, 0.00005)
    m = Matrix((Vector((1, 0, 0)), n.cross(Vector((1, 0, 0))).normalized(), n)).transposed()
    fs = add_box(bm, (0, 0, 0), (w, h, d))
    vs = list({v for f in fs for v in f.verts})
    for v in vs: v.co = p + m @ v.co
    fill_uv(bm, fs, uv)

HY = RY * math.sqrt(1 - ((SPLIT - ZC) / RZ) ** 2) - 0.0002

def half(top):
    bm = bmesh.new(); pebble(bm)
    geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
    res = bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-7, plane_co=(0, 0, SPLIT), plane_no=(0, 0, 1),
                                 clear_inner=top, clear_outer=not top)
    cut = [e for e in res['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
    capf = bmesh.ops.holes_fill(bm, edges=cut, sides=0)['faces']
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    for f in bm.faces: f.smooth = True
    for f in capf: f.smooth = False
    return bm, capf

def build_case(off, parent, mats):
    m_p, m_det = mats
    off = Vector(off)
    # alt gövde
    bm, cap = half(False)
    fill_uv(bm, bm.faces, S_WH)
    pmap(bm, cap, (1250, 0, 780, 600), lambda c: ((c.x + RX) / (2 * RX), (RY - c.y) / (2 * RY)))
    # durum ışığı (önde, çizginin altı) ve menteşe (arkada)
    led = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=0.0011)
    for v in led['verts']: v.co = Vector((v.co.x, v.co.y * 0.4, v.co.z)) + Vector((0, -RY * 0.995, SPLIT - 0.0025))
    fill_uv(bm, list({f for v in led['verts'] for f in v.link_faces}), S_OR)
    # menteşe: gövdedeki koyu oyuğun içinde üç boğumlu metal menteşe; dış iki boğum gövdede, ortadaki kapakta
    for xk in (-0.0034, 0.0034):
        fill_uv(bm, add_cyl(bm, (xk, HY, SPLIT), HR, 0.0024, 'X', 20), S_MET)
    for xk in (-0.0047, 0.0047):
        fill_uv(bm, add_cyl(bm, (xk, HY, SPLIT), HR * 0.45, 0.0004, 'X', 12), S_DARK)   # pim uçları
    curved_decal(bm, 0.0, SPLIT - 0.0008, 0.0118, 0.0016, (620, 390, 380, 60), 1)    # oyuğun alt yarısı
    # arka-alt: USB-C ve eşleşme düğmesi, yüzeyin eğrisine oturan ince çıkartma
    curved_decal(bm, 0.0, 0.0050, 0.0084, 0.0028, USB, 1)                     # karanlık yuva
    stadium_rim(bm, 0.0, 0.0050, 0.0080, 0.0024, 0.00022, 0.00012, S_MET)        # metal çerçeve (kabarık)
    tongue(bm, 0.0, 0.0050, 0.0050, 0.00055, 0.0003, S_MESH)                     # USB-C dili
    curved_decal(bm, 0.012, 0.0068, 0.0024, 0.0024, MIC, 1)                      # eşleşme düğmesi yuvası
    stadium_rim(bm, 0.012, 0.0068, 0.0021, 0.0021, 0.00016, 0.0001, S_MET, seg=24)
    g = new_obj('SM_Cek_Kasa', bm, [m_p, m_det], parent); g.location = off
    # kapak
    bm, cap = half(True)
    fill_uv(bm, bm.faces, S_IN)
    top = [f for f in bm.faces if f not in cap]
    fill_uv(bm, top, S_WH)
    pmap(bm, [f for f in top if f.normal.z > 0.25], (0, 0, 1200, 920), lambda c: ((c.x + RX) / (2 * RX), (RY - c.y) / (2 * RY)))
    fill_uv(bm, add_cyl(bm, (0, HY, SPLIT), HR, 0.0036, 'X', 20), S_MET)              # orta boğum (kapakla döner)
    curved_decal(bm, 0.0, SPLIT + 0.0008, 0.0118, 0.0016, (620, 330, 380, 60), 1)    # oyuğun üst yarısı
    k = new_obj('SM_Cek_Kapak', bm, [m_p, m_det], parent); k.location = off
    mk = bpy.data.objects.new('Cek_Mentese', None); mk.location = off + Vector((0, RY * 0.965, SPLIT)); mk.parent = parent
    bpy.context.scene.collection.objects.link(mk)
    # kulaklıklar: yarısı yuvaya gömülü
    for side, sx in (('Sol', -1), ('Sag', 1)):
        bm = bmesh.new()
        r = bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=1.0)
        for v in r['verts']: v.co = Vector((v.co.x * EB_R, v.co.y * EB_R, v.co.z * EB_RZ))
        bm.normal_update()
        fill_uv(bm, bm.faces, S_WH)
        pmap(bm, [f for f in bm.faces if f.normal.z > 0.3], (0, 1000, 400, 400),
             lambda c, s=sx: ((c.x * s + EB_R) / (2 * EB_R), (EB_R - c.y) / (2 * EB_R)))
        fill_uv(bm, add_cyl(bm, (0, 0, -EB_RZ - 0.0018), 0.0042, 0.0045, 'Z', 16), S_MESH)    # ses çıkışı (alttan kulağa)
        for f in bm.faces: f.smooth = True
        bmesh.ops.translate(bm, verts=bm.verts, vec=(sx * EB_X, EB_Y, EB_Z))
        e = new_obj('SM_Cek_Kulaklik_' + side, bm, [m_p], parent); e.location = off
    objs = [o for o in bpy.data.objects if o.name.startswith('SM_Cek_')]
    for o in objs:
        o.data.transform(Matrix.Translation(o.location)); o.location = (0, 0, 0)
    return objs

def case_mats():
    return (mat_tex('MAT_Cekirdek', 'T_KayisiCekirdek.png', 0.25, 0.0), _D['detail_mat']())

# ---------------- kutu ----------------
BU = UV(4096)
def bsw(i): return BU.px(100 + i * 130 + 60, 3560)
R = {'on': (0, 0, 1000, 1000), 'arka': (1050, 0, 1000, 1000), 'kapakici': (2100, 0, 1000, 1000),
     'sol': (0, 1050, 1000, 450), 'sag': (1050, 1050, 1000, 450), 'ust': (2100, 1050, 1000, 450), 'alt': (0, 1550, 1000, 450),
     'tepsi': (0, 2050, 1000, 1000), 'kitap': (1050, 2050, 450, 600), 'muhur': (3900, 0, 130, 2000)}
X, Y, Z, ZB = 0.05, 0.05, 0.045, 0.0015
FLOOR, BEDT = 0.0095, 0.026          # yuva tabanı, tepsi üstü
TW = 0.002
TA = X - 0.0015 - TW                 # tepsinin iç yarı genişliği
# görseldeki çukurların yeri (0-1): oval merkez (0.493, 0.387) yarıçap (0.3935, 0.275); bölme u 0.062-0.938, v 0.722-0.938
def tuv(u, v): return ((u - 0.5) * 2 * TA, (0.5 - v) * 2 * TA)
OCX, OCY = tuv(0.493, 0.387); ORX, ORY = 0.3935 * 2 * TA, 0.275 * 2 * TA
BX0, BY1 = tuv(0.062, 0.722); BX1, BY0 = tuv(0.938, 0.938)
CASE_OFF = (OCX, OCY, FLOOR)
COMP_FLOOR = 0.016

def tray_map(bm, faces):
    rx, ry, rw, rh = R['tepsi']; lay = bm.loops.layers.uv.verify()
    for f in faces:
        for l in f.loops:
            c = l.vert.co; u = c.x / (2 * TA) + 0.5; v = 0.5 - c.y / (2 * TA)
            l[lay].uv = BU.px(rx + u * rw, ry + v * rh)

def ring(bm, inner, y0, y1, z):
    """İç kapalı eğri ile [-TA,TA]x[y0,y1] dikdörtgeni arasında düz halka: merkezden ışınla eşlenir, köşeler üçgenle dolar."""
    cx = sum(p[0] for p in inner) / len(inner); cy = sum(p[1] for p in inner) / len(inner)
    outer, side = [], []
    for (x, y) in inner:
        dx, dy = x - cx, y - cy
        sx = ((TA if dx > 0 else -TA) - cx) / dx if abs(dx) > 1e-9 else 1e9
        sy = ((y1 if dy > 0 else y0) - cy) / dy if abs(dy) > 1e-9 else 1e9
        s_ = min(sx, sy); outer.append((cx + dx * s_, cy + dy * s_))
        side.append(('x', TA if dx > 0 else -TA) if sx <= sy else ('y', y1 if dy > 0 else y0))
    vi = [bm.verts.new((x, y, z)) for x, y in inner]; vo = [bm.verts.new((x, y, z)) for x, y in outer]
    n = len(vi); fs = []
    for i in range(n):
        j = (i + 1) % n; fs.append(bm.faces.new([vi[i], vo[i], vo[j], vi[j]]))
        if side[i][0] != side[j][0]:
            xs = side[i][1] if side[i][0] == 'x' else side[j][1]; ys = side[i][1] if side[i][0] == 'y' else side[j][1]
            c = bm.verts.new((xs, ys, z)); fs.append(bm.faces.new([vo[i], c, vo[j]]))
    return fs, vi

def build_box(mk, root, m_case):
    objs = []
    bm = bmesh.new(); i = 0.001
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
    # tepsi: dış duvarlar + çukurlu üst yüz
    bm = bmesh.new(); tx, ty, zt = X - 0.0015, Y - 0.0015, Z - 0.004
    for c, s in (((0, ty - TW / 2, (ZB + zt) / 2), (2 * tx, TW, zt - ZB)), ((0, -ty + TW / 2, (ZB + zt) / 2), (2 * tx, TW, zt - ZB)),
                 ((tx - TW / 2, 0, (ZB + zt) / 2), (TW, 2 * ty - 2 * TW, zt - ZB)), ((-tx + TW / 2, 0, (ZB + zt) / 2), (TW, 2 * ty - 2 * TW, zt - ZB))):
        fill_uv(bm, add_box(bm, c, s), bsw(2))
    YS = (OCY - ORY + BY1) / 2      # oval ile bölme arasındaki sınır
    N = 64
    oval = [(OCX + ORX * math.cos(2 * math.pi * k / N), OCY + ORY * math.sin(2 * math.pi * k / N)) for k in range(N)]
    rr = 0.004
    def rrect(x0, y0, x1, y1, n=8):
        pts = []
        for (cx, cy, a0) in ((x1 - rr, y1 - rr, 0), (x0 + rr, y1 - rr, 90), (x0 + rr, y0 + rr, 180), (x1 - rr, y0 + rr, 270)):
            for t in range(n + 1):
                a = math.radians(a0 + 90 * t / n); pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
        return pts
    comp = rrect(BX0, BY0, BX1, BY1)
    top_faces = []
    for inner, y0, y1, depth in ((oval, YS, TA, FLOOR), (comp, -TA, YS, COMP_FLOOR)):
        fs, vi = ring(bm, inner, y0, y1, BEDT); top_faces += fs
        vb = [bm.verts.new((v.co.x, v.co.y, depth)) for v in vi]
        n = len(vi); walls = []
        for k in range(n):
            j = (k + 1) % n; walls.append(bm.faces.new([vi[k], vi[j], vb[j], vb[k]]))
        fill_uv(bm, walls, bsw(8))
        fl = bm.faces.new(vb); top_faces.append(fl)
        # gövde: üst yüzün altını kapatan blok (yan duvarlar)
    # dış dikdörtgen köşe boşluklarını kapat: üst yüzün altında düz bir taban yeterli değil; ring ışın eşlemesi köşeleri
    # dikdörtgenin içinde bırakır, bu yüzden köşelere üçgen ekle
    for (y0, y1) in ((YS, TA), (-TA, YS)):
        pass
    tray_map(bm, top_faces)
    # yan kapama: üst yüz ile dış duvar arasındaki şerit (dışarıdan bakınca boşluk görünmesin)
    for c, s in (((0, 0, (ZB + BEDT) / 2), (2 * TA, 2 * TA, BEDT - ZB)),):
        pass
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-7)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    objs.append(new_obj('SM_Kutu_Tepsi', bm, [mk], root))
    # kablo (aksesuar): bölmede yatık sarılı
    sy = (BY0 + BY1) / 2
    bm = bmesh.new(); kx = BX0 + 0.014
    for k in range(3):
        fill_uv(bm, add_torus(bm, (kx, sy, COMP_FLOOR + 0.0015 + k * 0.0026), 0.0075, 0.0013, 32, 6), psw(0))
    fill_uv(bm, add_box(bm, (kx + 0.012, sy, COMP_FLOOR + 0.0025), (0.008, 0.004, 0.003)), psw(0))
    fill_uv(bm, add_box(bm, (kx + 0.0175, sy, COMP_FLOOR + 0.0025), (0.003, 0.0026, 0.0018)), psw(5))
    objs.append(new_obj('SM_Cek_Kablo', bm, [m_case], root))
    # kitapçık (bölmede yatık)
    bm = bmesh.new(); kw, kh = 0.0135, 0.018; kx2 = BX1 - 0.012
    fs = add_box(bm, (kx2, sy, COMP_FLOOR + 0.001), (kh, kw, 0.002)); bm.normal_update(); fill_uv(bm, fs, bsw(3))
    for f in fs:
        if f.normal.z > 0.99:
            z = COMP_FLOOR + 0.002
            map_quad(bm, f, R['kitap'], BU, [(kx2 - kh / 2, sy + kw / 2, z), (kx2 - kh / 2, sy - kw / 2, z), (kx2 + kh / 2, sy - kw / 2, z), (kx2 + kh / 2, sy + kw / 2, z)])
    objs.append(new_obj('SM_Kitapcik', bm, [mk], root))
    # mühür
    bm = bmesh.new(); x0, x1, e, zt2, z0 = -0.006, 0.006, 0.0003, Z + 0.0003, ZB + 0.0003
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
    objs.append(new_obj('SM_Muhur_Uzun', bm, [mat_tex('MAT_Muhur_Cekirdek', 'T_KayisiCekirdek_Kutu.png', 0.25)], root))
    return objs

def make_product():
    clear()
    root = bpy.data.objects.new('KayisiCekirdek', None); bpy.context.scene.collection.objects.link(root)
    build_case((0, 0, 0), root, case_mats())
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\KayisiCekirdek.blend")

def make_box():
    clear()
    root = bpy.data.objects.new('KayisiCekirdek_Kutu', None); bpy.context.scene.collection.objects.link(root)
    mats = case_mats()
    build_box(mat_tex('MAT_Karton_CekirdekKutu', 'T_KayisiCekirdek_Kutu.png', 0.8), root, mats[0])
    build_case(CASE_OFF, root, mats)
    up = bpy.data.objects.new('Yon_Yukari', None); up.location = (0, Y, Z / 2); up.parent = root
    bpy.context.scene.collection.objects.link(up)
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\KayisiCekirdek_Kutu.blend")
