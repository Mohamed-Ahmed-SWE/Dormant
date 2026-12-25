"""AGENT 03 - Caravan and environmental props.

A travelling slave caravan resting on the stone platform of the old road (ch.3, 7-8):
one heavy wagon, a chained line of shackles, water barrels and skins, supplies,
soldiers' spears / shields / helmets / bedrolls, and a small bonfire.
Two interchangeable states:
  03_Caravan_Pre_Attack   - the resting caravan
  04_Caravan_Post_Attack  - after the Mountain King: wagon gone over the edge (ch.7),
                            crater where it landed between caravan and wall, fallen rocks and
                            ice shards (ch.4), broken chains, scattered equipment, damaged edge.
No permanent camp, no cages, no animals or bodies (implied by torn cloaks and equipment).
13_Environmental_Props: the alcove fire (ch.10) and the dark hidden cave (ch.12, no fire).

Standalone: blender -b -P scripts/03_caravan.py -> assets/caravan.blend + assets/props.blend
"""
import bpy, bmesh, os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
from mathutils import Vector, Matrix, noise

AGENT = "03_caravan"
OWN = ["03_Caravan_Pre_Attack", "04_Caravan_Post_Attack", "13_Environmental_Props"]


def M(*n):
    return [C.mat(x) for x in n]


# ------------------------------------------------------------ prototypes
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
    C.set_mats(me, M("M_Iron_Rusted"))
    return me


def p_shackle(name, open_=False):
    bm = bmesh.new()
    for sx in (-0.11, 0.11):
        _tube_ring(bm, Vector((sx, 0, 0.05)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.055, 0.055, 0.016, 12, 4)
    C.bm_box(bm, 0, 0, 0.04, 0.12, 0.03, 0.02)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Iron_Rusted"))
    return me


def p_collar(name):
    bm = bmesh.new()
    _tube_ring(bm, Vector((0, 0, 0.03)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.09, 0.09, 0.02, 14, 4)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Iron_Rusted"))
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
    C.set_mats(me, M("M_Wood_Aged", "M_Iron_Rusted"))
    return me


def p_wagon_body(name):
    """Heavy open wagon, origin on the ground under the bed centre, long axis X."""
    bm = bmesh.new()
    r = C.rng("wagon")
    Lb, Wb, zb = 4.2, 1.9, 0.95
    for y in (-0.62, 0.62):
        C.bm_box(bm, 0.1, y, zb - 0.24, 4.7, 0.18, 0.22, 0)          # chassis beams
    for x in (-1.45, 1.45):
        C.bm_box(bm, x, 0, 0.56, 0.16, 2.05, 0.16, 0)                 # axles
    n = 9
    for i in range(n):                                                # bed planks
        y = -Wb / 2 + Wb * (i + 0.5) / n
        C.bm_box(bm, 0, y, zb - 0.02, Lb - r.uniform(0, 0.08), Wb / n - 0.015, 0.06, 0)
    for side in (-1, 1):                                              # side boards
        for k in range(3):
            C.bm_box(bm, 0, side * (Wb / 2 - 0.03), zb + 0.04 + k * 0.2, Lb, 0.05, 0.18, 0)
        for x in (-1.9, -1.0, 0.0, 1.0, 1.9):                         # stakes + iron caps
            C.bm_box(bm, x, side * (Wb / 2 + 0.02), zb - 0.25, 0.09, 0.09, 0.95, 0)
            C.bm_box(bm, x, side * (Wb / 2 + 0.02), zb + 0.66, 0.11, 0.11, 0.06, 1)
        C.bm_box(bm, 0, side * (Wb / 2 + 0.03), zb + 0.3, Lb + 0.02, 0.06, 0.05, 1)  # iron strap
    for x in (-Lb / 2 + 0.03, Lb / 2 - 0.03):                         # end boards
        for k in range(3):
            C.bm_box(bm, x, 0, zb + 0.04 + k * 0.2, 0.05, Wb, 0.18, 0)
    # draw pole + yoke bar
    C.bm_box(bm, Lb / 2 + 1.5, 0, 0.62, 3.0, 0.12, 0.12, 0)
    C.bm_box(bm, Lb / 2 + 2.9, 0, 0.6, 0.12, 1.7, 0.14, 0)
    # load: tarp over crates (cloth with sag)
    tarp = bmesh.ops.create_grid(bm, x_segments=12, y_segments=8, size=1.0)
    for v in tarp["verts"]:
        x, y = v.co.x, v.co.y
        h = 0.75 * (1 - abs(y) ** 3) * (1 - abs(x) ** 6) + 0.05 * noise.noise(Vector((x * 4, y * 4, 0)))
        v.co = Vector((x * 1.65, y * 0.95, zb + 0.05 + max(0.0, h)))
    for f in bm.faces:
        if any(v in tarp["verts"] for v in f.verts):
            f.material_index = 2
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Wood_Aged", "M_Iron_Rusted", "M_Cloth_Coarse"))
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
    C.set_mats(me, M("M_Wood_Aged", "M_Iron_Rusted"))
    return me


def p_stave(name):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 0.1, 0.02, 0.9)
    for v in bm.verts:
        v.co.y += 0.05 * math.sin(math.pi * v.co.z / 0.9)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Wood_Aged"))
    return me


def p_spear(name, length=2.4, head=True):
    bm = bmesh.new()
    C.bm_cyl(bm, 0, 0, 0, 0.022, 0.02, length, seg=8)
    if head:
        cone = bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.035, radius2=0.0, depth=0.28)
        bmesh.ops.translate(bm, vec=Vector((0, 0, length + 0.14)), verts=cone["verts"])
        for f in bm.faces:
            if all(v in cone["verts"] for v in f.verts):
                f.material_index = 1
    else:
        # splintered end
        for v in bm.verts:
            if v.co.z > length - 0.01:
                v.co.z += 0.08 * noise.noise(v.co * 40)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Wood_Aged", "M_Iron_Rusted"))
    return me


