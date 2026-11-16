# Kayısı Saat 9: saat + kutu modeli. Blender'da exec ile çalışır.
import bpy, bmesh, math
from mathutils import Matrix, Vector

ROOT = r"D:\Egitim\GitHub\AlmostOriginal"
TEX = ROOT + r"\Assets\_Project\Textures\Products"
ITEMS = ROOT + r"\Assets\_Project\Models\Items"
BL = ROOT + r"\BlenderFiles"

# ---------------- yardımcılar ----------------
def clear():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.cameras, bpy.data.lights):
        for d in list(coll):
            if d.users == 0: coll.remove(d)

def mat_tex(name, img, rough=0.6, metal=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial'); bs = nt.nodes.new('ShaderNodeBsdfPrincipled')
    bs.inputs['Roughness'].default_value = rough; bs.inputs['Metallic'].default_value = metal
    nt.links.new(bs.outputs[0], out.inputs[0])
    if img:
        im = bpy.data.images.load(TEX + "\\" + img, check_existing=True)
        tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = im
        nt.links.new(tx.outputs[0], bs.inputs['Base Color'])
    return m

def mat_col(name, col, rough=0.2):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bs = m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value = (*col, 1); bs.inputs['Roughness'].default_value = rough
    return m

class UV:
    def __init__(self, size): self.s = size
    def px(self, x, y): return (x / self.s, 1 - y / self.s)

def new_obj(name, bm, mats, parent=None):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    if parent: o.parent = parent
    return o

def fill_uv(bm, faces, uv):
    lay = bm.loops.layers.uv.verify()
    for f in faces:
        for l in f.loops: l[lay].uv = uv

def map_quad(bm, f, region, U, order=None):
    """f: 4 köşeli yüz. order: [BL,BR,TR,TL] köşe koordinatları; en yakın köşe eşlenir."""
    lay = bm.loops.layers.uv.verify(); x, y, w, h = region
    tgt = [U.px(x, y + h), U.px(x + w, y + h), U.px(x + w, y), U.px(x, y)]
    for l in f.loops:
        co = l.vert.co
        i = min(range(4), key=lambda k: (co - Vector(order[k])).length)
        l[lay].uv = tgt[i]

def planar(bm, faces, region, U, x0, x1, y0, y1, ax='xy', flipx=False):
    lay = bm.loops.layers.uv.verify(); rx, ry, rw, rh = region
    for f in faces:
        for l in f.loops:
            c = l.vert.co
            a, b = (c.x, c.y) if ax == 'xy' else (c.x, c.z)
            u = (a - x0) / (x1 - x0)
            if flipx: u = 1 - u
            v = (y1 - b) / (y1 - y0)
            l[lay].uv = U.px(rx + u * rw, ry + v * rh)

def add_box(bm, c, s):
    r = bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*s, 1)))
    return [f for f in bm.faces if all(v in r['verts'] for v in f.verts)]

def add_cyl(bm, c, r, d, axis='Z', seg=20):
    rot = {'Z': Matrix(), 'X': Matrix.Rotation(math.pi / 2, 4, 'Y'), 'Y': Matrix.Rotation(math.pi / 2, 4, 'X')}[axis]
    res = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=d, matrix=Matrix.Translation(c) @ rot)
    return [f for f in bm.faces if all(v in res['verts'] for v in f.verts)]

def add_torus(bm, c, R0, r0, nu=48, nv=8):
    vs = []
    for i in range(nu):
        a = 2 * math.pi * i / nu; row = []
        for j in range(nv):
            b = 2 * math.pi * j / nv; rr = R0 + r0 * math.cos(b)
            row.append(bm.verts.new((c[0] + rr * math.cos(a), c[1] + rr * math.sin(a), c[2] + r0 * math.sin(b))))
        vs.append(row)
    fs = []
    for i in range(nu):
        for j in range(nv):
            fs.append(bm.faces.new([vs[i][j], vs[(i+1) % nu][j], vs[(i+1) % nu][(j+1) % nv], vs[i][(j+1) % nv]]))
    return fs

