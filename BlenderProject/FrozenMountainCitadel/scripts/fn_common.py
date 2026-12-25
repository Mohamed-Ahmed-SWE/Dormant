"""Shared Blender library for the Frozen Mountain Citadel build (v2, orchestrator-owned).

Every agent module imports this. It holds:
  * project paths and the frozen shared contracts (shared/*.json)
  * the deterministic world layout (terrain profile, routes, sites, stair/courtyard/temple frame)
  * collection ownership helpers that make reruns safe
  * small mesh helpers (bmesh based, no bpy.ops) and instancing
  * terrain height sampling for prop placement (cache written by 02_terrain)
"""
import bpy, bmesh, math, json, os, sys, random, importlib.util
from mathutils import Vector, Matrix, Euler, noise
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def P(*parts):
    return os.path.join(ROOT, *parts)


def load_json(rel):
    with open(P(rel), "r", encoding="utf-8") as f:
        return json.load(f)


def save_json(rel, data):
    path = P(rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=2)
    return path


sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_layout as LY
SPEC = load_json("shared/project_spec.json")
MATC = load_json("shared/material_contract.json")
SEED = LY.SEED


def log(agent, msg):
    print(f"[FN:{agent}] {msg}")


def rng(tag):
    return random.Random(f"{SEED}:{tag}")


def load_module(fname):
    """Import scripts/<fname>.py (names start with digits, so use importlib)."""
    key = "fn_" + fname
    if key in sys.modules:
        return sys.modules[key]
    spec = importlib.util.spec_from_file_location(key, P("scripts", fname + ".py"))
    mod = importlib.util.module_from_spec(spec)
    sys.modules[key] = mod
    spec.loader.exec_module(mod)
    return mod


def reload_all():
    for k in [k for k in sys.modules if k.startswith("fn_")]:
        del sys.modules[k]


# ---------------------------------------------------------------- scene setup
def ensure_scene_units():
    s = bpy.context.scene
    s.unit_settings.system = "METRIC"
    s.unit_settings.scale_length = 1.0
    s.unit_settings.length_unit = "METERS"


def reset_empty_scene():
    """Fresh empty file (used by standalone module runs)."""
    bpy.ops.wm.read_homefile(use_empty=True)
    ensure_scene_units()


def coll(path):
    """Collection by path 'Parent/Child' (nested like the reference outliner)."""
    parent = bpy.context.scene.collection
    c = None
    for part in path.split("/"):
        c = bpy.data.collections.get(part)
        if c is None:
            c = bpy.data.collections.new(part)
        if c.name not in parent.children:
            parent.children.link(c)
        parent = c
    return c


def clear_colls(paths, mesh_prefixes=()):
    """Delete every object in the given collections (owner-only reruns)."""
    for pth in paths:
        c = bpy.data.collections.get(pth.split("/")[-1])
        if not c:
            continue
        for o in list(c.all_objects):
            bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)
    for cu in list(bpy.data.curves):
        if cu.users == 0:
            bpy.data.curves.remove(cu)
    for l in list(bpy.data.lights):
        if l.users == 0:
            bpy.data.lights.remove(l)


def build_outliner():
    for p in SPEC["outliner"]:
        coll(p)


def sort_collections():
    sc = bpy.context.scene.collection
    tops = sorted({p.split("/")[0] for p in SPEC["outliner"]})
    for name in tops:
        c = bpy.data.collections.get(name)
        if c and c.name in sc.children:
            sc.children.unlink(c)
            sc.children.link(c)


# ---------------------------------------------------------------- materials
def mat(name):
    m = bpy.data.materials.get(name)
    if m is not None:
        return m
    lib = load_module("05_materials")
    return lib.build_material(name)


# ---------------------------------------------------------------- mesh helpers
def mesh_from_bm(bm, name):
    me = bpy.data.meshes.get(name)
    if me is None:
        me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return me


def obj_from_mesh(name, me, collection, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), mats=None, smooth=None):
    o = bpy.data.objects.new(name, me)
    o.location = loc
    o.rotation_euler = rot
    o.scale = scale
    collection.objects.link(o)
    if mats:
        if len(me.materials) == 0:
            for m in mats:
                me.materials.append(m)
    if smooth is not None:
        for p in me.polygons:
            p.use_smooth = smooth
    return o


def set_mats(me, mats):
    me.materials.clear()
    for m in mats:
        me.materials.append(m)


