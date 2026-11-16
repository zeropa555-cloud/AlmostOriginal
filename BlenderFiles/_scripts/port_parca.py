# Tüm ürünlerde düz port çıkartmalarını gerçek parçaya çevirir: kabarık metal çerçeve (boru) + USB-C dili.
# Çıkartma yüzlerini UV bölgesinden bulur, aynı nesneye aynı malzemeyle geometri ekler. MARKER port_v1
import bpy, bmesh, math
from mathutils import Vector

ROOT = r"D:\Egitim\GitHub\AlmostOriginal"
ITEMS = ROOT + r"\Assets\_Project\Models\Items"
BL = ROOT + r"\BlenderFiles"

# doku adı -> (boyut, stadyum bölgeleri, daire bölgeleri, çerçeve pikseli, dil pikseli)
TEXS = {
    'T_Detaylar': ((1024, 512), [(0, 0, 480, 156)], [(700, 0, 80, 80)], (24, 78), (240, 78)),
    'T_KayisiDefterAir': ((4096, 4096), [(2500, 2950, 480, 156)], [(3000, 2950, 160, 160)], (160, 3060), (2700, 3028)),
}

def tex_of(mat):
    if not mat or not mat.use_nodes: return None
    for n in mat.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image:
            nm = n.image.name.rsplit('.', 1)[0] if n.image.name.lower().endswith('.png') else n.image.name
            for k in TEXS:
                if nm == k or nm.startswith(k + '.') or nm == k + '.png': return k
            if n.image.filepath:
                base = n.image.filepath.replace('\\', '/').split('/')[-1].rsplit('.', 1)[0]
                if base in TEXS: return base
    return None

def match(bb, regs, tol=3):
    for r in regs:
        if all(abs(a - b) <= tol for a, b in zip(bb, r)): return True
    return False

def set_uv(bm, faces, uv):
    lay = bm.loops.layers.uv.verify()
    for f in faces:
        for l in f.loops: l[lay].uv = uv

def tube(bm, pts, r, mi, uv, ring=6):
    """pts: (konum, normal) kapalı döngü; etrafına ince boru."""
    seg = len(pts); rings = []
    for k, (p, n) in enumerate(pts):
        t = (pts[(k + 1) % seg][0] - pts[k - 1][0]).normalized()
        b = t.cross(n).normalized()
        rings.append([bm.verts.new(p + r * (math.cos(2 * math.pi * j / ring) * n + math.sin(2 * math.pi * j / ring) * b)) for j in range(ring)])
    fs = []
    for k in range(seg):
        a, c = rings[k], rings[(k + 1) % seg]
        for j in range(ring):
            f = bm.faces.new([a[j], a[(j + 1) % ring], c[(j + 1) % ring], c[j]]); f.smooth = True; f.material_index = mi; fs.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=fs)
    set_uv(bm, fs, uv)
    return fs

def stadium(c, right, up, n, w, h, seg=40):
    hr = h / 2; dx = max(w / 2 - hr, 0.0)
    L = 4 * dx + 2 * math.pi * hr; out = []
    for k in range(seg):
        t = L * k / seg
        if t < 2 * dx: x, z = -dx + t, hr
        elif t < 2 * dx + math.pi * hr:
            a = (t - 2 * dx) / hr; x, z = dx + hr * math.sin(a), hr * math.cos(a)
        elif t < 4 * dx + math.pi * hr: x, z = dx - (t - 2 * dx - math.pi * hr), -hr
        else:
            a = (t - 4 * dx - math.pi * hr) / hr; x, z = -dx - hr * math.sin(a), -hr * math.cos(a)
        out.append((c + right * x + up * z, n))
    return out

def plate(bm, c, right, up, n, w, h, d, mi, uv):
    vs = []
    for s in (0, 1):
        for x, z in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            vs.append(bm.verts.new(c + right * (x * w / 2) + up * (z * h / 2) + n * (d * s)))
    fs = [bm.faces.new([vs[i] for i in idx]) for idx in
          ((3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))]
    for f in fs: f.material_index = mi
    bmesh.ops.recalc_face_normals(bm, faces=fs)
    set_uv(bm, fs, uv)

def apply_obj(o):
    if o.type != 'MESH' or o.get('port_v1'): return 0
    kinds = [tex_of(s.material) for s in o.material_slots]
    if not any(kinds): return 0
    bm = bmesh.new(); bm.from_mesh(o.data)
    lay = bm.loops.layers.uv.active
    if lay is None: bm.free(); return 0
    jobs = []
    for f in bm.faces:
        if len(f.verts) != 4 or f.material_index >= len(kinds): continue
        k = kinds[f.material_index]
        if not k: continue
        (TW, TH), sreg, creg, fpx, tpx = TEXS[k]
        us = [l[lay].uv for l in f.loops]
        bb = (round(min(u.x for u in us) * TW), round((1 - max(u.y for u in us)) * TH))
        bb = bb + (round(max(u.x for u in us) * TW) - bb[0], round((1 - min(u.y for u in us)) * TH) - bb[1])
        st = match(bb, sreg); ci = match(bb, creg)
        if not (st or ci): continue
        vs = [v.co.copy() for v in f.verts]
        c = sum(vs, Vector()) / 4; n = f.normal.copy()
        e1, e2 = vs[1] - vs[0], vs[2] - vs[1]
        if e1.length >= e2.length: right, w, h, up = e1.normalized(), e1.length, e2.length, e2.normalized()
        else: right, w, h, up = e2.normalized(), e2.length, e1.length, e1.normalized()
        up = n.cross(right).normalized()
        fuv = ((fpx[0] + 0.5) / TW, 1 - (fpx[1] + 0.5) / TH); tuv = ((tpx[0] + 0.5) / TW, 1 - (tpx[1] + 0.5) / TH)
        jobs.append((st, c, right, up, n, w, h, f.material_index, fuv, tuv))
    for st, c, right, up, n, w, h, mi, fuv, tuv in jobs:
        if st:
            r = 0.075 * h
            tube(bm, stadium(c + n * (0.55 * r), right, up, n, 0.95 * w, 0.84 * h), r, mi, fuv)
            plate(bm, c + n * 0.00001, right, up, n, 0.60 * w, 0.17 * h, 0.00018, mi, tuv)
        else:
            r = 0.075 * h; R = 0.42 * h
            pts = [(c + n * (0.55 * r) + right * (R * math.cos(a)) + up * (R * math.sin(a)), n)
                   for a in [2 * math.pi * k / 24 for k in range(24)]]
            tube(bm, pts, r, mi, fuv)
    bm.to_mesh(o.data); bm.free()
    if jobs: o['port_v1'] = 1
    return len(jobs)

def apply_all():
    return {o.name: n for o in bpy.data.objects for n in [apply_obj(o)] if n}

ESIM_SKIP = {'SM_SimTepsisi', 'SM_SimZarf', 'SM_SimPin', 'SM_SimPin_Halka'}

def export(root_name, path, skip=()):
    bpy.ops.object.select_all(action='DESELECT')
    r = bpy.data.objects[root_name]; r.select_set(True)
    for o in r.children_recursive:
        if o.name.split('.')[0] not in skip: o.select_set(True)
    bpy.context.view_layer.objects.active = r
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, use_mesh_modifiers=True, path_mode='STRIP', embed_textures=False,
                             mesh_smooth_type='FACE', object_types={'EMPTY', 'MESH'}, add_leaf_bones=False)