def rrect(w, h, r, n=10):
    pts = []
    for cx, cy, a0 in ((w/2-r, h/2-r, 0), (-w/2+r, h/2-r, 90), (-w/2+r, -h/2+r, 180), (w/2-r, -h/2+r, 270)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n); pts.append((cx + r*math.cos(a), cy + r*math.sin(a)))
    return pts

# ---------------- SAAT ----------------
WU = UV(2048)
SW = {'kasa': WU.px(1045, 1045), 'kayis': WU.px(1145, 1045), 'kron': WU.px(1245, 1045), 'siyah': WU.px(1345, 1045),
      'beyaz': WU.px(1445, 1045), 'gumus': WU.px(1045, 1145), 'koyu': WU.px(1145, 1145), 'turuncu': WU.px(1445, 1145)}
CW, CH, CT = 0.038, 0.045, 0.0105
# kayış halkası (Y-Z düzleminde süperelips)
LA, LB, LN, LT, LW = 0.026, 0.025, 3.0, 0.0025, 0.024
def se(t):
    c, s = math.cos(t), math.sin(t)
    return (LA * math.copysign(abs(c) ** (2/LN), c), LB * math.copysign(abs(s) ** (2/LN), s))
T0 = math.acos((0.0225 / LA) ** (LN / 2))
LZC = 0.004 - se(T0)[1]
ZOFF = -(LZC - LB - LT / 2)   # halkanın altı z=0'a otursun

def smooth(bm, deg=38):
    bm.normal_update(); lim = math.radians(deg)
    for f in bm.faces: f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) == 2: e.smooth = e.link_faces[0].normal.angle(e.link_faces[1].normal, 0) < lim
        else: e.smooth = False

def sweep(bm, path, center, prof, ref_axis, uvfun):
    """path: noktalar; prof: [(x, n)] kesit (x = genişlik ekseni, n = yol normali yönü). uvfun(x, s) -> uv."""
    lay = bm.loops.layers.uv.verify(); rings = []; cum = [0.0]
    for i, p in enumerate(path):
        if i: cum.append(cum[-1] + (p - path[i-1]).length)
        tg = (path[min(i+1, len(path)-1)] - path[max(i-1, 0)]).normalized()
        n = ref_axis.cross(tg).normalized()
        if n.dot(p - center) < 0: n = -n
        w = prof(i, len(path))
        rings.append([(bm.verts.new(ref_axis * x + p + n * nn), x) for x, nn in w])
    tot = cum[-1]; fs = []
    for i in range(len(rings) - 1):
        A, B = rings[i], rings[i+1]; k = len(A)
        for j in range(k):
            a0, a1, b1, b0 = A[j], A[(j+1) % k], B[(j+1) % k], B[j]
            f = bm.faces.new([a0[0], a1[0], b1[0], b0[0]]); fs.append(f)
            for l, (x, s) in zip(f.loops, ((a0[1], cum[i]), (a1[1], cum[i]), (b1[1], cum[i+1]), (b0[1], cum[i+1]))):
                l[lay].uv = uvfun(x, s / tot)
    return fs

def pill_profile(w, t, seg=5):
    r = t / 2; pts = []
    for k in range(seg + 1):
        a = -math.pi/2 + math.pi * k / seg; pts.append((w/2 - r + r*math.cos(a), r*math.sin(a)))
    for k in range(seg + 1):
        a = math.pi/2 + math.pi * k / seg; pts.append((-w/2 + r + r*math.cos(a), r*math.sin(a)))
    return pts

