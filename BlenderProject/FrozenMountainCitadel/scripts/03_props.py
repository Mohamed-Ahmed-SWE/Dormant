"""AGENT 02 (props) - Tier 1 and the road: a compact caravan stop (one covered wagon, chains, supplies, damaged
equipment, a small fire), and along the ancient road: stone retaining walls with a low parapet wherever the ground
falls away, invisible edge blockers on exposed drops, torches at the hairpins, broken waystones as landmarks,
rubble around the two combat pull-outs. No large campsite, no fences, no banners.
Owns: 02_Props/*
"""
import bpy, bmesh, os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
import fn_layout as LY
from mathutils import Vector, Matrix, noise

AGENT = "03_props"
OWN = ["02_Props/Caravan", "02_Props/Campsite", "02_Props/Cages_Chains", "02_Props/Debris", "02_Props/Supplies", "02_Props/Banners", "02_Props/Fences_Torches"]
SOLID = []


def M(*n):
    return [C.mat(x) for x in n]


def solid(name, c, size, yaw=0.0):
    SOLID.append({"name": name, "c": [float(v) for v in c], "size": [float(v) for v in size], "yaw": float(yaw), "pitch": 0.0})


def _tube_ring(bm, center, axis_u, axis_v, a, b, tube, segs=12, tsegs=5, mat_index=0):
    """Ellipse ring (link / cuff) around center in plane (u,v)."""
    rings = []
    for i in range(segs):
        t = 2 * math.pi * i / segs
        c = center + axis_u * (math.cos(t) * a) + axis_v * (math.sin(t) * b)
        tan = (-axis_u * math.sin(t) * a + axis_v * math.cos(t) * b).normalized()
        n1 = (axis_u * math.cos(t) * b + axis_v * math.sin(t) * a).normalized()
        n2 = tan.cross(n1).normalized()
        rings.append([bm.verts.new(c + n1 * math.cos(s * 2 * math.pi / tsegs) * tube + n2 * math.sin(s * 2 * math.pi / tsegs) * tube) for s in range(tsegs)])
    for i in range(segs):
        A, B = rings[i], rings[(i + 1) % segs]
        for s in range(tsegs):
            f = bm.faces.new((A[s], A[(s + 1) % tsegs], B[(s + 1) % tsegs], B[s]))
            f.material_index = mat_index



def p_link(name):
    bm = bmesh.new()
    _tube_ring(bm, Vector((0, 0, 0)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.055, 0.032, 0.011, 10, 4)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_RustyIron"))
    return me



def p_shackle(name, open_=False):
    bm = bmesh.new()
    for sx in (-0.11, 0.11):
        _tube_ring(bm, Vector((sx, 0, 0.05)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.055, 0.055, 0.016, 12, 4)
    C.bm_box(bm, 0, 0, 0.04, 0.12, 0.03, 0.02)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_RustyIron"))
    return me



def p_wheel(name):
    bm = bmesh.new()
    R, w = 0.62, 0.11
    # wooden felloe + iron tyre as two ring prisms around local Y (axle axis)
    def ring(r0, r1, width, mi):
        segs = 28
        pts = []
        for (rr, yy) in ((r0, -width / 2), (r1, -width / 2), (r1, width / 2), (r0, width / 2)):
            pts.append([bm.verts.new((math.cos(2 * math.pi * i / segs) * rr, yy, math.sin(2 * math.pi * i / segs) * rr)) for i in range(segs)])
        for k in range(4):
            A, B = pts[k], pts[(k + 1) % 4]
            for i in range(segs):
                j = (i + 1) % segs
                f = bm.faces.new((A[i], A[j], B[j], B[i])); f.material_index = mi
    ring(R - 0.09, R - 0.015, w, 0)
    ring(R - 0.015, R, w + 0.01, 1)
    # hub (along Y)
    hub = bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=0.12, radius2=0.1, depth=0.32)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "X"), verts=hub["verts"])
    for k in range(10):
        a = 2 * math.pi * k / 10
        sp = bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(0.045, 0.05, R - 0.15), verts=sp["verts"])
        bmesh.ops.translate(bm, vec=Vector((0, 0, (R - 0.1) / 2 + 0.03)), verts=sp["verts"])
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(a, 3, "Y"), verts=sp["verts"])
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood", "M_RustyIron"))
    return me