def p_shield(name, dent=0.0):
    bm = bmesh.new()
    segs = 20
    C.bm_cyl(bm, 0, 0, 0, 0.42, 0.42, 0.035, seg=segs, mat_index=0)
    C.bm_cyl(bm, 0, 0, 0.035, 0.1, 0.07, 0.06, seg=10, mat_index=1)
    vb, vt = C.bm_cyl(bm, 0, 0, -0.005, 0.44, 0.44, 0.045, seg=segs, mat_index=1, cap=False)
    if dent:
        for v in bm.verts:
            d = (v.co.xy - Vector((0.2, 0.1))).length
            v.co.z -= dent * max(0, 1 - d / 0.25)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Wood_Aged", "M_Iron_Rusted"))
    return me


def p_helmet(name):
    bm = bmesh.new()
    s = bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=8, radius=0.13)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.01], context="VERTS")
    for v in bm.verts:
        v.co.z *= 1.15
    C.bm_box(bm, 0.12, 0, -0.08, 0.02, 0.03, 0.11)  # nasal
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Iron_Rusted"))
    for p in me.polygons:
        p.use_smooth = True
    return me


def p_soft(name, kind):
    bm = bmesh.new()
    if kind == "sack":
        bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=0.3)
        for v in bm.verts:
            v.co.z = max(v.co.z, -0.2) * 1.2 + 0.24
            v.co *= 1 + 0.1 * noise.noise(v.co * 6)
        mat = "M_Cloth_Coarse"
    elif kind == "skin":
        bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=7, radius=0.18)
        for v in bm.verts:
            v.co.x *= 1.6
            v.co.z = max(v.co.z, -0.1) * 0.8 + 0.08
        mat = "M_Leather"
    elif kind == "bedroll":
        bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.14, radius2=0.14, depth=0.8)
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector((0, 0, 0.13)), verts=bm.verts)
        mat = "M_Cloth_Coarse"
    elif kind == "blanket":
        g = bmesh.ops.create_grid(bm, x_segments=10, y_segments=7, size=1.0)
        for v in bm.verts:
            v.co = Vector((v.co.x * 0.9, v.co.y * 0.6, 0.03 + max(0, 0.08 * noise.noise(v.co * 3 + Vector((1, 2, 3))))))
        mat = "M_Cloth_Coarse"
    elif kind == "cloak":  # torn cloak heap
        bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=0.5)
        for v in bm.verts:
            v.co.z = max(v.co.z, 0) * 0.35
            v.co *= 1 + 0.35 * noise.noise(v.co * 3.5)
        mat = "M_Cloth_Coarse"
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
    C.set_mats(me, M("M_Wood_Aged"))
    return me


