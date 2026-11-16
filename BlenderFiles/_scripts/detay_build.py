# Telefon ve tablete gerçekçi küçük detaylar: USB-C, hoparlör ızgarası (ortak saydam çıkartma dokusu), kalemi yumuşat.
# MARKER detay_v1
import bpy, bmesh
from mathutils import Vector

ROOT = r"D:\Egitim\GitHub\AlmostOriginal"
TEX = ROOT + r"\Assets\_Project\Textures\Products"
ITEMS = ROOT + r"\Assets\_Project\Models\Items"
BL = ROOT + r"\BlenderFiles"
TW, TH = 1024, 512
USB = (0, 0, 480, 156)
GRILL = (0, 200, 600, 60)

def detail_mat():
    m = bpy.data.materials.get('MAT_Detay') or bpy.data.materials.new('MAT_Detay')
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial'); bs = nt.nodes.new('ShaderNodeBsdfPrincipled')
    bs.inputs['Roughness'].default_value = 0.35; bs.inputs['Metallic'].default_value = 0.3
    im = bpy.data.images.load(TEX + r"\T_Detaylar.png", check_existing=True)
    tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = im
    nt.links.new(tx.outputs[0], bs.inputs['Base Color']); nt.links.new(tx.outputs[1], bs.inputs['Alpha'])
    nt.links.new(bs.outputs[0], out.inputs[0])
    try: m.blend_method = 'CLIP'
    except Exception: pass
    try: m.surface_render_method = 'DITHERED'
    except Exception: pass
    return m

def add_decals(obj, decals, off=(0, 0, 0)):
    """decals: (merkez, yön ('+y','-y','+x','-x'), genişlik, yükseklik, bölge). Merkez ürünün kendi koordinatında; off kutudaki kaydırma."""
    if obj.get('detay_v1'): return 0
    m = detail_mat()
    if m.name not in [s.name for s in obj.data.materials if s]: obj.data.materials.append(m)
    mi = [s.name if s else None for s in obj.data.materials].index(m.name)
    bm = bmesh.new(); bm.from_mesh(obj.data)
    lay = bm.loops.layers.uv.verify()
    inv = obj.matrix_world.inverted()
    n = 0
    for c, axis, w, h, (rx, ry, rw, rh) in decals:
        c = Vector(c) + Vector(off)
        sgn = 1 if axis[0] == '+' else -1; ax = 'xyz'.index(axis[1])
        e = 0.00006 * sgn
        if ax == 1:   # ön/arka kenar: genişlik x boyunca
            right = Vector((-sgn, 0, 0))   # dışarıdan bakan için ekranın sağı
        else:         # yan kenar: genişlik y boyunca
            right = Vector((0, sgn, 0))
        up = Vector((0, 0, 1)); nrm = Vector((0, 0, 0)); nrm[ax] = sgn
        p0 = c + nrm * abs(e)
        corners = [p0 - right * w / 2 - up * h / 2, p0 + right * w / 2 - up * h / 2, p0 + right * w / 2 + up * h / 2, p0 - right * w / 2 + up * h / 2]
        uvs = [(rx, ry + rh), (rx + rw, ry + rh), (rx + rw, ry), (rx, ry)]
        vs = [bm.verts.new(inv @ q) for q in corners]
        f = bm.faces.new(vs); f.material_index = mi
        for l, (u, v) in zip(f.loops, uvs): l[lay].uv = (u / TW, 1 - v / TH)
        f.normal_update()
        wn = (obj.matrix_world.to_3x3() @ f.normal)
        if wn.dot(nrm) < 0:
            bmesh.ops.reverse_faces(bm, faces=[f], flip_multires=False)
        n += 1
    bm.to_mesh(obj.data); bm.free()
    obj['detay_v1'] = 1
    return n

def smooth_obj(obj):
    for p in obj.data.polygons: p.use_smooth = True

# Ürünün kendi koordinatında detaylar
PHONE = [((0, -0.0751, 0.00415), '-y', 0.0088, 0.0029, USB)]
TABLET = [((0, -0.1241, 0.00305), '-y', 0.0092, 0.0030, USB),
          ((-0.052, -0.1241, 0.00305), '-y', 0.030, 0.0030, GRILL), ((0.052, -0.1241, 0.00305), '-y', 0.030, 0.0030, GRILL),
          ((-0.052, 0.1240, 0.00305), '+y', 0.030, 0.0030, GRILL), ((0.052, 0.1240, 0.00305), '+y', 0.030, 0.0030, GRILL)]

def bounds(o):
    cs = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return Vector([min(c[i] for c in cs) for i in range(3)])

def apply(kind, ref_min):
    """kind: 'phone' / 'tablet'. ref_min: ürün dosyasındaki çerçevenin en küçük köşesi (kaydırmayı bulmak için)."""
    name = 'SM_Cerceve' if kind == 'phone' else 'SM_Tab_Cerceve'
    o = bpy.data.objects[name]
    off = bounds(o) - Vector(ref_min)
    n = add_decals(o, PHONE if kind == 'phone' else TABLET, off)
    k = bpy.data.objects.get('SM_Kalem')
    if k: smooth_obj(k)
    return n, list(off)

def export(root_name, path):
    bpy.ops.object.select_all(action='DESELECT')
    r = bpy.data.objects[root_name]; r.select_set(True)
    for o in r.children_recursive: o.select_set(True)
    bpy.context.view_layer.objects.active = r
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, use_mesh_modifiers=True, path_mode='STRIP', embed_textures=False,
                             mesh_smooth_type='FACE', object_types={'EMPTY', 'MESH'}, add_leaf_bones=False)