def bm_box(bm, cx, cy, cz, sx, sy, sz, mat_index=0, rot_z=0.0):
    """Axis box centred at (cx,cy) with its *bottom* at cz."""
    hx, hy = sx / 2, sy / 2
    c, s = math.cos(rot_z), math.sin(rot_z)
    pts = []
    for z in (cz, cz + sz):
        for (x, y) in ((-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)):
            pts.append(bm.verts.new((cx + x * c - y * s, cy + x * s + y * c, z)))
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    out = []
    for q in f:
        face = bm.faces.new([pts[i] for i in q])
        face.material_index = mat_index
        out.append(face)
    return out


def bm_cyl(bm, cx, cy, cz, r_bot, r_top, h, seg=16, mat_index=0, cap=True, flute=0.0, flutes=0):
    vb, vt = [], []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        k = 1.0
        if flutes:
            k = 1.0 - flute * (0.5 + 0.5 * math.cos(a * flutes))
        vb.append(bm.verts.new((cx + math.cos(a) * r_bot * k, cy + math.sin(a) * r_bot * k, cz)))
        vt.append(bm.verts.new((cx + math.cos(a) * r_top * k, cy + math.sin(a) * r_top * k, cz + h)))
    for i in range(seg):
        j = (i + 1) % seg
        f = bm.faces.new((vb[i], vb[j], vt[j], vt[i]))
        f.material_index = mat_index
    if cap:
        f = bm.faces.new(list(reversed(vb)))
        f.material_index = mat_index
        f = bm.faces.new(vt)
        f.material_index = mat_index
    return vb, vt


def bm_transform(bm, matrix, verts=None):
    bmesh.ops.transform(bm, matrix=matrix, verts=verts if verts is not None else bm.verts)


def proto(name, builder):
    """Shared mesh datablock (prototype) for linked-duplicate instancing."""
    me = bpy.data.meshes.get(name)
    if me is not None and me.users > 0:
        return me
    if me is not None:
        bpy.data.meshes.remove(me)
    return builder(name)


def inst(name, me, collection, loc, rot=(0, 0, 0), scale=1.0):
    if isinstance(scale, (int, float)):
        scale = (scale, scale, scale)
    o = bpy.data.objects.new(name, me)
    o.location = loc
    o.rotation_euler = rot
    o.scale = scale
    collection.objects.link(o)
    return o


def empty(name, collection, loc, kind="PLAIN_AXES", size=1.0, rot=(0, 0, 0), props=None):
    o = bpy.data.objects.new(name, None)
    o.empty_display_type = kind
    o.empty_display_size = size
    o.location = loc
    o.rotation_euler = rot
    collection.objects.link(o)
    for k, v in (props or {}).items():
        if isinstance(v, (list, tuple)) and all(isinstance(x, (int, float)) for x in v):
            v = [float(x) for x in v]  # FBX custom vector props must be floats
        o[k] = v
    return o