def p_embers(name, r=0.45):
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, radius=r, segments=14)
    for v in bm.verts:
        v.co.z = 0.03 + 0.04 * noise.noise(v.co * 8)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Ember"))
    return me


def p_shard(name):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=5, radius1=0.35, radius2=0.0, depth=2.2)
    for v in bm.verts:
        v.co.x *= 0.7
        v.co += Vector((noise.noise(v.co * 3), noise.noise(v.co * 3 + Vector((4, 0, 0))), 0)) * 0.08
    bmesh.ops.translate(bm, vec=Vector((0, 0, 1.1)), verts=bm.verts)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Ice"))
    return me


def p_stain(name, seed):
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, radius=1.0, segments=16)
    for v in bm.verts:
        if v.co.length > 0.01:
            v.co *= 0.55 + 0.6 * abs(noise.noise(v.co * 2 + Vector((seed, 0, 0))))
        v.co.z = 0.015
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Stain_Dark"))
    return me


def p_crater(name):
    """Shattered stone ring where the tyrant landed: broken flags pushed up around a dark scar."""
    bm = bmesh.new()
    segs = 24
    for i in range(segs):
        a = 2 * math.pi * i / segs
        rr = 2.6 + 0.6 * noise.noise(Vector((math.cos(a) * 2, math.sin(a) * 2, 0)))
        c = Vector((math.cos(a) * rr, math.sin(a) * rr, 0))
        s = bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(0.9, 0.55, 0.18), verts=s["verts"])
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(0.5 + 0.3 * noise.noise(c), 3, "Y") @ Matrix.Rotation(a, 3, "Z"), verts=s["verts"])
        bmesh.ops.translate(bm, vec=c + Vector((0, 0, 0.18)), verts=s["verts"])
    bmesh.ops.create_circle(bm, cap_ends=True, radius=2.3, segments=20)
    for v in bm.verts:
        if v.co.z == 0 and v.co.length <= 2.31:
            v.co.z = 0.02
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Rock_Black"))
    return me


def p_plank(name, L=1.4):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, L, 0.2, 0.06)
    for v in bm.verts:
        if v.co.x > L / 2 - 0.01:
            v.co.x += 0.25 * noise.noise(v.co * 30)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Wood_Aged"))
    return me


# ------------------------------------------------------------ placement helpers
class Site:
    def __init__(self, c, tangent):
        self.c = Vector((c.x, c.y, 0))
        self.t = Vector((tangent.x, tangent.y, 0)).normalized()
        self.n = Vector((-self.t.y, self.t.x, 0))
        if self.n.dot(self.c) < 0:
            self.n = -self.n  # n points outward (abyss)
        self.yaw = math.atan2(self.t.y, self.t.x)

    def p(self, x, y):
        return self.c + self.t * x + self.n * y

    def put(self, name, me, col, x, y, dz=0.0, rot=(0, 0, 0), scale=1.0, ground=True):
        q = self.p(x, y)
        z = (C.ground(q.x, q.y) if ground else 0) + dz
        return C.inst(name, me, col, (q.x, q.y, z), (rot[0], rot[1], rot[2] + self.yaw), scale)