def build_watch(M, parent, mats):
    """M: dünya dönüşümü (ürün kökü). mats: (MAT_Saat, MAT_Saat_Ekran, MAT_Saat_Cam)."""
    ms, me_, mc = mats; out = []
    def fin(name, bm, ml):
        smooth(bm); bm.transform(M); o = new_obj(name, bm, ml, parent); out.append(o); return o
    L = Matrix.Translation((0, 0, ZOFF))
    # kasa: yumuşak köşeler, üst ve altta yuvarlatılmış kenar
    bm = bmesh.new(); pts = rrect(CW, CH, 0.0095, 16)
    f = bm.faces.new([bm.verts.new((x, y, 0)) for x, y in pts])
    ex = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [v for v in ex['geom'] if isinstance(v, bmesh.types.BMVert)]: v.co.z = CT
    bm.normal_update()
    rim = [e for e in bm.edges if len(e.link_faces) == 2 and
           sorted([abs(e.link_faces[0].normal.z), abs(e.link_faces[1].normal.z)])[0] < 0.1 and
           sorted([abs(e.link_faces[0].normal.z), abs(e.link_faces[1].normal.z)])[1] > 0.9]
    bmesh.ops.bevel(bm, geom=rim, offset=0.0026, segments=6, profile=0.5, affect='EDGES')
    bm.normal_update(); fill_uv(bm, bm.faces, SW['kasa'])
    bot = [f for f in bm.faces if f.normal.z < -0.99 and f.calc_center_median().z < 0.0005]
    planar(bm, bot, (0, 0, 760, 900), WU, -CW/2, CW/2, -CH/2, CH/2, flipx=True)
    # kayış yuvaları (kasanın üst/alt ucunda koyu yarık)
    for sy in (1, -1):
        fill_uv(bm, add_box(bm, (0, sy * (CH/2 - 0.0012), 0.0036), (0.0236, 0.0028, 0.0034)), SW['siyah'])
    bm.transform(L); fin('SM_Saat_Kasa', bm, [ms])
    # ekran: hafif kubbeli cam (UV 0-1: ileride işletim sistemi ekranı buraya)
    bm = bmesh.new(); lay = bm.loops.layers.uv.verify()
    EW, EH = 0.0345, 0.0415
    rings = []
    for k, (ins, dz) in enumerate(((0.0, 0.00005), (0.0007, 0.0005), (0.0018, 0.0009))):
        pr = rrect(EW - 2*ins, EH - 2*ins, 0.0082 - ins * 0.8, 16)
        rings.append([bm.verts.new((x, y, CT + dz)) for x, y in pr])
    for a, b in zip(rings[:-1], rings[1:]):
        n = len(a)
        for j in range(n): bm.faces.new([a[j], a[(j+1) % n], b[(j+1) % n], b[j]])
    bm.faces.new(rings[-1])
    for f in bm.faces:
        for l in f.loops: l[lay].uv = ((l.vert.co.x + EW/2) / EW, (l.vert.co.y + EH/2) / EH)
    bm.transform(L); fin('SM_Saat_Ekran', bm, [me_])
    # sensör: iki kademeli kubbe
    bm = bmesh.new(); fs = add_cyl(bm, (0, 0, -0.0004), 0.0142, 0.0008, 'Z', 48)
    fs += add_cyl(bm, (0, 0, -0.0011), 0.0118, 0.0008, 'Z', 48)
    bm.normal_update(); fill_uv(bm, fs, SW['gumus'])
    planar(bm, [f for f in fs if f.normal.z < -0.99], (800, 0, 600, 600), WU, -0.014, 0.014, -0.014, 0.014, flipx=True)
    bm.transform(L); fin('SM_Saat_Sensor', bm, [mc])
    # tuşlar: tırtıklı kron + turuncu uç + yuvarlak yan tuş + hoparlör yarıkları
    bm = bmesh.new(); lay = bm.loops.layers.uv.verify()
    cy0, cz0 = 0.007, CT / 2
    def knurl(x0, x1, r, ridges, depth):
        n = ridges * 2; ra = []
        for x in (x0, x1):
            ra.append([bm.verts.new((x, cy0 + (r - (depth if k % 2 else 0)) * math.cos(2*math.pi*k/n),
                                     cz0 + (r - (depth if k % 2 else 0)) * math.sin(2*math.pi*k/n))) for k in range(n)])
        fsk = [bm.faces.new([ra[0][k], ra[0][(k+1) % n], ra[1][(k+1) % n], ra[1][k]]) for k in range(n)]
        fsk.append(bm.faces.new(list(reversed(ra[0])))); fsk.append(bm.faces.new(ra[1]))
        return fsk
    fill_uv(bm, add_cyl(bm, (CW/2 + 0.0004, cy0, cz0), 0.0024, 0.0012, 'X', 24), SW['kron'])   # boyun
    fill_uv(bm, knurl(CW/2 + 0.0010, CW/2 + 0.0036, 0.0036, 18, 0.00035), SW['kron'])
    fill_uv(bm, add_cyl(bm, (CW/2 + 0.0039, cy0, cz0), 0.0028, 0.0007, 'X', 32), SW['turuncu'])
    # yan tuş: yuvarlak uçlu
    bt = []
    for sy in (-0.0035, -0.0115):
        bt += add_cyl(bm, (CW/2 + 0.0004, sy, cz0 - 0.0003), 0.0017, 0.0018, 'X', 16)
    bt += add_box(bm, (CW/2 + 0.0004, -0.0075, cz0 - 0.0003), (0.0018, 0.008, 0.0034))
    fill_uv(bm, bt, SW['kron'])
    for zz in (0.0042, 0.0064):
        fill_uv(bm, add_box(bm, (-CW/2 - 0.00005, -0.002, zz), (0.0004, 0.010, 0.0007)), SW['siyah'])
    bm.transform(L); fin('SM_Saat_Tuslar', bm, [ms])
    # kayış: yuvarlak kesitli, uçlarda yuvaya giren daralma
    bm = bmesh.new()
    N = 120; ts = [T0 - (math.pi + 2*T0) * i / N for i in range(N + 1)]
    path = [Vector((0, *se(t))) + Vector((0, 0, LZC)) for t in ts]
    path = [Vector((0, 0.0200, 0.0042)), Vector((0, 0.0215, 0.0041))] + path + [Vector((0, -0.0215, 0.0041)), Vector((0, -0.0200, 0.0042))]
    def prof(i, n):
        e = min(i, n - 1 - i)
        w = LW - 0.0014 if e < 3 else LW
        return pill_profile(w, LT, 5)
    def uvb(x, s): return WU.px(1450 + (x + LW/2) / LW * 256, s * 1024)
    sweep(bm, path, Vector((0, 0, LZC)), prof, Vector((1, 0, 0)), uvb)
    # tutucu halka: kayışın altını saran yumuşak bant
    bp = path[len(path)//2]; kw, kt = LW + 0.0026, LT + 0.0024
    st = pill_profile(kw, kt, 8); lay = bm.loops.layers.uv.verify(); vs = []
    for x, z in st:
        cx = max(-kw/2 + kt/2, min(kw/2 - kt/2, x)); rad = Vector((x - cx, 0, z)).normalized()
        base = Vector((x, bp.y, bp.z + z))
        vs.append([bm.verts.new(base + Vector((0, dy, 0)) + rad * dr) for dy, dr in ((-0.0030, 0), (-0.0032, 0.0005), (0.0032, 0.0005), (0.0030, 0))])
    K = len(vs)
    for k in range(K):
        a2, b2 = vs[k], vs[(k+1) % K]
        for j in range(3):
            f = bm.faces.new([a2[j], a2[j+1], b2[j+1], b2[j]])
            for l in f.loops: l[lay].uv = SW['koyu']
    # uç bağlantıları (kasa renginde kızak)
    for sy in (1, -1):
        fill_uv(bm, add_box(bm, (0, sy * 0.0205, 0.0042), (LW - 0.0012, 0.0022, LT + 0.0008)), SW['kasa'])
    bm.transform(L); fin('SM_Saat_Kayis', bm, [ms])
    return out

# ---------------- KUTU ----------------
BU = UV(4096)
def bsw(i): return BU.px(100 + i * 130 + 60, 3560)
R = {'on': (0, 0, 1200, 1680), 'arka': (1200, 0, 1200, 1680), 'kapakici': (2400, 0, 1200, 1680),
     'sol': (0, 1800, 1400, 800), 'sag': (0, 2620, 1400, 800), 'ust': (1450, 1800, 1000, 800), 'alt': (1450, 2620, 1000, 800),
     'tepsi': (2500, 1800, 1000, 1400), 'kitap': (3550, 1800, 450, 600), 'muhur': (3800, 2460, 76, 1620)}
X, Y, Z, ZB = 0.05, 0.07, 0.08, 0.0015
FLOOR = 0.02
WATCH_Y = 0.0226

def quad(bm, a, b, c, d):
    return bm.faces.new([bm.verts.new(a), bm.verts.new(b), bm.verts.new(c), bm.verts.new(d)])

def build_box(mk, root):
    objs = []
    # kapak (tavan + 4 yan; içi ayrı yüzler)
    bm = bmesh.new(); i = 0.001
    top = quad(bm, (-X, -Y, Z), (X, -Y, Z), (X, Y, Z), (-X, Y, Z))
    map_quad(bm, top, R['on'], BU, [(-X, -Y, Z), (X, -Y, Z), (X, Y, Z), (-X, Y, Z)])
    sides = {
        'sol': [(-X, Y, ZB), (-X, -Y, ZB), (-X, -Y, Z), (-X, Y, Z)],
        'sag': [(X, -Y, ZB), (X, Y, ZB), (X, Y, Z), (X, -Y, Z)],
        'ust': [(X, Y, ZB), (-X, Y, ZB), (-X, Y, Z), (X, Y, Z)],
        'alt': [(-X, -Y, ZB), (X, -Y, ZB), (X, -Y, Z), (-X, -Y, Z)]}
    for k, c in sides.items():
        f = quad(bm, *c); map_quad(bm, f, R[k], BU, c)
    xi, yi, zi = X - i, Y - i, Z - i
    inner = []
    inner.append(quad(bm, (-xi, yi, zi), (xi, yi, zi), (xi, -yi, zi), (-xi, -yi, zi)))  # iç tavan (aşağı bakar)
    ins_top = inner[0]
    map_quad(bm, ins_top, R['kapakici'], BU, [(xi, -yi, zi), (-xi, -yi, zi), (-xi, yi, zi), (xi, yi, zi)])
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
    bm = bmesh.new(); fs = add_box(bm, (0, 0, ZB/2), (2*X, 2*Y, ZB)); bm.normal_update(); fill_uv(bm, fs, bsw(1))
    for f in fs:
        if f.normal.z < -0.99:
            map_quad(bm, f, R['arka'], BU, [(X, -Y, 0), (-X, -Y, 0), (-X, Y, 0), (X, Y, 0)])
    objs.append(new_obj('SM_Kutu_Taban', bm, [mk], root))
    # tepsi: zemin + 4 duvar
    bm = bmesh.new(); tx, ty, tw, zt = X - 0.0015, Y - 0.0015, 0.002, 0.074
    fl = add_box(bm, (0, 0, (ZB + FLOOR)/2), (2*tx - 2*tw, 2*ty - 2*tw, FLOOR - ZB)); bm.normal_update(); fill_uv(bm, fl, bsw(2))
    for f in fl:
        if f.normal.z > 0.99:
            a, b = tx - tw, ty - tw
            map_quad(bm, f, R['tepsi'], BU, [(-a, -b, FLOOR), (a, -b, FLOOR), (a, b, FLOOR), (-a, b, FLOOR)])
    for c, s in (((0, ty - tw/2, (ZB+zt)/2), (2*tx, tw, zt-ZB)), ((0, -ty + tw/2, (ZB+zt)/2), (2*tx, tw, zt-ZB)),
                 ((tx - tw/2, 0, (ZB+zt)/2), (tw, 2*ty - 2*tw, zt-ZB)), ((-tx + tw/2, 0, (ZB+zt)/2), (tw, 2*ty - 2*tw, zt-ZB))):
        fill_uv(bm, add_box(bm, c, s), bsw(2))
    # alt bölme ayracı
    fill_uv(bm, add_box(bm, (0, -0.0196, FLOOR + 0.004), (2*tx - 2*tw, 0.002, 0.008)), bsw(2))
    objs.append(new_obj('SM_Kutu_Tepsi', bm, [mk], root))
    # yastık (saatin kayışı içinden geçer)
    # yastık: kayış halkasının içini doldurur ama saatin altında biter (saat yastığa gömülmesin)
    ztop = FLOOR + ZOFF - 0.0016; zbot = FLOOR + ZOFF + LZC - LB + LT/2 + 0.0004
    bm = bmesh.new(); add_box(bm, (0, WATCH_Y, (ztop + zbot) / 2), (0.080, 2*(LA - LT) - 0.004, ztop - zbot))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.007, segments=4, profile=0.5, affect='EDGES')
    fill_uv(bm, bm.faces, bsw(6))
    objs.append(new_obj('SM_Kutu_Yastik', bm, [mk], root))
    # şarj aleti (tek parça: aksesuar)
    bm = bmesh.new(); sx, sy = -0.024, -0.042
    fill_uv(bm, add_cyl(bm, (sx, sy, FLOOR + 0.0035), 0.0125, 0.007, 'Z', 40), bsw(3))
    fill_uv(bm, add_cyl(bm, (sx, sy, FLOOR + 0.0071), 0.0088, 0.0004, 'Z', 40), bsw(9))
    for rr in (0.0150, 0.0176):
        fill_uv(bm, add_torus(bm, (sx, sy, FLOOR + 0.0014), rr, 0.0013), bsw(3))
    fill_uv(bm, add_box(bm, (sx + 0.0165, sy - 0.012, FLOOR + 0.002), (0.010, 0.005, 0.004)), bsw(3))
    fill_uv(bm, add_box(bm, (sx + 0.0225, sy - 0.012, FLOOR + 0.002), (0.003, 0.004, 0.0022)), bsw(9))
    objs.append(new_obj('SM_Sarj', bm, [mk], root))
    # kitapçık
    bm = bmesh.new(); kx, ky = 0.024, -0.0425
    fs = add_box(bm, (kx, ky, FLOOR + 0.001), (0.028, 0.036, 0.002)); bm.normal_update(); fill_uv(bm, fs, bsw(3))
    for f in fs:
        if f.normal.z > 0.99:
            z = FLOOR + 0.002
            map_quad(bm, f, R['kitap'], BU, [(kx-0.014, ky-0.018, z), (kx+0.014, ky-0.018, z), (kx+0.014, ky+0.018, z), (kx-0.014, ky+0.018, z)])
    objs.append(new_obj('SM_Kitapcik', bm, [mk], root))
    # uzun mühür: bir uçtan çıkar, kapağın üstünden geçer, öbür uçtan iner
    bm = bmesh.new(); x0, x1, e, zt2, z0 = 0.029, 0.043, 0.0003, Z + 0.0003, ZB + 0.0003
    Ly = 2 * (Y + e); Lz = zt2 - z0; tot = 2 * Lz + Ly
    mx, my, mw, mh = R['muhur']
    def seg(a, b, c, d, v0, v1):
        f = quad(bm, a, b, c, d); lay = bm.loops.layers.uv.verify()
        for l, (u, v) in zip(f.loops, ((mx, v0), (mx + mw, v0), (mx + mw, v1), (mx, v1))):
            l[lay].uv = BU.px(u, my + v / tot * mh)
    seg((x0, -Y - e, z0), (x1, -Y - e, z0), (x1, -Y - e, zt2), (x0, -Y - e, zt2), 0, Lz)
    seg((x0, -Y - e, zt2), (x1, -Y - e, zt2), (x1, Y + e, zt2), (x0, Y + e, zt2), Lz, Lz + Ly)
    seg((x0, Y + e, zt2), (x1, Y + e, zt2), (x1, Y + e, z0), (x0, Y + e, z0), Lz + Ly, tot)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    objs.append(new_obj('SM_Muhur_Uzun', bm, [mat_tex('MAT_Muhur_Saat', 'T_KayisiSaat9_Kutu.png', 0.2)], root))
    return objs