def p_barrel(name):
    bm = bmesh.new()
    segs, rings = 16, 7
    prev = None
    h = 0.95
    allr = []
    for i in range(rings + 1):
        t = i / rings
        r = 0.27 + 0.06 * math.sin(math.pi * t)
        ring = [bm.verts.new((math.cos(2 * math.pi * k / segs) * r, math.sin(2 * math.pi * k / segs) * r, t * h)) for k in range(segs)]
        if prev:
            for k in range(segs):
                f = bm.faces.new((prev[k], prev[(k + 1) % segs], ring[(k + 1) % segs], ring[k]))
                f.material_index = 1 if i in (1, rings) else 0
        prev = ring
        allr.append(ring)
    bm.faces.new(list(reversed(allr[0])))
    bm.faces.new(allr[-1])
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood", "M_RustyIron"))
    return me



def p_soft(name, kind):
    bm = bmesh.new()
    if kind == "sack":
        bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=0.3)
        for v in bm.verts:
            v.co.z = max(v.co.z, -0.2) * 1.2 + 0.24
            v.co *= 1 + 0.1 * noise.noise(v.co * 6)
        mat = "M_Canvas"
    elif kind == "skin":
        bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=7, radius=0.18)
        for v in bm.verts:
            v.co.x *= 1.6
            v.co.z = max(v.co.z, -0.1) * 0.8 + 0.08
        mat = "M_Canvas"
    elif kind == "bedroll":
        bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.14, radius2=0.14, depth=0.8)
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector((0, 0, 0.13)), verts=bm.verts)
        mat = "M_Canvas"
    elif kind == "blanket":
        g = bmesh.ops.create_grid(bm, x_segments=10, y_segments=7, size=1.0)
        for v in bm.verts:
            v.co = Vector((v.co.x * 0.9, v.co.y * 0.6, 0.03 + max(0, 0.08 * noise.noise(v.co * 3 + Vector((1, 2, 3))))))
        mat = "M_Canvas"
    elif kind == "cloak":  # torn cloak heap
        bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=0.5)
        for v in bm.verts:
            v.co.z = max(v.co.z, 0) * 0.35
            v.co *= 1 + 0.35 * noise.noise(v.co * 3.5)
        mat = "M_Canvas"
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M(mat))
    for p in me.polygons:
        p.use_smooth = True
    return me



def p_log(name):
    bm = bmesh.new()
    C.bm_cyl(bm, 0, 0, -0.45, 0.07, 0.065, 0.9, seg=8)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector((0, 0, 0.07)), verts=bm.verts)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood"))
    return me



def p_embers(name, r=0.45):
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, radius=r, segments=14)
    for v in bm.verts:
        v.co.z = 0.03 + 0.04 * noise.noise(v.co * 8)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Ember"))
    return me



def p_plank(name, L=1.4):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, L, 0.2, 0.06)
    for v in bm.verts:
        if v.co.x > L / 2 - 0.01:
            v.co.x += 0.25 * noise.noise(v.co * 30)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood"))
    return me



def p_stain(name, seed):
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, radius=1.0, segments=16)
    for v in bm.verts:
        if v.co.length > 0.01:
            v.co *= 0.55 + 0.6 * abs(noise.noise(v.co * 2 + Vector((seed, 0, 0))))
        v.co.z = 0.015
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Stain"))
    return me