def chain_along(col, name, link, pts, z_lift=0.03, break_every=None, r=None):
    """Instanced links along a polyline [(x,y,z)], alternating 90 degrees."""
    k = 0
    for i in range(len(pts) - 1):
        a, b = Vector(pts[i]), Vector(pts[i + 1])
        d = b - a
        L = d.length
        steps = max(1, int(L / 0.085))
        yaw = math.atan2(d.y, d.x)
        for s in range(steps):
            if break_every and r and r.random() < break_every:
                continue
            p = a + d * (s / steps)
            rot = (math.pi / 2 if k % 2 else 0.0, 0, yaw)
            C.inst(f"{name}_{k:04d}", link, col, (p.x, p.y, p.z + z_lift + (0.02 if k % 2 else 0.0)), rot)
            k += 1
    return k


def _platform_site(D):
    pf = D["platform"]
    road = D["routes"]["ancient_road"]["pts"]
    i = min(range(len(road)), key=lambda j: (road[j][0] - pf["c"].x) ** 2 + (road[j][1] - pf["c"].y) ** 2)
    a, b = road[max(0, i - 2)], road[min(len(road) - 1, i + 2)]
    tan = Vector((b[0] - a[0], b[1] - a[1]))
    return Site(pf["c"], tan), pf


def _models():
    out = {}
    for nm, mat in (("wooden_crate_01", "M_Wood_Aged"), ("wooden_crate_02", "M_Wood_Aged"), ("wooden_bucket_01", "M_Wood_Aged"), ("stone_fire_pit", "M_Rock_Black")):
        m = C.import_model(nm)
        if m:
            C.set_mats(m[0], M(mat))
            out[nm] = m[0]
        else:
            C.add_blocker(AGENT, f"{nm} missing -> placeholder box")
            out[nm] = C.proto(f"PLH_{nm}", lambda n: _ph_box(n))
    return out


def _ph_box(name):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 0.9, 0.9, 0.9)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Wood_Aged"))
    return me


