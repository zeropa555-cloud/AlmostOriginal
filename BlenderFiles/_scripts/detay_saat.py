# Saatlere küçük detaylar: Kayısı Saat 9 hoparlör yarıkları, Samsara mikrofon deliği ve yuvarlatılmış kordon tırnakları.
# detay_build.py'deki add_decals'ı kullanır. MARKER detay_saat_v1
import bpy, bmesh
from mathutils import Vector

_D = {}
exec(open(r"D:\Egitim\GitHub\AlmostOriginal\BlenderFiles\_scripts\detay_build.py", encoding="utf-8").read(), _D)
add_decals, export, ITEMS, BL = _D['add_decals'], _D['export'], _D['ITEMS'], _D['BL']
SLOTS = (0, 300, 480, 160)
MIC = (700, 0, 80, 80)

def _islands(bm):
    seen = set(); out = []
    for f in bm.faces:
        if f.index in seen: continue
        st = [f]; fs = []
        while st:
            g = st.pop()
            if g.index in seen: continue
            seen.add(g.index); fs.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen: st.append(h)
        out.append(fs)
    return out

def _box(fs):
    vs = {v for f in fs for v in f.verts}
    return Vector([min(v.co[i] for v in vs) for i in range(3)]), Vector([max(v.co[i] for v in vs) for i in range(3)]), vs

def remove_boxes(obj, boxes, off):
    """Ürün koordinatında verilen (min,max) kutularına uyan 6 yüzlü parçaları siler."""
    bm = bmesh.new(); bm.from_mesh(obj.data); n = 0
    for fs in _islands(bm):
        mn, mx, vs = _box(fs)
        for bmn, bmx in boxes:
            if (mn - (Vector(bmn) + off)).length < 0.0003 and (mx - (Vector(bmx) + off)).length < 0.0003:
                bmesh.ops.delete(bm, geom=list(vs), context='VERTS'); n += 1; break
    bm.to_mesh(obj.data); bm.free(); return n

def round_lugs(obj):
    """Kasadaki 6 yüzlü kutu tırnakları: dış ucun üstünü aşağı eğ, kenarları yuvarla."""
    bm = bmesh.new(); bm.from_mesh(obj.data); n = 0
    for fs in _islands(bm):
        if len(fs) != 6: continue
        mn, mx, vs = _box(fs)
        sy = 1 if (mn.y + mx.y) > 0 else -1
        outer = mx.y if sy > 0 else mn.y
        for v in vs:
            if abs(v.co.y - outer) < 1e-5 and v.co.z > (mn.z + mx.z) / 2: v.co.z -= 0.0016
        edges = list({e for f in fs for e in f.edges})
        bmesh.ops.bevel(bm, geom=edges, offset=0.0009, segments=3, profile=0.5, affect='EDGES', clamp_overlap=True)
        n += 1
    bm.to_mesh(obj.data); bm.free(); return n

def _bmin(o):
    cs = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return Vector([min(c[i] for c in cs) for i in range(3)])

def kayisi(ref_kasa_min=(-0.019, -0.0227, 0.0399)):
    kasa = bpy.data.objects['SM_Saat_Kasa']; tus = bpy.data.objects['SM_Saat_Tuslar']
    if tus.get('detay_saat_v1'): return 'zaten'
    off = _bmin(kasa) - Vector(ref_kasa_min)
    r = remove_boxes(tus, [((-0.0192, -0.007, 0.0438), (-0.0189, 0.003, 0.0445)), ((-0.0192, -0.007, 0.046), (-0.0189, 0.003, 0.0467))], off)
    add_decals(kasa, [((-0.019, -0.002, 0.04525), '-x', 0.0104, 0.0036, SLOTS)], off)
    tus['detay_saat_v1'] = 1
    return r, list(off)

def samsara(ref_kasa_min=(-0.0215, -0.0256, 0.042)):
    kasa = bpy.data.objects['SM_Sam_Kasa']; tus = bpy.data.objects['SM_Sam_Tuslar']
    if tus.get('detay_saat_v1'): return 'zaten'
    off = _bmin(kasa) - Vector(ref_kasa_min)
    r = remove_boxes(tus, [((-0.0219, -0.0006, 0.0462), (-0.0214, 0.0006, 0.0474))], off)
    l = round_lugs(kasa)
    add_decals(kasa, [((-0.0215, 0.0, 0.0468), '-x', 0.0014, 0.0014, MIC)], off)
    tus['detay_saat_v1'] = 1
    return r, l, list(off)