# ---------------------------------------------------------------- new prototypes
def p_covered_wagon(name):
    bm = bmesh.new()
    Lb, Wb, zb = 4.0, 1.9, 0.95
    for y in (-0.62, 0.62):
        C.bm_box(bm, 0.1, y, zb - 0.24, 4.5, 0.18, 0.22, 0)
    for x in (-1.4, 1.4):
        C.bm_box(bm, x, 0, 0.56, 0.16, 2.1, 0.16, 0)
    for i in range(8):
        C.bm_box(bm, 0, -Wb / 2 + Wb * (i + 0.5) / 8, zb - 0.02, Lb, Wb / 8 - 0.015, 0.06, 0)
    for side in (-1, 1):
        for k in range(2):
            C.bm_box(bm, 0, side * (Wb / 2 - 0.03), zb + 0.04 + k * 0.22, Lb, 0.05, 0.2, 0)
    C.bm_box(bm, Lb / 2 + 1.4, 0, 0.62, 2.8, 0.12, 0.12, 0)
    # canvas cover on hoops
    segs, rings = 12, 9
    R = Wb / 2 + 0.05
    vv = []
    for k in range(rings):
        x = -Lb / 2 + 0.1 + (Lb - 0.2) * k / (rings - 1)
        row = []
        for s in range(segs + 1):
            a = math.pi * s / segs
            sag = 0.0 if k in (0, rings - 1) or k % 2 == 0 else -0.05
            row.append(bm.verts.new((x, math.cos(a) * (R + sag), zb + 0.45 + math.sin(a) * (R * 0.95 + sag))))
        vv.append(row)
    for k in range(rings - 1):
        for s in range(segs):
            f = bm.faces.new((vv[k][s], vv[k][s + 1], vv[k + 1][s + 1], vv[k + 1][s])); f.material_index = 1
    for k in range(0, rings, 2):
        for s in range(segs):
            a0, a1 = math.pi * s / segs, math.pi * (s + 1) / segs
            pass
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood", "M_Canvas"))
    return me


def p_tent(name):
    bm = bmesh.new()
    L, W, H = 3.6, 3.0, 2.3
    ridge = [bm.verts.new((x, 0, H)) for x in (-L / 2, L / 2)]
    for side in (-1, 1):
        base = [bm.verts.new((x, side * W / 2, 0.05)) for x in (-L / 2 - 0.15, L / 2 + 0.15)]
        f = bm.faces.new((base[0], base[1], ridge[1], ridge[0]) if side > 0 else (ridge[0], ridge[1], base[1], base[0]))
        f.material_index = 1
        inner = [bm.verts.new(v.co + Vector((0, 0, 0))) for v in (base[0], base[1], ridge[1], ridge[0])]
        f2 = bm.faces.new(list(reversed(inner)) if side > 0 else inner)
        f2.material_index = 1
    for x in (-L / 2, L / 2):
        C.bm_box(bm, x, 0, 0, 0.08, 0.08, H + 0.15, 0)
    C.bm_box(bm, 0, 0, H - 0.02, L + 0.3, 0.07, 0.07, 0)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood", "M_Canvas"))
    for p in me.polygons:
        pass
    return me


def p_cage(name):
    bm = bmesh.new()
    S, H = 2.2, 2.4
    for (x, y) in ((-S / 2, -S / 2), (S / 2, -S / 2), (S / 2, S / 2), (-S / 2, S / 2)):
        C.bm_box(bm, x, y, 0, 0.16, 0.16, H, 0)
    for z in (0.0, H - 0.14):
        for (cx, cy, sx, sy) in ((0, -S / 2, S, 0.14), (0, S / 2, S, 0.14), (-S / 2, 0, 0.14, S), (S / 2, 0, 0.14, S)):
            C.bm_box(bm, cx, cy, z, sx, sy, 0.14, 0)
    for k in range(1, 10):
        t = -S / 2 + S * k / 10
        for (x, y) in ((t, -S / 2), (t, S / 2), (-S / 2, t), (S / 2, t)):
            C.bm_box(bm, x, y, 0.1, 0.05, 0.05, H - 0.2, 1)
    for z in (0.8, 1.6):
        for (cx, cy, sx, sy) in ((0, -S / 2, S, 0.06), (0, S / 2, S, 0.06), (-S / 2, 0, 0.06, S), (S / 2, 0, 0.06, S)):
            C.bm_box(bm, cx, cy, z, sx + 0.02, sy + 0.02, 0.06, 1)
    C.bm_box(bm, 0, 0, H - 0.1, S, S, 0.08, 0)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood", "M_RustyIron"))
    return me


def p_banner(name, h=4.2):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 0.12, 0.12, h + 0.4, 0)
    C.bm_box(bm, 0.0, 0.45, h, 0.08, 1.1, 0.08, 0)
    nx, nz = 6, 10
    grid = []
    for iz in range(nz + 1):
        row = []
        for ix in range(nx + 1):
            u, v = ix / nx, iz / nz
            x = 0.06 + 0.12 * math.sin(v * 4 + u * 2)
            y = 0.05 + u * 0.95
            z = h - 0.05 - v * 2.4
            if iz == nz and ix % 2:
                z += 0.35  # torn tails
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for iz in range(nz):
        for ix in range(nx):
            f = bm.faces.new((grid[iz][ix], grid[iz][ix + 1], grid[iz + 1][ix + 1], grid[iz + 1][ix])); f.material_index = 1
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood", "M_TornFabric"))
    return me


