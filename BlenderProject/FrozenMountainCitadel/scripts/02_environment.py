"""AGENT 01/02 - Mountain terrain + environment: the jagged three-tier massif, modular cliff rock, rockfall, ice,
sparse vegetation, the surrounding range.

Terrain comes from fn_layout (numpy): a massif shaped around the switchback road and the stair spine, with aretes,
gullies and strata (ledges + cliff bands), the summit tower and spires; the road, terrace, stairs and arena are cut in.
v3: layered modular cliff meshes - closed, faceted, procedurally fractured rock bodies (8 prototypes, instanced,
with a low LOD) embedded in steep ground and on the spires, never on or next to a path. Small rockfall rubble on the
road's uphill banks. Pines only as sparse clusters in the valley and foothills.
Owns: 00_Environment/*  03_Vegetation/*
Writes: cache/terrain_heights.npy, cache/terrain_mask.npy, cache/layout_state.json, manifests/dressing.json,
        exports/unity/FN_Height.raw, FN_Mask.raw, FN_Terrain.json
"""
import bpy, bmesh, os, sys, math, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
import fn_layout as LY
from mathutils import Vector, Matrix, noise

AGENT = "02_environment"
OWN = ["00_Environment/Terrain", "00_Environment/Rocks_Cliffs", "00_Environment/Caves", "00_Environment/Ice",
       "03_Vegetation/Pine_Trees", "03_Vegetation/Bushes", "03_Vegetation/Dead_Trees"]


def M(*n):
    return [C.mat(x) for x in n]


def dilate(mask, it):
    m = mask.copy()
    for _ in range(it):
        p = np.pad(m, 1)
        m = p[1:-1, 1:-1] | p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]
    return m


# ---------------------------------------------------------------- compute + state
def compute(save=True):
    H, masks, locked, S = LY.heights()
    if save:
        os.makedirs(C.P("cache"), exist_ok=True)
        np.save(C.P("cache", "terrain_heights.npy"), H.astype(np.float32))
        np.save(C.P("cache", "terrain_locked.npy"), locked)
        mk = np.stack([masks["trail"], masks["camp"], masks["paving"]], -1).astype(np.float32)
        np.save(C.P("cache", "terrain_mask.npy"), mk)
        st = S["stairs"]
        def v(a):
            return [float(x) for x in a]
        flights = [{"p0": v(f["p0"]), "p1": v(f["p1"]), "z0": float(f["z0"]), "z1": float(f["z1"]), "n": int(f["n"]), "dir": v(f["dir"])} for f in st["flights"]]
        landings = []
        for L in st["landings"]:
            e = {"c": v(L["c"]), "z": float(L["z"]), "kind": L["kind"], "dir_in": v(L["dir_in"]), "dir_out": v(L["dir_out"])}
            e.update({"len": float(L["len"])} if L["kind"] == "straight" else {"radius": float(L["radius"]), "reach": float(L["reach"])})
            landings.append(e)
        cz = float(H[int(round(LY.SPAWN[1] + LY.HALF)), int(round(LY.SPAWN[0] + LY.HALF))])
        state = {"outpost": {"c": list(LY.OUTPOST["c"]), "z": LY.OUTPOST["z"], "r": LY.OUTPOST["r"]},
                 "summit": {"c": [float(x) for x in S["summit"]["c"]], "z": LY.SUMMIT_Z, "r": LY.SUMMIT_R, "arena_r": LY.ARENA_R, "altar_r": LY.ALTAR_R},
                 "camp": {"c": list(LY.CAMP["c"]), "z": LY.CAMP["z"], "r": LY.CAMP["r"]},
                 "spawn": [LY.SPAWN[0], LY.SPAWN[1], cz],
                 "stairs": {"flights": flights, "landings": landings, "steps": int(sum(f["n"] for f in flights)),
                            "width": LY.STAIR_W, "rise": LY.STEP_RISE, "run": LY.STEP_RUN},
                 "trail": [[round(float(a), 3) for a in p] for p in S["trail"]], "trail_len": S["trail_len"], "trail_w": LY.TRAIL_W,
                 "pullouts": [[float(a) for a in p] for p in S["pullouts"]], "pullout_r": LY.PULLOUT_R,
                 "spires": [[float(a) for a in p] for p in S["spires"]]}
        C.save_json("cache/layout_state.json", state)
        C.invalidate_height_cache()
    return H, masks, locked, S