# ------------------------------------------------------------ states
def build_pre(D, P, mdl):
    col = C.coll("03_Caravan_Pre_Attack")
    S, pf = _platform_site(D)
    r = C.rng("pre")
    S.put("CAR_Wagon_01", P["wagon"], col, -3.5, -4.6, 0.0)
    for k, (x, y) in enumerate(((-1.45, -0.98), (-1.45, 0.98), (1.45, -0.98), (1.45, 0.98))):
        q = S.p(-3.5 + x, -4.6 + y)
        S.put(f"CAR_WagonWheel_{k}", P["wheel"], col, -3.5 + x, -4.6 + y, 0.62)
    # bonfire with stone ring
    S.put("CAR_FireRing", mdl["stone_fire_pit"], col, 2.5, 0.5, -0.05, scale=1.3)
    for k in range(5):
        S.put(f"CAR_FireLog_{k}", P["log"], col, 2.5, 0.5, 0.06, (0.25, 0, k * 1.25))
    S.put("CAR_FireEmbers", P["embers"], col, 2.5, 0.5, 0.0)
    q = S.p(2.5, 0.5)
    C.empty("FIRE_Caravan_Bonfire", col, (q.x, q.y, C.ground(q.x, q.y) + 0.5), "SPHERE", 0.5, props={"fn_fire": "bonfire", "radius": 0.9})
    # chained slaves' line: one long chain with collars and wrist shackles every 1.6 m, along the wall side
    pts = []
    for i in range(29):
        x = -13.0 + i * 0.85
        y = -1.8 + 0.6 * math.sin(i * 0.5)
        q = S.p(x, y)
        pts.append((q.x, q.y, C.ground(q.x, q.y)))
    chain_along(col, "CAR_ChainLink", P["link"], pts)
    for k in range(0, 29, 2):
        x = -13.0 + k * 0.85
        S.put(f"CAR_Collar_{k:02d}", P["collar"], col, x, -1.8 + 0.6 * math.sin(k * 0.5), 0.0, (0, 0, r.uniform(0, 6)))
        S.put(f"CAR_Shackle_{k:02d}", P["shackle"], col, x + 0.3, -2.3 + 0.6 * math.sin(k * 0.5), 0.0, (0, 0, r.uniform(0, 6)))
        if r.random() < 0.6:
            S.put(f"CAR_SlaveBlanket_{k:02d}", P["blanket"], col, x, -2.4 + 0.6 * math.sin(k * 0.5), 0.0, (0, 0, r.uniform(-0.4, 0.4)))
    # soldiers' kit on the outer side, near the fire
    for k in range(3):
        S.put(f"CAR_Spear_{k}", P["spear"], col, 5.6, 2.6, 0.0, (0.28, 0, k * 2.09), 1.0)  # leaning teepee
    for k, (x, y) in enumerate(((6.6, 1.0), (7.1, 2.0), (4.3, 3.4))):
        S.put(f"CAR_Shield_{k}", P["shield"], col, x, y, 0.42, (1.2, 0, r.uniform(0, 6.28)))
    for k, (x, y) in enumerate(((3.8, 2.8), (6.0, 0.0))):
        S.put(f"CAR_Helmet_{k}", P["helmet"], col, x, y, 0.0, (0, 0, r.uniform(0, 6)))
    for k, (x, y) in enumerate(((0.5, 2.4), (1.6, 3.3), (4.6, -0.9), (5.4, 3.9))):
        S.put(f"CAR_Bedroll_{k}", P["bedroll"], col, x, y, 0.0, (0, 0, r.uniform(-0.5, 0.5)))
    # water and supplies by the wagon
    for k, (x, y) in enumerate(((-0.6, -5.4), (-0.1, -4.5), (-0.9, -3.9))):
        S.put(f"CAR_WaterBarrel_{k}", P["barrel"], col, x, y, 0.0, (0, 0, r.uniform(0, 6)))
    for k, (x, y) in enumerate(((0.6, -3.3), (-6.5, -3.0))):
        S.put(f"CAR_WaterSkin_{k}", P["skin"], col, x, y, 0.0, (0, 0, r.uniform(0, 6)))
    S.put("CAR_Bucket_0", mdl["wooden_bucket_01"], col, 0.9, -5.3, 0.0, (0, 0, 0.4), 1.0)
    for k, (x, y, m) in enumerate(((-7.2, -5.2, "wooden_crate_01"), (-7.4, -4.0, "wooden_crate_02"), (-6.9, -4.6, "wooden_crate_01"))):
        o = S.put(f"CAR_Crate_{k}", mdl[m], col, x, y, 0.0 if k < 2 else 0.8, (0, 0, r.uniform(-0.3, 0.3)))
    for k in range(4):
        S.put(f"CAR_Sack_{k}", P["sack"], col, -8.3 + k * 0.5, -3.3 + (k % 2) * 0.4, 0.0, (0, 0, r.uniform(0, 6)))