def p_fence(name, L=3.0):
    bm = bmesh.new()
    for x in (-L / 2, L / 2):
        C.bm_box(bm, x, 0, -0.4, 0.14, 0.14, 1.6, 0)
    for z in (0.45, 0.95):
        C.bm_box(bm, 0, 0, z, L + 0.1, 0.07, 0.1, 0)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood"))
    return me


def p_palisade(name, L=2.0):
    bm = bmesh.new()
    n = 6
    for k in range(n):
        x = -L / 2 + L * (k + 0.5) / n
        h = 1.9 + 0.25 * math.sin(k * 2.3)
        C.bm_box(bm, x, 0, -0.5, 0.26, 0.26, h + 0.5, 0)
        cone = bmesh.ops.create_cone(bm, cap_ends=True, segments=5, radius1=0.16, radius2=0.0, depth=0.45)
        bmesh.ops.translate(bm, vec=Vector((x, 0, h + 0.2)), verts=cone["verts"])
    C.bm_box(bm, 0, 0.16, 0.6, L, 0.08, 0.14, 0)
    C.bm_box(bm, 0, 0.16, 1.4, L, 0.08, 0.14, 0)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood"))
    return me


def p_torch(name):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, -0.5, 0.14, 0.14, 2.7, 0)
    C.bm_cyl(bm, 0, 0, 2.15, 0.09, 0.16, 0.25, seg=8, mat_index=1)
    C.bm_cyl(bm, 0, 0, 2.38, 0.13, 0.12, 0.05, seg=8, mat_index=2)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood", "M_RustyIron", "M_Ember"))
    return me


def ground(x, y):
    return C.ground(x, y)


def put(name, me, col, x, y, dz=0.0, yaw=0.0, s=1.0, rot=None):
    return C.inst(name, me, col, (x, y, ground(x, y) + dz), rot if rot else (0, 0, yaw), s)


def model(mid, snow=0.45):
    m = C.import_model(mid)
    if not m:
        C.add_blocker(AGENT, f"{mid} missing")
        return None
    me = m[0]
    if len(me.materials) == 0:
        me.materials.append(C.load_module("05_materials").model_material(mid, snow))
    return me