# ---------------------------------------------------------------- terrain mesh
def build_terrain(H, MK, chunks=8):
    col = C.coll("00_Environment/Terrain")
    n = H.shape[0]
    xs = np.linspace(-LY.HALF, LY.HALF, n)
    X, Y = np.meshgrid(xs, xs)
    step = (n - 1) // chunks
    mat = C.mat("M_Terrain")
    for cj in range(chunks):
        for ci in range(chunks):
            i0, i1 = ci * step, (ci + 1) * step if ci < chunks - 1 else n - 1
            j0, j1 = cj * step, (cj + 1) * step if cj < chunks - 1 else n - 1
            sx = X[j0:j1 + 1, i0:i1 + 1]; sy = Y[j0:j1 + 1, i0:i1 + 1]; sz = H[j0:j1 + 1, i0:i1 + 1]
            rows, cols = sz.shape
            verts = np.stack([sx.ravel(), sy.ravel(), sz.ravel()], -1)
            idx = np.arange(rows * cols).reshape(rows, cols)
            q = np.stack([idx[:-1, :-1].ravel(), idx[:-1, 1:].ravel(), idx[1:, 1:].ravel(), idx[1:, :-1].ravel()], -1)
            name = f"TER_Chunk_{cj}{ci}"
            me = bpy.data.meshes.get(name) or bpy.data.meshes.new(name)
            me.clear_geometry()
            me.vertices.add(len(verts)); me.vertices.foreach_set("co", verts.astype(np.float32).ravel())
            me.loops.add(q.size); me.loops.foreach_set("vertex_index", q.astype(np.int32).ravel())
            me.polygons.add(len(q)); me.polygons.foreach_set("loop_start", (np.arange(len(q)) * 4).astype(np.int32))
            me.update(calc_edges=True)
            ca = me.color_attributes.new("FN_Mask", "FLOAT_COLOR", "POINT")
            mm = MK[j0:j1 + 1, i0:i1 + 1].reshape(-1, 3)
            colr = np.ones((len(verts), 4), np.float32); colr[:, :3] = mm
            ca.data.foreach_set("color", colr.ravel())
            uv = me.uv_layers.new(name="UVMap")
            lv = q.ravel()
            uv.data.foreach_set("uv", np.stack([verts[lv, 0] / 6.0, verts[lv, 1] / 6.0], -1).astype(np.float32).ravel())
            me.materials.append(mat)
            me.polygons.foreach_set("use_smooth", np.ones(len(q), bool))
            C.obj_from_mesh(name, me, col)


# ---------------------------------------------------------------- Poly Haven models
_FACING = {}


def model(mid, snow=0.5):
    meshes = C.import_model(mid)
    if not meshes:
        C.add_blocker(AGENT, f"model {mid} missing")
        return None
    me = meshes[0]
    if len(me.materials) == 0:
        me.materials.append(C.load_module("05_materials").model_material(mid, snow))
    return me


def facing(me):
    """Area-weighted mean horizontal normal of a mesh = the side its scanned face looks to."""
    if me.name in _FACING:
        return _FACING[me.name]
    v = Vector((0, 0, 0))
    for p in me.polygons:
        v += Vector((p.normal.x, p.normal.y, 0)) * p.area
    if v.length < 1e-6:
        v = Vector((0, -1, 0))
    _FACING[me.name] = v.normalized()
    return _FACING[me.name]


def yaw_to_face(me, out_dir):
    f = facing(me)
    return math.atan2(out_dir[1], out_dir[0]) - math.atan2(f.y, f.x)


# ---------------------------------------------------------------- cliffs & rocks
def dist_to_locked(locked, maxd=24):
    """Approximate distance (m) from every cell to the nearest walkable/built cell, capped at maxd."""
    d = np.full(locked.shape, float(maxd))
    m = locked.copy()
    d[m] = 0
    for k in range(1, maxd):
        m2 = dilate(m, 1)
        d[m2 & ~m] = k * LY.CELL
        m = m2
    return d


def sample_h(H, x, y):
    """Bilinear height at Blender (x, y) arrays, clamped to the map."""
    fx = np.clip((np.asarray(x, float) + LY.HALF) / LY.CELL, 0, H.shape[1] - 1.001)
    fy = np.clip((np.asarray(y, float) + LY.HALF) / LY.CELL, 0, H.shape[0] - 1.001)
    i0 = np.floor(fx).astype(int); j0 = np.floor(fy).astype(int); tx = fx - i0; ty = fy - j0
    return (H[j0, i0] * (1 - tx) * (1 - ty) + H[j0, i0 + 1] * tx * (1 - ty) + H[j0 + 1, i0] * (1 - tx) * ty + H[j0 + 1, i0 + 1] * tx * ty)


def dress_rocks(H, locked, S, dressing, count=12):
    """A handful of big scanned boulders, half sunk into gentle ground beside the trail (never on it)."""
    col = C.coll("00_Environment/Rocks_Cliffs")
    r = C.rng("rocks")
    mm = C.load_module("05_materials")
    boulder = model("boulder_01", 0.55)
    if boulder is None:
        return 0, 0
    boulder.materials.clear()
    boulder.materials.append(mm.model_material("boulder_01", 0.6, (0.62, 0.66, 0.78)))
    gy, gx = np.gradient(H, LY.CELL)
    slope = np.degrees(np.arctan(np.hypot(gx, gy)))
    dl = dist_to_locked(locked, 12)
    tr = np.array(C.layout_state()["trail"])
    k = 0
    taken = []
    idx = list(range(20, len(tr) - 20, 9))
    r.shuffle(idx)
    for t in idx:
        if k >= count:
            break
        a, b = tr[t - 2], tr[t + 2]
        tang = Vector((b[0] - a[0], b[1] - a[1], 0)).normalized()
        side = Vector((-tang.y, tang.x, 0)) * (1 if r.random() < 0.5 else -1)
        size = r.uniform(2.2, 3.6)
        p = Vector((tr[t][0], tr[t][1], 0)) + side * (LY.TRAIL_W / 2 + 1.2 + size * 0.5)
        i, j = int(round(p.x + LY.HALF)), int(round(p.y + LY.HALF))
        if not (0 < i < H.shape[1] - 1 and 0 < j < H.shape[0] - 1) or locked[j, i] or slope[j, i] > 24 or dl[j, i] < size * 0.45 + 0.6:
            continue
        if any((p.x - u) ** 2 + (p.y - w) ** 2 < 900 for u, w in taken):
            continue
        sc = size / max(0.1, boulder.get("fn_size", 1.0))
        z = float(sample_h(H, p.x, p.y)) - 0.3 * size
        yaw = r.uniform(0, 6.283)
        C.inst(f"RCK_Boulder_{k:02d}", boulder, col, (p.x, p.y, z), (0, 0, yaw), sc)
        dressing.append({"model": "boulder_01", "pos": [p.x, p.y, z], "yaw": yaw, "scale": [sc, sc, sc], "kind": "rock", "target_size": size, "sink": 0.3 * size})
        taken.append((p.x, p.y))
        k += 1
    C.log(AGENT, f"boulders {k}")
    return 0, k