def build_post(D, P, mdl):
    col = C.coll("04_Caravan_Post_Attack")
    S, pf = _platform_site(D)
    r = C.rng("post")
    R = pf["radius"]
    # tyrant landing crater between the caravan and the wall (ch.4)
    S.put("AFT_ImpactCrater", P["crater"], col, -1.0, -8.0, 0.0, (0, 0, 0.3), 1.2)
    rocks = [C.proto(f"MSH_AFT_Rock{k}", lambda n, k=k: _rock(n, k)) for k in range(5)]
    for k in range(26):
        a = r.uniform(0, 6.28); rr = r.uniform(0.5, 11.0)
        x, y = -1.0 + math.cos(a) * rr, -6.0 + math.sin(a) * rr * 0.7
        S.put(f"AFT_FallenRock_{k:02d}", rocks[k % 5], col, x, y, -0.1, (r.uniform(0, 6), r.uniform(0, 6), r.uniform(0, 6)), r.uniform(0.25, 1.3))
    for k in range(12):
        a = r.uniform(0, 6.28); rr = r.uniform(1.0, 9.0)
        S.put(f"AFT_IceShard_{k:02d}", P["shard"], col, -1.0 + math.cos(a) * rr, -6.0 + math.sin(a) * rr * 0.7, -0.4,
              (r.uniform(-0.7, 0.7), r.uniform(-0.7, 0.7), r.uniform(0, 6)), r.uniform(0.4, 1.0))
    # the wagon went over the edge (ch.7): skid marks to the cliff, a lost wheel and broken planks at the lip
    for k, off in enumerate((-0.6, 0.6)):
        a = S.p(-2.5, -4.0 + off); b = S.p(-0.5, R - 1.0 + off)
        d = (b - a)
        mid = (a + b) / 2
        st = C.proto(f"MSH_AFT_Skid", lambda n: _skid(n))
        o = C.inst(f"AFT_SkidMark_{k}", st, col, (mid.x, mid.y, C.ground(mid.x, mid.y) + 0.01), (0, 0, math.atan2(d.y, d.x)), (d.length, 1, 1))
    S.put("AFT_LostWheel", P["wheel"], col, 1.5, R - 3.0, 0.08, (math.pi / 2, 0, 0.6))
    for k in range(7):
        S.put(f"AFT_WagonPlank_{k}", P["plank"], col, r.uniform(-3, 2), R - r.uniform(0.6, 3.0), 0.03, (r.uniform(-0.2, 0.2), r.uniform(-0.2, 0.2), r.uniform(0, 6)))
    # damaged platform edge (broken lip stones hanging over the void)
    lip = C.proto("MSH_AFT_Lip", lambda n: _lip(n))
    for k in range(6):
        x = -4.5 + k * 1.6
        S.put(f"AFT_BrokenEdge_{k}", lip, col, x, R - 0.4 + r.uniform(-0.3, 0.3), -0.2, (r.uniform(-0.3, 0.3), r.uniform(0.25, 0.6), r.uniform(-0.3, 0.3)))
    # broken chains, open shackles, scattered kit
    for seg in range(6):
        x0 = -13 + seg * 4.2 + r.uniform(-0.5, 0.5)
        pts = []
        for i in range(r.randint(4, 7)):
            q = S.p(x0 + i * 0.7, -1.6 + r.uniform(-0.9, 0.9))
            pts.append((q.x, q.y, C.ground(q.x, q.y)))
        chain_along(col, f"AFT_ChainLink_{seg}", P["link"], pts, break_every=0.06, r=r)
    for k in range(10):
        S.put(f"AFT_Shackle_{k:02d}", P["shackle"], col, r.uniform(-13, 9), r.uniform(-4, 2), 0.0, (r.uniform(-0.3, 0.3), 0, r.uniform(0, 6)))
    for k in range(6):
        S.put(f"AFT_SpearBroken_{k}", P["spear_shaft"], col, r.uniform(-6, 9), r.uniform(-3, 8), 0.03, (math.pi / 2, 0, r.uniform(0, 6)), 0.6)
        S.put(f"AFT_SpearHead_{k}", P["spear_head"], col, r.uniform(-6, 9), r.uniform(-3, 8), 0.03, (math.pi / 2, 0, r.uniform(0, 6)), 0.45)
    for k in range(4):
        S.put(f"AFT_Shield_{k}", P["shield_dented"], col, r.uniform(-8, 10), r.uniform(-4, 9), 0.02, (r.uniform(-0.3, 0.3) + (math.pi if k == 2 else 0), r.uniform(-0.2, 0.2), r.uniform(0, 6)))
    for k in range(3):
        S.put(f"AFT_Helmet_{k}", P["helmet"], col, r.uniform(-9, 9), r.uniform(-3, 9), 0.0, (r.uniform(0.6, 1.4), 0, r.uniform(0, 6)))
    for k in range(4):
        S.put(f"AFT_BarrelStave_{k}", P["stave"], col, -0.5 + r.uniform(-2, 2), -5 + r.uniform(-1.5, 1.5), 0.02, (math.pi / 2, 0, r.uniform(0, 6)))
    S.put("AFT_BarrelOverturned", P["barrel"], col, 0.8, -3.2, 0.33, (math.pi / 2, 0, 0.7))
    for k in range(5):
        S.put(f"AFT_SackSpilled_{k}", P["sack"], col, r.uniform(-9, -3), r.uniform(-6, 0), 0.0, (r.uniform(0, 0.6), 0, r.uniform(0, 6)), (1.0, 1.0, 0.6))
    for k in range(7):
        S.put(f"AFT_TornCloak_{k}", P["cloak"], col, r.uniform(-12, 10), r.uniform(-5, 8), 0.0, (0, 0, r.uniform(0, 6)), r.uniform(0.7, 1.2))
    for k in range(5):
        S.put(f"AFT_Stain_{k}", C.proto(f"MSH_AFT_Stain{k}", lambda n, k=k: p_stain(n, k)), col, r.uniform(-10, 8), r.uniform(-6, 6), 0.0, (0, 0, r.uniform(0, 6)), r.uniform(0.6, 1.6))
    # scattered, dying bonfire
    S.put("AFT_FireRing", mdl["stone_fire_pit"], col, 2.5, 0.5, -0.05, (0.0, 0.08, 0.4), 1.3)
    for k in range(5):
        S.put(f"AFT_FireLog_{k}", P["log"], col, 2.5 + r.uniform(-2.5, 2.5), 0.5 + r.uniform(-2, 2), 0.0, (0, 0, r.uniform(0, 6)))
    S.put("AFT_FireEmbers", P["embers_small"], col, 2.5, 0.5, 0.0)
    q = S.p(2.5, 0.5)
    C.empty("FIRE_Caravan_Smoulder", col, (q.x, q.y, C.ground(q.x, q.y) + 0.25), "SPHERE", 0.3, props={"fn_fire": "smoulder", "radius": 0.4})