# ---------------------------------------------------------------- camp
def build_camp(st):
    """A caravan that stopped for the night on the valley floor: one covered wagon, the slaves' chain, a few supplies,
    a small fire - grouped within ~10 m, the road gate in front of the wagon."""
    cx, cy = st["camp"]["c"]
    car = C.coll("02_Props/Caravan"); camp = C.coll("02_Props/Campsite"); cages = C.coll("02_Props/Cages_Chains")
    sup = C.coll("02_Props/Supplies"); deb = C.coll("02_Props/Debris")
    r = C.rng("camp")
    gate = st["trail"][0]
    gate_ang = math.atan2(gate[1] - cy, gate[0] - cx)
    side = gate_ang + math.pi / 2
    # the wagon stands to one side of the way up, nose towards the road
    wx, wy, wyaw = cx + math.cos(side) * 6.5, cy + math.sin(side) * 6.5, gate_ang + 0.35
    wagon = C.proto("MSH_PRP_CoveredWagon", p_covered_wagon)
    wheel = C.proto("MSH_PRP_Wheel", p_wheel)
    put("PRP_Wagon_0", wagon, car, wx, wy, 0.0, wyaw)
    for j, (dx, dy) in enumerate(((-1.4, -1.0), (-1.4, 1.0), (1.4, -1.0))):
        x = wx + dx * math.cos(wyaw) - dy * math.sin(wyaw); y = wy + dx * math.sin(wyaw) + dy * math.cos(wyaw)
        put(f"PRP_WagonWheel_0{j}", wheel, car, x, y, 0.62, wyaw)
    # the fourth wheel broke: the corner sits on a crate, the wheel lies in the snow
    put("PRP_BrokenWheel", wheel, deb, wx + 2.6 * math.cos(wyaw + 0.9), wy + 2.6 * math.sin(wyaw + 0.9), 0.12, rot=(math.pi / 2 - 0.12, 0, wyaw + 0.6))
    solid("SOL_Wagon_0", (wx + 0.7 * math.cos(wyaw), wy + 0.7 * math.sin(wyaw), ground(wx, wy) + 1.4), (5.0, 2.2, 2.8), wyaw)
    # the slaves' chain: from the wagon's tail along the ground, ending in open shackles
    link = C.proto("MSH_PRP_Link", p_link)
    shack = C.proto("MSH_PRP_Shackle", p_shackle)
    x0, y0 = wx - 2.6 * math.cos(wyaw), wy - 2.6 * math.sin(wyaw)
    x1, y1 = x0 + math.cos(wyaw + 2.4) * 6.5, y0 + math.sin(wyaw + 2.4) * 6.5
    k = 0
    steps = int(math.hypot(x1 - x0, y1 - y0) / 0.085)
    yaw = math.atan2(y1 - y0, x1 - x0)
    for s_ in range(steps):
        t = s_ / steps
        x = x0 + (x1 - x0) * t + 0.35 * math.sin(t * 8); y = y0 + (y1 - y0) * t
        C.inst(f"PRP_ChainLink_{k:04d}", link, cages, (x, y, ground(x, y) + 0.03), (math.pi / 2 if k % 2 else 0, 0, yaw))
        k += 1
    for j in range(3):
        t = 0.35 + 0.3 * j
        put(f"PRP_Shackle_{j}", shack if j != 1 else C.proto("MSH_PRP_ShackleOpen", lambda n: p_shackle(n, True)), cages,
            x0 + (x1 - x0) * t + 0.5, y0 + (y1 - y0) * t, 0.0, r.uniform(0, 6))
    # supplies against the wagon
    crates = [m for m in (model("wooden_crate_01"), model("wooden_crate_02")) if m]
    barrel = C.proto("MSH_PRP_Barrel", p_barrel)
    sack = C.proto("MSH_PRP_Sack", lambda n: p_soft(n, "sack"))
    px, py = wx + math.cos(wyaw - 1.57) * 2.6, wy + math.sin(wyaw - 1.57) * 2.6
    if crates:
        put("PRP_Crate_0", crates[0], sup, px, py, 0.0, wyaw)
        put("PRP_Crate_1", crates[-1], sup, px + 0.2, py + 0.1, 0.62, wyaw + 0.3)
        put("PRP_Crate_Overturned", crates[0], deb, px + 2.4 * math.cos(wyaw), py + 2.4 * math.sin(wyaw), 0.0, rot=(math.pi / 2, 0, wyaw + 0.7))
    put("PRP_Barrel_0", barrel, sup, px - 1.3 * math.cos(wyaw), py - 1.3 * math.sin(wyaw), 0.0, 0.4)
    put("PRP_Barrel_1", barrel, sup, px - 1.0 * math.cos(wyaw) + 0.8, py - 1.0 * math.sin(wyaw) - 0.6, 0.0, rot=(math.pi / 2, 0, 1.1))
    for j in range(3):
        put(f"PRP_Sack_{j}", sack, sup, px + r.uniform(-1.2, 1.2), py + r.uniform(-1.0, 1.0) - 1.2, 0.0, r.uniform(0, 6))
    solid("SOL_Supplies_0", (px, py, ground(px, py) + 0.55), (3.6, 2.4, 1.1), wyaw)
    # a small fire on the open side, a couple of logs to sit on
    fire = model("stone_fire_pit", 0.2)
    fx, fy = cx - math.cos(side) * 3.5 - math.cos(gate_ang) * 2.0, cy - math.sin(side) * 3.5 - math.sin(gate_ang) * 2.0
    if fire:
        put("PRP_FireRing", fire, camp, fx, fy, 0.0, 0.0, 1.0)
    logm = C.proto("MSH_PRP_Log", p_log)
    for j in range(3):
        put(f"PRP_FireLog_{j}", logm, camp, fx, fy, 0.08, rot=(0.3, 0, j * 2.1))
    put("PRP_FireEmbers", C.proto("MSH_PRP_Embers", lambda n: p_embers(n, 0.38)), camp, fx, fy, 0.0)
    C.empty("FIRE_CampFire", camp, (fx, fy, ground(fx, fy) + 0.4), "SPHERE", 0.4, props={"fn_fire": "campfire"})
    bench = C.proto("MSH_PRP_Bench", lambda n: _bench(n))
    for j, a in enumerate((0.6, 2.9)):
        put(f"PRP_LogBench_{j}", bench, camp, fx + math.cos(a) * 2.4, fy + math.sin(a) * 2.4, 0.0, a + math.pi / 2)
    # damaged equipment: a snapped plank pile and a stain where something was dragged
    plank = C.proto("MSH_PRP_Plank", p_plank)
    for j in range(4):
        put(f"PRP_Plank_{j}", plank, deb, wx + r.uniform(-4, 4), wy + r.uniform(-4, 4), 0.03, r.uniform(0, 6))
    st_me = C.proto("MSH_PRP_Stain0", lambda n: p_stain(n, 0))
    put("PRP_Stain_0", st_me, deb, x1 + 0.6, y1, 0.0, r.uniform(0, 6), 0.8)
    torch = C.proto("MSH_PRP_Torch", p_torch)
    gx, gy = cx + math.cos(gate_ang) * (st["camp"]["r"] - 0.8), cy + math.sin(gate_ang) * (st["camp"]["r"] - 0.8)
    tx, ty = gx + math.cos(side) * 3.4, gy + math.sin(side) * 3.4
    put("PRP_GateTorch_0", torch, C.coll("02_Props/Fences_Torches"), tx, ty, 0.0)
    C.empty("TORCH_Gate_0", C.coll("02_Props/Fences_Torches"), (tx, ty, ground(tx, ty) + 2.45), "SPHERE", 0.2, props={"fn_torch": "post"})


