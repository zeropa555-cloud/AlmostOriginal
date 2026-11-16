# Büyük ürün masası: ahşap tabla + çelik ayak ve çerçeve. Ortak yardımcılar saat_build.py'den.
# MARKER masa_v1
import bpy, bmesh, math
from mathutils import Matrix, Vector

_H = {}
exec(open(r"D:\Egitim\GitHub\AlmostOriginal\BlenderFiles\_scripts\saat_build.py", encoding="utf-8").read(), _H)
for _k in ('clear', 'mat_tex', 'UV', 'new_obj', 'fill_uv', 'add_box', 'add_cyl', 'preview', 'BL'):
    globals()[_k] = _H[_k]
ROOT = r"D:\Egitim\GitHub\AlmostOriginal"
MU = UV(2048)
def msw(i): return MU.px(100 + i * 130 + 60, 1160)
S_STEEL, S_STEEL2, S_RUB, S_LIGHT = [msw(i) for i in range(4)]
TW, TD, TH, TT = 2.8, 1.2, 0.90, 0.05      # tabla boyu, derinliği, yüksekliği, kalınlığı
LEG, INS = 0.06, 0.07                     # ayak kesiti, kenardan içerilik

def uvreg(bm, f, reg, u, v):
    lay = bm.loops.layers.uv.verify(); rx, ry, rw, rh = reg
    for l in f.loops:
        c = l.vert.co; l[lay].uv = MU.px(rx + u(c) * rw, ry + v(c) * rh)

def build():
    root = bpy.data.objects.new('UrunMasasi', None); bpy.context.scene.collection.objects.link(root)
    m = mat_tex('MAT_Masa', 'T_UrunMasasi.png', 0.7, 0.0)
    bm = bmesh.new()
    # tabla
    fs = add_box(bm, (0, 0, TH - TT / 2), (TW, TD, TT))
    bmesh.ops.bevel(bm, geom=list({e for f in fs for e in f.edges}), offset=0.004, segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)
    bm.normal_update()
    top = list(bm.faces)
    for f in top:
        n = f.normal
        if n.z > 0.7: uvreg(bm, f, (0, 0, 2048, 880), lambda c: (c.x + TW / 2) / TW, lambda c: (TD / 2 - c.y) / TD)
        elif n.z < -0.7: uvreg(bm, f, (0, 0, 2048, 880), lambda c: (TW / 2 - c.x) / TW, lambda c: (TD / 2 - c.y) / TD)
        elif abs(n.y) >= abs(n.x): uvreg(bm, f, (0, 920, 2048, 120), lambda c: (c.x + TW / 2) / TW, lambda c: (TH - c.z) / TT)
        else: uvreg(bm, f, (0, 920, 2048, 120), lambda c: (c.y + TD / 2) / TD * TD / TW, lambda c: (TH - c.z) / TT)
    # çelik: 4 ayak, tabla altı çerçeve, alt bağlantı çubukları, ayak pabuçları
    steel = []
    lx, ly = TW / 2 - INS, TD / 2 - INS
    zt = TH - TT
    for sx in (-1, 1):
        for sy in (-1, 1):
            steel += add_box(bm, (sx * lx, sy * ly, (zt + 0.012) / 2), (LEG, LEG, zt - 0.012))
            fill_uv(bm, add_box(bm, (sx * lx, sy * ly, 0.006), (LEG + 0.012, LEG + 0.012, 0.012)), S_RUB)
    fh = 0.07
    for sy in (-1, 1):
        steel += add_box(bm, (0, sy * ly, zt - fh / 2), (2 * lx, 0.03, fh))
        steel += add_box(bm, (0, sy * ly, 0.16), (2 * lx, 0.03, 0.04))
    for sx in (-1, 1):
        steel += add_box(bm, (sx * lx, 0, zt - fh / 2), (0.03, 2 * ly, fh))
        steel += add_box(bm, (sx * lx, 0, 0.16), (0.03, 2 * ly, 0.04))
    steel += add_box(bm, (0, 0, zt - fh / 2), (0.03, 2 * ly, fh))      # ortada destek
    fill_uv(bm, steel, S_STEEL)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    o = new_obj('SM_Masa', bm, [m], root)
    return root

def make():
    clear(); build()
    bpy.ops.wm.save_as_mainfile(filepath=BL + r"\UrunMasasi.blend")

def export_fbx():
    bpy.ops.object.select_all(action='DESELECT')
    r = bpy.data.objects['UrunMasasi']; r.select_set(True)
    for o in r.children_recursive: o.select_set(True)
    bpy.context.view_layer.objects.active = r
    bpy.ops.export_scene.fbx(filepath=ROOT + r"\Assets\_Project\Models\Props\UrunMasasi.fbx", use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, use_mesh_modifiers=True, path_mode='STRIP',
                             embed_textures=False, mesh_smooth_type='FACE', object_types={'EMPTY', 'MESH'}, add_leaf_bones=False)