def export(root_name, path):
    bpy.ops.object.select_all(action='DESELECT')
    r = bpy.data.objects[root_name]; r.select_set(True)
    for o in r.children_recursive: o.select_set(True)
    bpy.context.view_layer.objects.active = r
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, use_mesh_modifiers=True, path_mode='STRIP', embed_textures=False,
                             mesh_smooth_type='FACE', object_types={'EMPTY', 'MESH'}, add_leaf_bones=False)

def watch_mats():
    return (mat_tex('MAT_Saat', 'T_KayisiSaat9.png', 0.45, 0.3), mat_col('MAT_Saat_Ekran', (0.01, 0.01, 0.012), 0.08),
            mat_tex('MAT_Saat_Cam', 'T_KayisiSaat9.png', 0.1))

def make_product():
    clear()
    root = bpy.data.objects.new('KayisiSaat9', None); bpy.context.scene.collection.objects.link(root)
    build_watch(Matrix(), root, watch_mats())
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\KayisiSaat9.blend")

def make_box():
    clear()
    root = bpy.data.objects.new('KayisiSaat9_Kutu', None); bpy.context.scene.collection.objects.link(root)
    mk = mat_tex('MAT_Karton_SaatKutu', 'T_KayisiSaat9_Kutu.png', 0.8)
    build_box(mk, root)
    build_watch(Matrix.Translation((0, WATCH_Y, FLOOR)), root, watch_mats())
    up = bpy.data.objects.new('Yon_Yukari', None); up.location = (0, Y, Z / 2); up.parent = root
    bpy.context.scene.collection.objects.link(up)
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\KayisiSaat9_Kutu.blend")