def _rock(name, k):
    me = C.rock_mesh(name, 1.0, 40 + k, 0.7, 2, 0.35)
    C.set_mats(me, M("M_Rock_Black"))
    return me


def _skid(name):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 1.0, 0.28, 0.01)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Stain_Dark"))
    return me


def _lip(name):
    me = C.rock_mesh(name, 0.9, 77, 0.45, 1, 0.25)
    C.set_mats(me, M("M_Stone_Paving"))
    return me


def build_env_props(D, P, mdl):
    col = C.coll("13_Environmental_Props")
    r = C.rng("envprops")
    # ch.10 alcove: small hidden fire, a cloak and bedroll (Hero's group)
    al = D["alcove"]
    z = C.ground(al.x, al.y)
    C.inst("PRP_AlcoveFireRing", mdl["stone_fire_pit"], col, (al.x, al.y, z - 0.05), (0, 0, 0.3), 0.9)
    for k in range(3):
        C.inst(f"PRP_AlcoveLog_{k}", P["log"], col, (al.x, al.y, z + 0.05), (0.3, 0, k * 2.1), 0.8)
    C.inst("PRP_AlcoveEmbers", P["embers_small"], col, (al.x, al.y, z), (0, 0, 0))
    C.empty("FIRE_Alcove", col, (al.x, al.y, z + 0.4), "SPHERE", 0.3, props={"fn_fire": "campfire", "radius": 0.6})
    for k, (dx, dy) in enumerate(((1.6, 0.8), (-1.4, 1.1))):
        C.inst(f"PRP_AlcoveBedroll_{k}", P["bedroll"], col, (al.x + dx, al.y + dy, C.ground(al.x + dx, al.y + dy)), (0, 0, r.uniform(0, 6)))
    # ch.12 hidden cave: dark, no fire - a few stones to sit on
    cv = D["cave"]
    rk = C.proto("MSH_PRP_SeatStone", lambda n: _rock(n, 9))
    for k in range(3):
        a = k * 2.1
        x, y = cv.x + math.cos(a) * 1.6, cv.y + math.sin(a) * 1.6
        C.inst(f"PRP_CaveSeat_{k}", rk, col, (x, y, C.ground(x, y) - 0.1), (0, 0, r.uniform(0, 6)), 0.45)