def _bench(name):
    bm = bmesh.new()
    C.bm_cyl(bm, 0, 0, -1.0, 0.18, 0.18, 2.0, seg=8)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector((0, 0, 0.2)), verts=bm.verts)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_AgedWood"))
    return me


# ---------------------------------------------------------------- the road: retaining walls, edges, torches, waystones
def p_waystone(name, h=3.2, broken=False):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, -0.6, 0.9, 0.6, h + 0.6)
    for v in bm.verts:
        if v.co.z > 0.2:
            f = 1 - 0.18 * v.co.z / h
            v.co.x *= f; v.co.y *= f
    if broken:
        res = bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), dist=1e-4,
                                     plane_co=(0, 0, h * 0.62), plane_no=Vector((0.35, 0.2, 1)).normalized(), clear_outer=True)
        bmesh.ops.holes_fill(bm, edges=[e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)], sides=0)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.04, segments=1, affect="EDGES")
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_CarvedStone"))
    return me


def _wall_strip(name, pts, col):
    """Retaining wall along points [(x, y, z_top, z_bottom, ox, oy)] (o = outward unit): 0.6 m thick, parapet coping."""
    if len(pts) < 2:
        return 0
    bm = bmesh.new()
    rows = []
    for (x, y, zt, zb, ox, oy) in pts:
        i = Vector((x, y, 0)); o = Vector((ox, oy, 0))
        a = i; b = i + o * 0.6
        rows.append([bm.verts.new((a.x, a.y, zb)), bm.verts.new((b.x, b.y, zb)), bm.verts.new((b.x, b.y, zt)), bm.verts.new((a.x, a.y, zt))])
    for k in range(len(rows) - 1):
        A, B = rows[k], rows[k + 1]
        for q in range(4):
            bm.faces.new((A[q], A[(q + 1) % 4], B[(q + 1) % 4], B[q])).material_index = 0
    bm.faces.new(rows[0][::-1]).material_index = 0
    bm.faces.new(rows[-1]).material_index = 0
    # coping on top
    cop = []
    for (x, y, zt, zb, ox, oy) in pts:
        i = Vector((x, y, 0)); o = Vector((ox, oy, 0))
        a = i - o * 0.07; b = i + o * 0.67
        cop.append([bm.verts.new((a.x, a.y, zt)), bm.verts.new((b.x, b.y, zt)), bm.verts.new((b.x, b.y, zt + 0.12)), bm.verts.new((a.x, a.y, zt + 0.12))])
    for k in range(len(cop) - 1):
        A, B = cop[k], cop[k + 1]
        for q in range(4):
            bm.faces.new((A[q], A[(q + 1) % 4], B[(q + 1) % 4], B[q])).material_index = 1
    bm.faces.new(cop[0][::-1]).material_index = 1
    bm.faces.new(cop[-1]).material_index = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = C.mesh_from_bm(bm, f"MSH_{name}")
    C.set_mats(me, M("M_RoughStone", "M_CarvedStone"))
    C.obj_from_mesh(name, me, col)
    return len(pts)