def preview(path, target, dist, elev=35, azim=-40, lens=60, exposure=-1.6):
    sc = bpy.context.scene
    sc.view_settings.view_transform = 'Standard'; sc.view_settings.exposure = exposure
    for o in [o for o in bpy.data.objects if o.name.startswith('_prev')]: bpy.data.objects.remove(o)
    cam = bpy.data.cameras.new('_prevcam'); cam.lens = lens; cam.clip_start = 0.005
    co = bpy.data.objects.new('_prevcam', cam); sc.collection.objects.link(co)
    t = Vector(target); e, a = math.radians(elev), math.radians(azim)
    co.location = t + Vector((dist*math.cos(e)*math.sin(a), -dist*math.cos(e)*math.cos(a), dist*math.sin(e)))
    co.rotation_euler = (t - co.location).to_track_quat('-Z', 'Y').to_euler(); sc.camera = co
    for nm, loc, en in (('_prevkey', (0.3, -0.3, 0.5), 40), ('_prevfill', (-0.4, -0.1, 0.3), 15), ('_prevrim', (0, 0.4, 0.3), 20)):
        l = bpy.data.lights.new(nm, 'AREA'); l.energy = en; l.size = 0.4; lo = bpy.data.objects.new(nm, l); lo.location = loc
        lo.rotation_euler = (t - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(lo)
    ids = [i.identifier for i in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
    sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in ids else 'BLENDER_EEVEE_NEXT'
    sc.render.resolution_x = 1200; sc.render.resolution_y = 900
    if sc.world is None: sc.world = bpy.data.worlds.new('W')
    sc.world.use_nodes = True; bg = sc.world.node_tree.nodes['Background']
    bg.inputs[0].default_value = (0.75, 0.75, 0.77, 1); bg.inputs[1].default_value = 0.6
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)
    for o in [o for o in bpy.data.objects if o.name.startswith('_prev')]: bpy.data.objects.remove(o)