# ---------------------------------------------------------------- modular cliff rock
CLIFF_PROTOS = 8


def cliff_proto(name, seed, lod=0):
    """A closed, faceted rock body: an icosphere chopped by random planes (fracture facets), then lightly displaced.
    Local frame: X along the cliff, Y out of the cliff (thin), Z up; about 2 x 1.2 x 2.4 units, base at z = 0."""
    r = C.rng(f"clf{seed}")
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3 if lod == 0 else 2, radius=1.0)
    bmesh.ops.scale(bm, vec=Vector((1.0, 0.62 + 0.1 * r.random(), 1.25 + 0.3 * r.random())), verts=bm.verts)
    for k in range(7 + seed % 4):
        th = r.uniform(0, 2 * math.pi); ph = r.uniform(-0.9, 1.2)
        nrm = Vector((math.cos(th) * math.cos(ph), math.sin(th) * math.cos(ph) * 0.7, math.sin(ph))).normalized()
        if k == 0:
            nrm = Vector((r.uniform(-0.15, 0.15), r.uniform(-0.1, 0.1), 1.0)).normalized()      # a ledge on top for snow
        co = nrm * r.uniform(0.62, 0.86) * (1.2 if k == 0 else 1.0)
        geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
        res = bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-4, plane_co=co, plane_no=nrm, clear_outer=True)
        edges = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
        if edges:
            bmesh.ops.holes_fill(bm, edges=edges, sides=0)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    if lod == 0:
        for v in bm.verts:
            n = noise.noise(v.co * 3.1 + Vector((seed * 1.7, 0, 0)))
            v.co += v.normal * n * 0.035
    zmin = min(v.co.z for v in bm.verts)
    bmesh.ops.translate(bm, vec=Vector((0, 0, -zmin)), verts=bm.verts)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = False
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_FrozenRock"))
    return me


def world_matrix(ob):
    """Row-major 4x4 world matrix as 16 floats (Blender space)."""
    m = Matrix.LocRotScale(ob.location, ob.rotation_euler, ob.scale)
    return [float(v) for row in m for v in row]


def cliff_prototype_objects():
    """The prototypes (and their LOD1) as objects far below the map, for the Unity export (FN2_Cliffs)."""
    col = C.coll("00_Environment/Rocks_Cliffs")
    for k in range(CLIFF_PROTOS):
        for suf in ("", "_LOD1"):
            me = bpy.data.meshes.get(f"MSH_CLF_Proto{k}{suf}")
            if me is None:
                me = cliff_proto(f"MSH_CLF_Proto{k}{suf}", k, lod=1 if suf else 0)
            if bpy.data.objects.get(f"CLF_Proto{k}{suf}") is None:
                C.inst(f"CLF_Proto{k}{suf}", me, col, (0.0, 0.0, -400.0))