def build_trail_dressing(st):
    col = C.coll("02_Props/Fences_Torches")
    deb = C.coll("02_Props/Debris")
    walls = C.coll("01_Architecture/Walls_Balustrades") if False else C.coll("02_Props/Debris")
    r = C.rng("traildress")
    tr = st["trail"]
    W = st["trail_w"]
    torch = C.proto("MSH_PRP_Torch", p_torch)
    pull = st["pullouts"]; PR = st["pullout_r"]
    o = st["outpost"]; cmp_ = st["camp"]
    def inside_disc(x, y, pad):
        if math.hypot(x - o["c"][0], y - o["c"][1]) < o["r"] + pad or math.hypot(x - cmp_["c"][0], y - cmp_["c"][1]) < cmp_["r"] + pad:
            return True
        return any(math.hypot(x - p[0], y - p[1]) < PR + pad for p in pull)
    # 1) retaining walls + parapet where the road is built out over falling ground; blockers on exposed drops
    runs, cur = [], []
    nblock = 0
    edge = W / 2 + 0.15
    for i in range(2, len(tr) - 2):
        a, b = tr[i - 2], tr[i + 2]
        t = Vector((b[0] - a[0], b[1] - a[1], 0)).normalized()
        nrm = Vector((-t.y, t.x, 0))
        p = Vector((tr[i][0], tr[i][1], 0)); z = tr[i][2]
        zl = ground(*(p + nrm * (W / 2 + 2.0)).xy); zr = ground(*(p - nrm * (W / 2 + 2.0)).xy)
        out = nrm if zl < zr else -nrm
        zo = min(zl, zr)
        zo6 = ground(*(p + out * (W / 2 + 6.0)).xy)
        if inside_disc(p.x, p.y, 1.0):
            if cur: runs.append(cur); cur = []
            continue
        q = p + out * edge
        if z - zo > 1.0:
            if cur and math.hypot(q.x - cur[-1][0], q.y - cur[-1][1]) > 1.8:      # the wall switched sides (a bend): new run
                runs.append(cur); cur = []
            cur.append((q.x, q.y, z + 0.55, min(zo, z) - 1.2, out.x, out.y))
        else:
            if cur: runs.append(cur); cur = []
            if z - zo6 > 4.0 and i % 3 == 0:                      # exposed edge: no wall, an invisible blocker
                qb = p + out * (W / 2 + 0.9)
                solid(f"SOL_RoadEdge_{nblock:04d}", (qb.x, qb.y, z + 1.0), (3.2, 0.4, 2.6), math.atan2(t.y, t.x))
                nblock += 1
    if cur: runs.append(cur)
    # pull-outs: walls round their falling side
    for j, (px, py, pz) in enumerate(pull):
        cur = []
        for k in range(int(2 * math.pi * (PR + 0.3))):
            a = k / (PR + 0.3)
            x, y = px + math.cos(a) * (PR + 0.3), py + math.sin(a) * (PR + 0.3)
            if any(math.hypot(x - tq[0], y - tq[1]) < W / 2 + 1.0 for tq in tr[::2]):
                if cur: runs.append(cur); cur = []
                continue
            zo = ground(px + math.cos(a) * (PR + 2.5), py + math.sin(a) * (PR + 2.5))
            if pz - zo > 1.0:
                cur.append((x, y, pz + 0.55, min(zo, pz) - 1.2, math.cos(a), math.sin(a)))
            else:
                if cur: runs.append(cur); cur = []
        if cur: runs.append(cur)
    nw = 0; nseg = 0
    for run in runs:
        # thin to every 1 m, leave a broken gap now and then (the blocker stays)
        pieces, piece = [], []
        for k, pt in enumerate(run):
            if r.random() < 0.012 and len(piece) > 6:
                pieces.append(piece); piece = []
                continue
            piece.append(pt)
        pieces.append(piece)
        for piece in pieces:
            nseg += _wall_strip(f"PRP_RetainingWall_{nw:03d}", piece, walls)
            nw += 1
        for k in range(0, len(run) - 1, 2):
            x0, y0, zt, zb, ox, oy = run[k]; x1, y1 = run[min(len(run) - 1, k + 2)][:2]
            L = max(0.8, math.hypot(x1 - x0, y1 - y0))
            cxw, cyw = (x0 + x1) / 2 + ox * 0.35, (y0 + y1) / 2 + oy * 0.35     # centred on the wall, outside the road edge
            solid(f"SOL_RetainingWall_{nseg:04d}_{k}", (cxw, cyw, zt + 0.3), (L + 0.15, 0.6, 2.4), math.atan2(y1 - y0, x1 - x0))
    # 2) torches at the hairpins and every ~45 m, on the inner (uphill) side
    nt = 0; last = -99
    for i in range(8, len(tr) - 8):
        pa, pb = tr[i - 7], tr[i + 7]
        t1 = Vector((tr[i][0] - pa[0], tr[i][1] - pa[1], 0)).normalized(); t2 = Vector((pb[0] - tr[i][0], pb[1] - tr[i][1], 0)).normalized()
        hair = t1.dot(t2) < math.cos(math.radians(45))
        if (hair and i - last > 14) or i - last >= 45:
            t = (t1 + t2).normalized() if (t1 + t2).length > 1e-3 else t1
            nrm = Vector((-t.y, t.x, 0))
            p = Vector((tr[i][0], tr[i][1], 0))
            zl = ground(*(p + nrm * (W / 2 + 2.0)).xy); zr = ground(*(p - nrm * (W / 2 + 2.0)).xy)
            inn = nrm if zl > zr else -nrm
            qt = p + inn * (W / 2 + 0.7)
            if inside_disc(qt.x, qt.y, 0.5):
                continue
            put(f"PRP_TrailTorch_{nt:03d}", torch, col, qt.x, qt.y, 0.0)
            C.empty(f"TORCH_Trail_{nt:03d}", col, (qt.x, qt.y, ground(qt.x, qt.y) + 2.45), "SPHERE", 0.2, props={"fn_torch": "post"})
            last = i; nt += 1
    # 3) waystones: landmarks at the road's start, each pull-out, and the last bend below the terrace
    ws = C.proto("MSH_PRP_Waystone", lambda n: p_waystone(n))
    wsb = C.proto("MSH_PRP_WaystoneBroken", lambda n: p_waystone(n, broken=True))
    spots = [tr[3]] + [(p[0], p[1], p[2]) for p in pull] + [tr[-25]]
    for j, sp in enumerate(spots):
        k = min(range(len(tr)), key=lambda q: (tr[q][0] - sp[0]) ** 2 + (tr[q][1] - sp[1]) ** 2)
        a, b = tr[max(0, k - 2)], tr[min(len(tr) - 1, k + 2)]
        t = Vector((b[0] - a[0], b[1] - a[1], 0)).normalized(); nrm = Vector((-t.y, t.x, 0))
        p = Vector((sp[0], sp[1], 0))
        off = (PR - 1.2) if 0 < j <= len(pull) else (W / 2 + 1.1)
        zl = ground(*(p + nrm * off).xy); zr = ground(*(p - nrm * off).xy)
        inn = nrm if zl > zr else -nrm
        q = p + inn * off
        put(f"PRP_Waystone_{j}", wsb if j % 2 else ws, deb, q.x, q.y, 0.0, math.atan2(t.y, t.x) + r.uniform(-0.2, 0.2))
        solid(f"SOL_Waystone_{j}", (q.x, q.y, ground(q.x, q.y) + 1.4), (1.0, 0.8, 2.8), math.atan2(t.y, t.x))
    C.log(AGENT, f"retaining walls {nw} pieces ({nseg} m), edge blockers {nblock}, torches {nt}, waystones {len(spots)}")


def build():
    C.clear_colls(OWN)
    SOLID.clear()
    st = C.layout_state()
    C.height_grid()
    build_camp(st)
    build_trail_dressing(st)
    C.save_json("manifests/props_solids.json", {"solid": SOLID})
    n = sum(len(bpy.data.collections[p.split("/")[-1]].all_objects) for p in OWN)
    C.update_task(AGENT, "built", {"objects": n})
    C.log(AGENT, f"props built {n}")
    return n


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
    build()
    if standalone:
        C.save_blend_copy("assets/props.blend")


if __name__ == "__main__":
    main()