def rock_mesh(name, radius=1.0, seed=0, flat=0.65, detail=2, jag=0.35):
    """Angular rock: subdivided icosphere displaced by noise, flattened bottom."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=detail, radius=radius)
    off = Vector((seed * 13.1, seed * 7.7, seed * 3.3))
    for v in bm.verts:
        n = noise.noise(v.co * 0.9 / radius + off)
        n2 = noise.noise(v.co * 2.3 / radius + off * 1.7)
        v.co *= 1.0 + jag * n + 0.12 * n2
        v.co.z *= flat
        if v.co.z < -0.15 * radius:
            v.co.z = -0.15 * radius + (v.co.z + 0.15 * radius) * 0.25
    # facet: no smoothing, slight random planar cuts
    me = mesh_from_bm(bm, name)
    for p in me.polygons:
        p.use_smooth = False
    return me


# ---------------------------------------------------------------- terrain sampling
_HCACHE = None


def height_grid():
    """(heights[N,N], half, cell). Row index = y, column = x. Written by 02_terrain."""
    global _HCACHE
    if _HCACHE is not None:
        return _HCACHE
    path = P("cache", "terrain_heights.npy")
    if not os.path.exists(path):
        log("common", "terrain cache missing -> computing via 02_environment")
        load_module("02_environment").compute(save=True)
    h = np.load(path)
    _HCACHE = (h, LY.HALF, LY.CELL)
    return _HCACHE


def invalidate_height_cache():
    global _HCACHE
    _HCACHE = None


def ground(x, y):
    h, half, cell = height_grid()
    n = h.shape[0]
    fx = (x + half) / cell
    fy = (y + half) / cell
    ix = int(min(max(math.floor(fx), 0), n - 2))
    iy = int(min(max(math.floor(fy), 0), n - 2))
    tx = min(max(fx - ix, 0.0), 1.0)
    ty = min(max(fy - iy, 0.0), 1.0)
    a = h[iy, ix] * (1 - tx) + h[iy, ix + 1] * tx
    b = h[iy + 1, ix] * (1 - tx) + h[iy + 1, ix + 1] * tx
    return float(a * (1 - ty) + b * ty)


def ground_normal(x, y, e=1.0):
    dx = ground(x + e, y) - ground(x - e, y)
    dy = ground(x, y + e) - ground(x, y - e)
    return Vector((-dx, -dy, 2 * e)).normalized()


def save_blend_copy(rel):
    path = P(rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=path, copy=True, compress=True)
    return path


def layout_state():
    """Layout values that depend on the terrain build (outpost z, stairs, summit, trail) - written by 02."""
    return load_json("cache/layout_state.json")


def update_task(agent, status, extra=None):
    tb = load_json("shared/task_board.json")
    tb["agents"].setdefault(agent, {})["status"] = status
    if extra:
        tb["agents"][agent].update(extra)
    save_json("shared/task_board.json", tb)


def add_blocker(agent, text):
    tb = load_json("shared/task_board.json")
    entry = {"agent": agent, "blocker": text}
    if entry not in tb["blockers"]:
        tb["blockers"].append(entry)
    save_json("shared/task_board.json", tb)


def model_path(name):
    """Poly Haven model inside the Unity project, or None."""
    base = os.path.normpath(os.path.join(ROOT, "..", "..", "Assets", "_Dormant", "Environment", "PolyHaven", "Models", name, name + ".fbx"))
    return base if os.path.exists(base) else None


_MODEL_CACHE = {}


def import_model(name, collection_name="00_References"):
    """Import a Poly Haven FBX once; returns a list of mesh datablocks (joined) or None."""
    if name in _MODEL_CACHE and all(m.name in bpy.data.meshes for m in _MODEL_CACHE[name]):
        return _MODEL_CACHE[name]
    key = "MSH_EXT_" + name
    if key in bpy.data.meshes:
        _MODEL_CACHE[name] = [bpy.data.meshes[key]]
        return _MODEL_CACHE[name]
    path = model_path(name)
    if not path:
        return None
    before = set(bpy.data.objects)
    before_me = set(bpy.data.meshes)
    before_mt = set(bpy.data.materials)
    before_im = set(bpy.data.images)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH"]
    if not meshes:
        for o in new:
            bpy.data.objects.remove(o, do_unlink=True)
        return None
    # bake world transform into a single mesh, origin at bottom centre, scale to metres
    bm = bmesh.new()
    for o in meshes:
        tmp = bmesh.new()
        tmp.from_mesh(o.data)
        bmesh.ops.transform(tmp, matrix=o.matrix_world, verts=tmp.verts)
        me_tmp = bpy.data.meshes.new("tmp")
        tmp.to_mesh(me_tmp)
        tmp.free()
        bm.from_mesh(me_tmp)
        bpy.data.meshes.remove(me_tmp)
    xs = [v.co.x for v in bm.verts]; ys = [v.co.y for v in bm.verts]; zs = [v.co.z for v in bm.verts]
    cx, cy, mz = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs)
    bmesh.ops.translate(bm, vec=Vector((-cx, -cy, -mz)), verts=bm.verts)
    me = mesh_from_bm(bm, key)
    me.materials.clear()
    me["fn_height"] = max(zs) - mz
    me["fn_size"] = max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - mz)
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m not in before_me and m.users == 0 and m.name != key:
            bpy.data.meshes.remove(m)
    me.use_fake_user = True
    for mt in list(bpy.data.materials):
        if mt not in before_mt and mt.users == 0:
            bpy.data.materials.remove(mt)
    for im in list(bpy.data.images):
        if im not in before_im and im.users == 0:
            bpy.data.images.remove(im)
    _MODEL_CACHE[name] = [me]
    return _MODEL_CACHE[name]