def place_cliffs(H, locked, S, dressing, max_count=320):
    """Cliff bodies on steep ground (40-78 deg), facing out of the slope, leaning slightly out (small overhangs),
    embedded a third of their depth; kept clear of every path by their own size."""
    col = C.coll("00_Environment/Rocks_Cliffs")
    r = C.rng("cliffs")
    protos = [C.proto(f"MSH_CLF_Proto{k}", lambda nm, k=k: cliff_proto(nm, k)) for k in range(CLIFF_PROTOS)]
    cliff_prototype_objects()
    gy, gx = np.gradient(H, LY.CELL)
    slope = np.degrees(np.arctan(np.hypot(gx, gy)))
    dl = dist_to_locked(locked, 24)
    n = H.shape[0]
    cand = [(j, i) for j in range(4, n - 4, 2) for i in range(4, n - 4, 2) if 40 <= slope[j, i] <= 80]
    sxx, syy = S["summit"]["c"]
    # height of the nearest path cell (within 8 cells), to tell a cut bank (above) from a fill slope (below)
    lj, li = np.nonzero(locked)
    lz = H[lj, li]
    from collections import defaultdict
    buckets = defaultdict(list)
    for a_, b_, z_ in zip(lj, li, lz):
        buckets[(a_ // 8, b_ // 8)].append((a_, b_, z_))
    def path_z(j, i):
        best = None; bd = 1e9
        for dj in (-1, 0, 1):
            for di in (-1, 0, 1):
                for (a_, b_, z_) in buckets.get((j // 8 + dj, i // 8 + di), ()):
                    d_ = (a_ - j) ** 2 + (b_ - i) ** 2
                    if d_ < bd:
                        bd, best = d_, z_
        return best
    r.shuffle(cand)
    cand.sort(key=lambda ji: -float(H[ji]) * 0.15 - r.random() * 25)      # a little bias to the upper mountain
    placed = []
    def ok(x, y, rad):
        for (a, b, rr) in placed:
            if (x - a) ** 2 + (y - b) ** 2 < (0.65 * (rad + rr)) ** 2:
                return False
        return True
    # the summit tower: rings of bodies on its face, tops kept below the arena rim, never in the stair cut
    nt = 0
    for row, (dz, size0) in enumerate(((5.5, 7.0), (15.0, 10.0), (26.0, 11.0))):
        zrow = LY.SUMMIT_Z - dz
        nseg = 26 - row * 2
        for k in range(nseg):
            a = 2 * math.pi * (k + 0.5 * row) / nseg + r.uniform(-0.05, 0.05)
            ca, sa = math.cos(a), math.sin(a)
            rr = LY.SUMMIT_R + 0.5
            while rr < LY.SUMMIT_R + 45 and sample_h(H, sxx + ca * rr, syy + sa * rr) > zrow:
                rr += 0.5
            x, y = sxx + ca * rr, syy + sa * rr
            i, j = int(round(x + LY.HALF)), int(round(y + LY.HALF))
            if not (4 < i < n - 4 and 4 < j < n - 4) or dl[j, i] < 3.0 or rr > LY.SUMMIT_R + 44:
                continue
            size = min(size0 * r.uniform(0.8, 1.15), (LY.SUMMIT_Z - 1.5 - zrow) / 0.6) if row == 0 else size0 * r.uniform(0.8, 1.2)
            out = Vector((ca, sa, 0))
            yaw = math.atan2(out.y, out.x) - math.pi / 2
            sx_, sy_, sz_ = size * r.uniform(0.9, 1.3), size * r.uniform(0.7, 0.9), size * r.uniform(0.9, 1.2)
            pos = Vector((x, y, zrow - sz_ * 0.4)) - out * sy_ * 0.35
            kk = r.randrange(CLIFF_PROTOS)
            ob = C.inst(f"RCK_Tower_{nt:03d}", protos[kk], col, tuple(pos), (r.uniform(-0.05, 0.08), 0.0, yaw), (sx_ / 2.0, sy_ / 1.2, sz_ / 2.4))
            dressing.append({"model": f"CLF_Proto{kk}", "kind": "cliff_proc", "m16": world_matrix(ob), "size": [sx_, sy_, sz_], "collider": True})
            placed.append((x, y, size))
            nt += 1
    C.log(AGENT, f"summit tower bodies {nt}")
    for (j, i) in cand:
        if len(placed) >= max_count:
            break
        x, y = -LY.HALF + i * LY.CELL, -LY.HALF + j * LY.CELL
        if max(abs(x), abs(y)) > LY.HALF - 12:
            continue
        size = r.uniform(5.0, 13.0) * (1.25 if H[j, i] > 100 else 1.0)
        if dl[j, i] < size * 0.75 + 2.5:
            # close to a path: only a smaller body, only on ground above the path (a cut bank / the tower face)
            near_z = path_z(j, i)
            dsum = math.hypot(x - sxx, y - syy)
            tower = dsum > LY.SUMMIT_R + 1.5 and H[j, i] < LY.SUMMIT_Z - 4.0 and dsum < LY.SUMMIT_R + 40
            if near_z is None or dl[j, i] < 2.0:
                continue
            if tower:
                # the summit tower's face, below the arena: the body's top stays under the rim
                size = min(size, (LY.SUMMIT_Z - 2.0 - float(H[j, i])) / 0.55, 9.0)
                if size < 3.0:
                    continue
            elif H[j, i] < near_z + 2.5:
                continue
            else:
                size = min(size, max(2.5, (dl[j, i] - 1.2) * 1.8))
        if not ok(x, y, size):
            continue
        out = Vector((-gx[j, i], -gy[j, i], 0))
        if out.length < 1e-3:
            continue
        out.normalize()
        yaw = math.atan2(out.y, out.x) - math.pi / 2          # local +Y faces out of the slope
        lean = r.uniform(-0.06, 0.1)                             # lean out a little: small overhangs
        sx, sz = size, size * r.uniform(0.75, 1.25)
        sy = size * r.uniform(0.75, 1.0)
        z = float(H[j, i]) - sz * r.uniform(0.35, 0.5)
        pos = Vector((x, y, z)) - out * sy * 0.5
        k = r.randrange(CLIFF_PROTOS)
        ob = C.inst(f"RCK_Cliff_{len(placed):03d}", protos[k], col, tuple(pos), (lean, 0.0, yaw), (sx / 2.0, sy / 1.2, sz / 2.4))
        dressing.append({"model": f"CLF_Proto{k}", "kind": "cliff_proc", "m16": world_matrix(ob),
                         "size": [sx, sy, sz], "collider": True})
        placed.append((x, y, size))
    # the spires: tall fractured columns on their upper flanks
    nsp = 0
    for (px, py, top, rad) in S["spires"]:
        for q in range(4):
            a = r.uniform(0, 2 * math.pi); d = rad * (0.1 if q == 0 else r.uniform(0.3, 0.75))
            x, y = px + math.cos(a) * d, py + math.sin(a) * d
            z0 = float(sample_h(H, x, y))
            h = (top - z0) * (1.0 if q == 0 else r.uniform(0.4, 0.7)) + 3.0
            if h < 6:
                continue
            w = rad * (0.75 if q == 0 else r.uniform(0.45, 0.65))
            yaw = r.uniform(0, 2 * math.pi)
            k = r.randrange(CLIFF_PROTOS)
            ob = C.inst(f"RCK_Spire_{nsp:02d}", protos[k], col, (x, y, z0 - h * 0.35), (r.uniform(-0.08, 0.08), r.uniform(-0.08, 0.08), yaw),
                        (w / 2.0, w * 0.8 / 1.2, h * 1.1 / 2.4))
            dressing.append({"model": f"CLF_Proto{k}", "kind": "cliff_proc", "m16": world_matrix(ob),
                             "size": [w, w * 0.8, h], "collider": True})
            nsp += 1
    C.log(AGENT, f"cliff bodies {len(placed)}, spire columns {nsp}")
    return placed


def rockfall(H, locked, S, dressing, count=60):
    """Rubble on the road's uphill banks and below cliff bands: small fractured stones, off the road surface."""
    col = C.coll("00_Environment/Rocks_Cliffs")
    r = C.rng("rockfall")
    protos = [bpy.data.meshes.get(f"MSH_CLF_Proto{k}") for k in range(CLIFF_PROTOS)]
    tr = np.array(C.layout_state()["trail"])
    W = LY.TRAIL_W
    k = 0
    for t in r.sample(range(15, len(tr) - 15), min(len(tr) - 30, 400)):
        if k >= count:
            break
        a, b = tr[t - 2], tr[t + 2]
        tang = Vector((b[0] - a[0], b[1] - a[1], 0)).normalized()
        side = Vector((-tang.y, tang.x, 0))
        zl = float(sample_h(H, *(Vector(tr[t][:2]) + side.xy * (W / 2 + 3))))
        zr = float(sample_h(H, *(Vector(tr[t][:2]) - side.xy * (W / 2 + 3))))
        up = side if zl > zr else -side                      # the uphill (cut) side
        if max(zl, zr) - tr[t][2] < 1.5:
            continue
        for q in range(r.randint(2, 4)):
            off = W / 2 + r.uniform(0.9, 2.6)
            p = Vector((tr[t][0], tr[t][1], 0)) + up * off + tang * r.uniform(-2.5, 2.5)
            sz = r.uniform(0.35, 1.2)
            z = float(sample_h(H, p.x, p.y)) - sz * 0.3
            m = protos[r.randrange(CLIFF_PROTOS)]
            ob = C.inst(f"RCK_Rubble_{k:03d}", m, col, (p.x, p.y, z), (r.uniform(-0.4, 0.4), r.uniform(-0.4, 0.4), r.uniform(0, 6.28)),
                        (sz / 2.0, sz / 1.2, sz * 0.8 / 2.4))
            dressing.append({"model": m.name.replace("MSH_", ""), "kind": "rubble", "m16": world_matrix(ob),
                             "size": [sz, sz, sz * 0.8], "collider": False})
            k += 1
    C.log(AGENT, f"rockfall rubble {k}")


# ---------------------------------------------------------------- frozen waterfalls (solid 3D ice)
def icefall_mesh(name, H, base, out, width, seed, max_drop=40.0):
    """A frozen waterfall that hugs the cliff: rows every 0.75 m down the fall line; each row is a lobed bulge
    (several fused ice columns) whose edges tuck into the rock. Built in world space, returned with its top z."""
    r = C.rng(name)
    out = Vector((out[0], out[1], 0)).normalized()
    perp = Vector((-out.y, out.x, 0))
    x0, y0 = base
    def surf_at(px, py, z, hint):
        # march along the outward ray from (px,py) to find where the terrain drops to height z
        t = hint
        for _ in range(400):
            h = float(sample_h(H, px + out.x * t, py + out.y * t))
            if h <= z:
                return t
            t += 0.1
        return t
    ztop = float(sample_h(H, x0, y0))
    lobes = r.randint(3, 5)
    phase = [r.uniform(0, 6.28) for _ in range(3)]
    NU = 22
    rows, zs = [], []
    hint = [0.0] * (NU + 1)
    z = ztop - 0.4
    k = 0
    while ztop - z < max_drop:
        t_mid = surf_at(x0, y0, z, 0.0)
        hm = float(sample_h(H, x0 + out.x * (t_mid + 3), y0 + out.y * (t_mid + 3)))
        if (z - hm) / 3.0 < 0.55 and ztop - z > 6:           # cliff flattens: stop and pool
            break
        f = (ztop - z) / max_drop
        w = width * (0.5 + 0.7 * min(1.0, f * 1.6)) * (1 + 0.28 * noise.noise(Vector((z * 0.11, seed * 3.1, 0.5))))
        wander = 1.6 * noise.noise(Vector((z * 0.06, seed * 1.7, 2.0)))           # the fall meanders down the rock
        row = []
        for iu in range(NU + 1):
            u = -1 + 2 * iu / NU
            bx, by = x0 + perp.x * (u * w / 2 + wander), y0 + perp.y * (u * w / 2 + wander)
            t = surf_at(bx, by, z, max(0.0, hint[iu] - 1.0)); hint[iu] = t
            lob = 0.55 + 0.45 * abs(math.cos(u * math.pi * lobes * 0.5 + phase[0] + 0.15 * noise.noise(Vector((u * 3, z * 0.15, seed)))))
            env = math.sqrt(max(0.0, 1 - u * u))
            depth = (0.3 + 1.25 * env * lob) * (1 + 0.32 * noise.noise(Vector((u * 4, z * 0.3, seed + 7))) + 0.18 * noise.noise(Vector((u * 9, z * 1.1, seed + 3)))) - (0.6 if abs(u) > 0.95 else 0.0)
            p = Vector((bx, by, z)) + out * (t + depth)
            row.append(p)
        rows.append(row); zs.append(z)
        z -= 0.75; k += 1
    if len(rows) < 4:
        return None, ztop
    bm = bmesh.new()
    vv = [[bm.verts.new(p) for p in row] for row in rows]
    uvl = bm.loops.layers.uv.new("UVMap")
    for i in range(len(vv) - 1):
        for j in range(NU):
            fq = bm.faces.new((vv[i][j], vv[i + 1][j], vv[i + 1][j + 1], vv[i][j + 1]))
            for lp, (ii, jj) in zip(fq.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))):
                lp[uvl].uv = (jj / NU * width / 2.5, -zs[ii] / 2.5)
    # a frozen pool mound where it lands
    last = rows[-1]
    mid = last[NU // 2]
    cone = bmesh.ops.create_cone(bm, cap_ends=False, segments=18, radius1=width * 0.75, radius2=width * 0.25, depth=1.2)
    for v in cone["verts"]:
        v.co = Vector((v.co.x, v.co.y * 0.7, v.co.z)) 
        v.co = Matrix.Rotation(math.atan2(out.y, out.x), 3, "Z") @ v.co
        v.co += mid + out * width * 0.35 + Vector((0, 0, -0.2))
    for f_ in bm.faces:
        f_.smooth = True
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # normals must face away from the cliff
    for f_ in bm.faces:
        if f_.normal.dot(out) < -0.2:
            f_.normal_flip()
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Ice"))
    return me, ztop


def icicle_proto(name):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=7, radius1=0.0, radius2=0.22, depth=1.6)
    bmesh.ops.translate(bm, vec=Vector((0, 0, -0.8)), verts=bm.verts)
    for f_ in bm.faces:
        f_.smooth = True
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Ice"))
    return me


def build_ice(H, locked, S):
    """Frozen waterfalls down the summit cliffs, on the sides seen from the trail, away from the stair."""
    col = C.coll("00_Environment/Ice")
    st = C.layout_state()
    r = C.rng("ice")
    sx, sy = st["summit"]["c"]
    last = st["stairs"]["flights"][-1]
    entry = math.atan2(-last["dir"][1], -last["dir"][0])          # direction from the summit centre toward the stair
    ic = C.proto("MSH_ICE_Icicle", icicle_proto)
    k = 0
    for off in (-1.5, 2.25, 2.95):
        a = entry + off
        out = (math.cos(a), math.sin(a))
        rad = st["summit"]["r"] + 0.5
        x, y = sx + out[0] * rad, sy + out[1] * rad
        me, ztop = icefall_mesh(f"MSH_ICE_Fall{k}", H, (x, y), out, r.uniform(5.5, 8.0), k)
        if me is None:
            continue
        C.obj_from_mesh(f"ICE_Waterfall_{k}", me, col)
        perp = (-out[1], out[0])
        for q in range(9):
            u = r.uniform(-1, 1) * 3.0
            C.inst(f"ICE_Icicle_{k}_{q}", ic, col, (x + perp[0] * u + out[0] * 0.8, y + perp[1] * u + out[1] * 0.8, ztop - 0.2),
                   (r.uniform(-0.06, 0.06), r.uniform(-0.06, 0.06), r.uniform(0, 6)), (1, 1, r.uniform(0.5, 1.3)))
        k += 1
    C.log(AGENT, f"ice falls {k}")


# ---------------------------------------------------------------- vegetation
def pine_mesh(name, seed):
    r = C.rng(f"pine{seed}")
    bm = bmesh.new()
    C.bm_cyl(bm, 0, 0, 0, 0.22, 0.12, 2.4, seg=8, mat_index=1)
    tiers = 6
    z = 1.2
    h = 8.5 + r.uniform(-1.5, 2)
    for t in range(tiers):
        rad = 2.6 * (1 - t / tiers) + 0.4
        th = h / tiers * 1.35
        cone = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=rad, radius2=0.05, depth=th)
        for v in cone["verts"]:
            v.co.z += z + th / 2
            if v.co.z < z + 0.1:
                v.co.z -= 0.25 * (1 + noise.noise(Vector((v.co.x, v.co.y, seed))))
                v.co.x *= 1 + 0.15 * noise.noise(Vector((v.co.x * 2, v.co.y * 2, seed)))
                v.co.y *= 1 + 0.15 * noise.noise(Vector((v.co.y * 2, v.co.x * 2, seed + 3)))
        for f in bm.faces:
            if all(v in cone["verts"] for v in f.verts):
                f.material_index = 0
        z += h / tiers
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_PineNeedles", "M_AgedWood"))
    return me


def vegetation(H, locked, veg):
    col = C.coll("03_Vegetation/Pine_Trees")
    r = C.rng("veg")
    gy, gx = np.gradient(H, LY.CELL)
    slope = np.degrees(np.arctan(np.hypot(gx, gy)))
    near = dilate(locked, 4)
    protos = [C.proto(f"MSH_VEG_Pine{k}", lambda nm, k=k: pine_mesh(nm, k)) for k in range(4)]
    st = C.layout_state()
    sx, sy = st["summit"]["c"]
    pts = []
    n = H.shape[0]
    for _ in range(9000):
        i = r.randrange(3, n - 3); j = r.randrange(3, n - 3)
        z = float(H[j, i])
        if near[j, i] or slope[j, i] > 30 or z > 48:
            continue
        x, y = -LY.HALF + i * LY.CELL, -LY.HALF + j * LY.CELL
        if math.hypot(x - LY.CAMP["c"][0], y - LY.CAMP["c"][1]) < LY.CAMP["r"] + 6:
            continue
        cluster = max(0.0, math.sin(x * 0.045 + 1.3) * math.cos(y * 0.05 + 0.4) + 0.25 * math.sin(x * 0.11 - y * 0.07))
        if r.random() > 0.9 * cluster ** 1.5:                          # clusters with open snow between them
            continue
        if any((x - a) ** 2 + (y - b) ** 2 < 26 for a, b, _ in pts[-60:]):
            continue
        pts.append((x, y, z))
        if len(pts) >= 140:
            break
    for k, (x, y, z) in enumerate(pts):
        s = r.uniform(0.7, 1.35)
        yaw = r.uniform(0, 6.28)
        C.inst(f"VEG_Pine_{k:04d}", protos[k % 4], col, (x, y, z - 0.3), (r.uniform(-0.04, 0.04), r.uniform(-0.04, 0.04), yaw), s)
        veg.append({"kind": "pine", "variant": k % 4, "pos": [x, y, z - 0.3], "yaw": yaw, "scale": s})
    dcol = C.coll("03_Vegetation/Dead_Trees")
    dt = [m for m in (model("dead_tree_trunk", 0.5), model("dead_tree_trunk_02", 0.5)) if m]
    for k in range(8):
        for _ in range(200):
            i = r.randrange(10, n - 10); j = r.randrange(10, n - 10)
            if not near[j, i] and slope[j, i] < 26 and 25 < H[j, i] < 110:
                break
        x, y, z = -LY.HALF + i * LY.CELL, -LY.HALF + j * LY.CELL, float(H[j, i])
        if dt:
            me = dt[k % len(dt)]
            yaw = r.uniform(0, 6.28)
            C.inst(f"VEG_DeadTree_{k:02d}", me, dcol, (x, y, z - 0.2), (0, 0, yaw), 1.0)
            veg.append({"kind": "dead", "model": me.name.replace("MSH_EXT_", ""), "pos": [x, y, z - 0.2], "yaw": yaw, "scale": 1.0, "target_size": me.get("fn_size", 4.0)})
    C.log(AGENT, f"pines {len(pts)}")


def outer_height(X, Y, H):
    """Ground beyond the 400 m map: continues the map edge, dips into a valley, then rises into snowy ranges."""
    ax = np.maximum(np.abs(X), np.abs(Y))
    t = np.maximum(0.0, ax - (LY.HALF - 1.0))                              # metres beyond the map edge
    ex = np.clip(X, -LY.HALF + 1, LY.HALF - 1); ey = np.clip(Y, -LY.HALF + 1, LY.HALF - 1)
    edge = sample_h(H, ex, ey) - 0.35
    valley = 6.0 + 14.0 * LY.fbm(X, Y, 1 / 160.0, 3, LY.SEED + 300)
    s1 = LY.smoothstep(0.0, 150.0, t)
    base = edge * (1 - s1) + valley * s1
    n = LY.fbm(X, Y, 1 / 260.0, 5, LY.SEED + 310)
    ridge = 1.0 - np.abs(2.0 * LY.fbm(X, Y, 1 / 190.0, 4, LY.SEED + 320) - 1.0)
    R = np.hypot(X, Y)
    ang = np.arctan2(Y, X)
    amp = (150.0 + 190.0 * n) * (0.55 + 0.45 * LY.smoothstep(-0.6, 0.4, np.sin(ang)))   # lower toward the south (the valley view)
    s2 = LY.smoothstep(140.0, 520.0, t) * (1.0 - LY.smoothstep(1500.0, 2100.0, R))
    return base + s2 * amp * (0.35 + 0.65 * ridge ** 1.6)


def distant(H, veg):
    """Outer ring mesh from the map edge to 2.2 km: seamless with the terrain, so there is no edge, void or cut-out."""
    col = C.coll("00_Environment/Rocks_Cliffs")
    NT = 288
    ts = np.r_[np.linspace(0, 60, 16), np.linspace(64, 400, 40), np.linspace(415, 2200, 48)]
    th = np.linspace(0, 2 * np.pi, NT, endpoint=False)
    c, s_ = np.cos(th), np.sin(th)
    rin = (LY.HALF - 1.0) / np.maximum(np.abs(c), np.abs(s_))
    RR = rin[None, :] + ts[:, None]
    X = RR * c[None, :]; Y = RR * s_[None, :]
    Z = outer_height(X, Y, H)
    nr, nt = Z.shape
    verts = np.stack([X.ravel(), Y.ravel(), Z.ravel()], -1)
    idx = np.arange(nr * nt).reshape(nr, nt)
    # winding: outward then around (counter-clockwise seen from above) so the faces point up
    q = np.stack([idx[:-1, :].ravel(), idx[1:, :].ravel(), np.roll(idx[1:, :], -1, 1).ravel(), np.roll(idx[:-1, :], -1, 1).ravel()], -1)
    me = bpy.data.meshes.new("MSH_DIS_Outer")
    me.vertices.add(len(verts)); me.vertices.foreach_set("co", verts.astype(np.float32).ravel())
    me.loops.add(q.size); me.loops.foreach_set("vertex_index", q.astype(np.int32).ravel())
    me.polygons.add(len(q)); me.polygons.foreach_set("loop_start", (np.arange(len(q)) * 4).astype(np.int32))
    me.update(calc_edges=True)
    me.polygons.foreach_set("use_smooth", np.ones(len(q), bool))
    C.set_mats(me, M("M_Distant"))
    C.obj_from_mesh("DIS_Outer", me, col)
    # pines continue into the near ring
    r = C.rng("outer_veg")
    pcol = C.coll("03_Vegetation/Pine_Trees")
    protos = [C.proto(f"MSH_VEG_Pine{k}", lambda nm, k=k: pine_mesh(nm, k)) for k in range(4)]
    cnt = 0
    for _ in range(6000):
        if cnt >= 110:
            break
        a = r.uniform(0, 2 * math.pi); t = r.uniform(4, 320)
        ri = (LY.HALF - 1.0) / max(abs(math.cos(a)), abs(math.sin(a)))
        x, y = math.cos(a) * (ri + t), math.sin(a) * (ri + t)
        z = float(outer_height(np.array([x]), np.array([y]), H)[0])
        zx = float(outer_height(np.array([x + 2]), np.array([y]), H)[0]); zy = float(outer_height(np.array([x]), np.array([y + 2]), H)[0])
        if math.degrees(math.atan(math.hypot(zx - z, zy - z) / 2)) > 28 or z > 90:
            continue
        if r.random() > (0.45 if t < 120 else 0.2) or math.sin(a * 5.0 + 1.0) < 0.1:
            continue
        sc = r.uniform(0.8, 1.4); yaw = r.uniform(0, 6.28)
        C.inst(f"VEG_PineOuter_{cnt:04d}", protos[cnt % 4], pcol, (x, y, z - 0.3), (0, 0, yaw), sc)
        veg.append({"kind": "pine", "variant": cnt % 4, "pos": [x, y, z - 0.3], "yaw": yaw, "scale": sc})
        cnt += 1
    C.log(AGENT, f"outer ring {len(q)} quads, pines {cnt}")


def export_unity(H, MK):
    out = C.P("exports", "unity")
    os.makedirs(out, exist_ok=True)
    n = H.shape[0]
    res = 513
    src = np.linspace(0, n - 1, res)
    i0 = np.floor(src).astype(int); i1 = np.minimum(i0 + 1, n - 1); f = src - i0
    Hx = H[:, i0] * (1 - f) + H[:, i1] * f
    Hr = Hx[i0, :] * (1 - f)[:, None] + Hx[i1, :] * f[:, None]
    hmin, hmax = float(Hr.min()) - 0.5, float(Hr.max()) + 0.5
    ((Hr - hmin) / (hmax - hmin) * 65535).astype("<u2").tofile(os.path.join(out, "FN_Height.raw"))
    mres = 512
    jj = np.round(np.linspace(0, n - 1, mres)).astype(int)
    (np.clip(MK[jj][:, jj], 0, 1) * 255).astype(np.uint8).tofile(os.path.join(out, "FN_Mask.raw"))
    meta = {"resolution": res, "mask_resolution": mres, "mask_channels": 3, "half_size": LY.HALF, "min_z": hmin, "max_z": hmax,
            "format": "uint16 LE row-major; row 0 = Blender y=-half, col 0 = Blender x=-half. Mask RGB: trail, camp, paving"}
    with open(os.path.join(out, "FN_Terrain.json"), "w") as fh:
        json.dump(meta, fh, indent=2)


def build():
    C.clear_colls(OWN)
    H, masks, locked, S = compute(save=True)
    MK = np.load(C.P("cache", "terrain_mask.npy"))
    build_terrain(H, MK)
    dressing, veg = [], []
    place_cliffs(H, locked, S, dressing)
    rockfall(H, locked, S, dressing)
    dress_rocks(H, locked, S, dressing)
    build_ice(H, locked, S)
    vegetation(H, locked, veg)
    distant(H, veg)
    export_unity(H, MK)
    C.save_json("manifests/dressing.json", {"rocks": dressing, "vegetation": veg})
    C.update_task(AGENT, "built", {"rocks": len(dressing), "vegetation": len(veg), "trail_len": S["trail_len"]})
    return {"rocks": len(dressing), "veg": len(veg)}


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
    build()
    if standalone:
        C.save_blend_copy("assets/environment.blend")


if __name__ == "__main__":
    main()