def protos():
    return {
        "link": C.proto("MSH_CAR_Link", p_link),
        "shackle": C.proto("MSH_CAR_Shackle", p_shackle),
        "collar": C.proto("MSH_CAR_Collar", p_collar),
        "wheel": C.proto("MSH_CAR_Wheel", p_wheel),
        "wagon": C.proto("MSH_CAR_Wagon", p_wagon_body),
        "barrel": C.proto("MSH_CAR_Barrel", p_barrel),
        "stave": C.proto("MSH_CAR_Stave", p_stave),
        "spear": C.proto("MSH_CAR_Spear", lambda n: p_spear(n)),
        "spear_shaft": C.proto("MSH_CAR_SpearShaft", lambda n: p_spear(n, 1.4, False)),
        "spear_head": C.proto("MSH_CAR_SpearHead", lambda n: p_spear(n, 0.8, True)),
        "shield": C.proto("MSH_CAR_Shield", lambda n: p_shield(n)),
        "shield_dented": C.proto("MSH_CAR_ShieldDented", lambda n: p_shield(n, 0.06)),
        "helmet": C.proto("MSH_CAR_Helmet", p_helmet),
        "sack": C.proto("MSH_CAR_Sack", lambda n: p_soft(n, "sack")),
        "skin": C.proto("MSH_CAR_WaterSkin", lambda n: p_soft(n, "skin")),
        "bedroll": C.proto("MSH_CAR_Bedroll", lambda n: p_soft(n, "bedroll")),
        "blanket": C.proto("MSH_CAR_Blanket", lambda n: p_soft(n, "blanket")),
        "cloak": C.proto("MSH_CAR_TornCloak", lambda n: p_soft(n, "cloak")),
        "log": C.proto("MSH_CAR_Log", p_log),
        "embers": C.proto("MSH_CAR_Embers", lambda n: p_embers(n, 0.45)),
        "embers_small": C.proto("MSH_CAR_EmbersSmall", lambda n: p_embers(n, 0.3)),
        "shard": C.proto("MSH_CAR_IceShard", p_shard),
        "crater": C.proto("MSH_CAR_Crater", p_crater),
        "plank": C.proto("MSH_CAR_Plank", p_plank),
    }


def set_state(state="pre"):
    """Interchangeable environmental states: 'pre' or 'post'."""
    for name, vis in (("03_Caravan_Pre_Attack", state == "pre"), ("04_Caravan_Post_Attack", state == "post")):
        c = bpy.data.collections.get(name)
        if c:
            c.hide_render = not vis
            c.hide_viewport = not vis


def build():
    C.clear_colls(OWN)
    D = C.derived()
    C.height_grid()
    P = protos()
    mdl = _models()
    build_pre(D, P, mdl)
    build_post(D, P, mdl)
    build_env_props(D, P, mdl)
    set_state("pre")
    tris = {}
    for n in OWN:
        t = 0
        for o in bpy.data.collections[n].all_objects:
            if o.type == "MESH":
                t += sum(len(p.vertices) - 2 for p in o.data.polygons)
        tris[n] = t
    data = {"states": {"pre": "03_Caravan_Pre_Attack", "post": "04_Caravan_Post_Attack", "switch": "03_caravan.set_state('pre'|'post')"},
            "prototypes": sorted(m.name for m in bpy.data.meshes if m.name.startswith(("MSH_CAR", "MSH_AFT", "MSH_PRP"))),
            "objects": {n: len(bpy.data.collections[n].all_objects) for n in OWN}, "triangles": tris,
            "lore_notes": ["one wagon (text supports at least one)", "oxen implied by the yoke/draw pole only", "no bodies; aftermath implied"]}
    C.save_json("manifests/caravan_assets.json", data)
    C.update_task(AGENT, "built", {"objects": data["objects"]})
    C.log(AGENT, f"caravan built {data['objects']}")
    return data


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
    build()
    if standalone:
        C.save_blend_copy("assets/caravan.blend")
        C.save_blend_copy("assets/props.blend")


if __name__ == "__main__":
    main(standalone=True)
