"""AGENT 04 - Temple and ancient architecture.

Nameless Temple (black marble, colossal fluted columns, pediment + frieze reliefs,
smashed gates, partly collapsed roof, rotunda interior with coffered dome and broken
oculus, single-block altar on a round stepped dais), circular summit courtyard with
broken balustrade, ruined pillars, hooded statues on plinths (visual adaptation),
braziers, the monumental staircase and the intermediate pilgrim terrace.

Owns: 08_Intermediate_Terrace 09_Ancient_Staircase 10_Summit_Courtyard 11_Nameless_Temple 12_Temple_Interior
Standalone: blender -b -P scripts/04_architecture.py -> assets/temple.blend + assets/architecture_kit.blend
"""
import bpy, bmesh, os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
from mathutils import Vector, Matrix, Euler, noise

AGENT = "04_architecture"
OWN = ["08_Intermediate_Terrace", "09_Ancient_Staircase", "10_Summit_Courtyard", "11_Nameless_Temple", "12_Temple_Interior"]

FLOOR = 2.4          # stylobate top above plateau
COL_H = 17.0         # column shaft height
WALL_TOP = 22.4      # cella wall top (local z)
ROT_C = 48.5         # rotunda centre (u)
DOME_R = 11.0
DOME_Z = 18.4


# ------------------------------------------------------------------ frame
class Frame:
    """Local temple frame: u along axis (front->back), v sideways, z up from plateau."""

    def __init__(self, origin, yaw):
        self.o = Vector(origin)
        self.yaw = yaw
        self.R = Matrix.Rotation(yaw, 3, "Z")

    def w(self, u, v, z=0.0):
        p = self.R @ Vector((u, v, 0))
        return Vector((self.o.x + p.x, self.o.y + p.y, self.o.z + z))

    def put(self, name, me, col, u, v, z, rot=(0, 0, 0), scale=1.0):
        return C.inst(name, me, col, self.w(u, v, z), (rot[0], rot[1], rot[2] + self.yaw), scale)

    def obj(self, name, me, col):
        return C.obj_from_mesh(name, me, col, loc=self.o, rot=(0, 0, self.yaw))


def M(*names):
    return [C.mat(n) for n in names]


# ------------------------------------------------------------------ prototypes
def p_drum(name):
    bm = bmesh.new()
    C.bm_cyl(bm, 0, 0, 0, 1.18, 1.12, 3.4, seg=40, flute=0.06, flutes=20)
    # weathering: chip the top/bottom rims
    for v in bm.verts:
        n = noise.noise(v.co * 1.7 + Vector((3.1, 0, 0)))
        v.co.x *= 1 + 0.025 * n
        v.co.y *= 1 + 0.025 * n
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Marble_Black"))
    return me


def p_drum_broken(name):
    bm = bmesh.new()
    vb, vt = C.bm_cyl(bm, 0, 0, 0, 1.18, 1.14, 2.2, seg=40, flute=0.06, flutes=20)
    for i, v in enumerate(vt):
        v.co.z = 2.2 + 0.9 * noise.noise(Vector((math.cos(i / 6.4) * 2, math.sin(i / 6.4) * 2, 0.5))) - (0.6 if i % 7 < 3 else 0)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Marble_Black"))
    return me


def p_base(name):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 3.0, 3.0, 0.55)
    C.bm_cyl(bm, 0, 0, 0.55, 1.55, 1.45, 0.35, seg=40)
    C.bm_cyl(bm, 0, 0, 0.9, 1.32, 1.22, 0.25, seg=40)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Marble_Black"))
    return me


def p_capital(name):
    bm = bmesh.new()
    C.bm_cyl(bm, 0, 0, 0, 1.12, 1.18, 0.25, seg=40)
    C.bm_cyl(bm, 0, 0, 0.25, 1.18, 1.75, 0.65, seg=40)
    C.bm_box(bm, 0, 0, 0.9, 3.7, 3.7, 0.6)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Marble_Black"))
    return me


def p_icol_drum(name):  # interior column drum (thinner)
    bm = bmesh.new()
    C.bm_cyl(bm, 0, 0, 0, 0.85, 0.82, 3.5, seg=32, flute=0.05, flutes=16)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Marble_Black"))
    return me


def p_block(name, sx=1.6, sy=0.9, sz=0.8):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, sx, sy, sz)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.06, segments=1, affect="EDGES")
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Marble_Black"))
    return me


def p_baluster(name):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 0.42, 0.42, 0.18)
    C.bm_cyl(bm, 0, 0, 0.18, 0.14, 0.2, 0.32, seg=12)
    C.bm_cyl(bm, 0, 0, 0.5, 0.2, 0.11, 0.38, seg=12)
    C.bm_box(bm, 0, 0, 0.88, 0.36, 0.36, 0.12)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Stone_Weathered"))
    return me


def p_rail(name, length=2.3):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, length, 0.5, 0.18)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Stone_Weathered"))
    return me


def p_plinth(name):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 3.0, 3.0, 0.4)
    C.bm_box(bm, 0, 0, 0.4, 2.5, 2.5, 1.7)
    C.bm_box(bm, 0, 0, 2.1, 2.8, 2.8, 0.3)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.04, segments=1, affect="EDGES")
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Marble_Black"))
    return me


def p_brazier(name):
    bm = bmesh.new()
    # tripod legs
    for k in range(3):
        a = k * 2 * math.pi / 3
        leg = bmesh.new()
        C.bm_box(leg, 0, 0, 0, 0.09, 0.09, 1.25)
        me_t = bpy.data.meshes.new("tmp")
        leg.to_mesh(me_t); leg.free()
        tmp = bmesh.new(); tmp.from_mesh(me_t); bpy.data.meshes.remove(me_t)
        bmesh.ops.transform(tmp, matrix=Matrix.Translation((math.cos(a) * 0.45, math.sin(a) * 0.45, 0)) @ Matrix.Rotation(0.32, 4, Vector((-math.sin(a), math.cos(a), 0))), verts=tmp.verts)
        me_t = bpy.data.meshes.new("tmp"); tmp.to_mesh(me_t); tmp.free(); bm.from_mesh(me_t); bpy.data.meshes.remove(me_t)
    C.bm_cyl(bm, 0, 0, 1.1, 0.32, 0.62, 0.38, seg=16, mat_index=0)
    # embers
    vb, vt = C.bm_cyl(bm, 0, 0, 1.38, 0.55, 0.5, 0.06, seg=12, mat_index=1)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Iron_Rusted", "M_Ember"))
    return me


def p_slab_roof(name, length):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, -0.3, 2.45, length, 0.6)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Marble_Black"))
    return me


def p_bone(name, kind):
    bm = bmesh.new()
    if kind == "long":
        bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=0.035, radius2=0.03, depth=0.45)
        for sgn in (-1, 1):
            b2 = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=0.055)
            bmesh.ops.translate(bm, vec=Vector((0, 0, sgn * 0.23)), verts=b2["verts"])
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector((0, 0, 0.05)), verts=bm.verts)
    elif kind == "skull":
        r = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=0.1)
        for v in bm.verts:
            v.co.x *= 1.2
            v.co.z = v.co.z * 0.9 + 0.09
            if v.co.z < 0.03:
                v.co.z = 0.03
    elif kind == "rib":
        segs = 10
        prev = None
        for i in range(segs + 1):
            a = math.pi * 0.85 * i / segs
            c = Vector((math.cos(a) * 0.25, 0, math.sin(a) * 0.25 * 0.6 + 0.02))
            ring = [bm.verts.new(c + Vector((0, math.cos(t) * 0.015, math.sin(t) * 0.015))) for t in (0, 2.1, 4.2)]
            if prev:
                for j in range(3):
                    bm.faces.new((prev[j], prev[(j + 1) % 3], ring[(j + 1) % 3], ring[j]))
            prev = ring
    elif kind == "beast_rib":
        segs = 14
        prev = None
        for i in range(segs + 1):
            a = math.pi * 0.9 * i / segs
            c = Vector((math.cos(a) * 2.2, 0, math.sin(a) * 3.2))
            rr = 0.16 * (1 - 0.6 * i / segs)
            ring = [bm.verts.new(c + Vector((0, math.cos(t) * rr, math.sin(t) * rr))) for t in (0, 1.6, 3.2, 4.7)]
            if prev:
                for j in range(4):
                    bm.faces.new((prev[j], prev[(j + 1) % 4], ring[(j + 1) % 4], ring[j]))
            prev = ring
    elif kind == "beast_skull":
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
        for v in bm.verts:
            v.co.x *= 1.9
            v.co.z = max(v.co.z, -0.3) * 0.75 + 0.3
            v.co *= 1 + 0.18 * noise.noise(v.co * 2.0)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Bone"))
    for p in me.polygons:
        p.use_smooth = kind in ("skull", "beast_skull")
    return me


def p_relief_panel(name, w, h, seed, depth=0.18):
    """Eroded abstract relief: elongated bumps (figures worn past recognition), no symbols."""
    bm = bmesh.new()
    nx, nz = 26, 14
    r = C.rng(f"relief{seed}")
    figs = [(r.uniform(0.1, 0.9) * w, r.uniform(0.25, 0.6) * h, r.uniform(0.04, 0.07) * w, r.uniform(0.25, 0.4) * h) for _ in range(r.randint(3, 6))]
    grid = []
    for iz in range(nz + 1):
        row = []
        for ix in range(nx + 1):
            x = w * ix / nx; z = h * iz / nz
            d = 0.0
            for (fx, fz, sx, sz) in figs:
                d = max(d, math.exp(-(((x - fx) / sx) ** 2 + ((z - fz) / sz) ** 2)))
            d += 0.25 * noise.noise(Vector((x * 1.3, z * 1.3, seed)))
            edge = min(ix, nx - ix, iz, nz - iz)
            yv = -(0.06 + depth * max(0, d)) if edge > 0 else 0.0
            row.append(bm.verts.new((x - w / 2, yv, z)))
        grid.append(row)
    for iz in range(nz):
        for ix in range(nx):
            bm.faces.new((grid[iz][ix], grid[iz][ix + 1], grid[iz + 1][ix + 1], grid[iz + 1][ix]))
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Marble_Black"))
    return me


# ------------------------------------------------------------------ helpers
def ring_mesh(name, r_in, r_out, z0, z1, segs=64, mat="M_Stone_Paving", top_only=False, a0=0.0, a1=2 * math.pi):
    bm = bmesh.new()
    full = abs(a1 - a0 - 2 * math.pi) < 1e-6
    n = segs if full else segs + 1
    rows = []
    for (rr, zz) in ((r_in, z0), (r_out, z0), (r_out, z1), (r_in, z1)):
        rows.append([bm.verts.new((math.cos(a0 + (a1 - a0) * i / segs) * rr, math.sin(a0 + (a1 - a0) * i / segs) * rr, zz)) for i in range(n)])
    for k in range(4):
        A, B = rows[k], rows[(k + 1) % 4]
        for i in range(segs):
            j = (i + 1) % n
            bm.faces.new((A[i], A[j], B[j], B[i]))
    if not full:
        for idx in (0, n - 1):
            bm.faces.new([rows[k][idx] for k in range(4)] if idx == n - 1 else [rows[k][idx] for k in reversed(range(4))])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M(mat))
    return me


def disc_mesh(name, r, z0, z1, segs=64, mat="M_Stone_Paving"):
    bm = bmesh.new()
    bot = [bm.verts.new((math.cos(2 * math.pi * i / segs) * r, math.sin(2 * math.pi * i / segs) * r, z0)) for i in range(segs)]
    top = [bm.verts.new((v.co.x, v.co.y, z1)) for v in bot]
    bm.faces.new(top)
    bm.faces.new(list(reversed(bot)))
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((bot[i], bot[j], top[j], top[i]))
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M(mat))
    return me


def ang_diff(a, b):
    return abs((a - b + math.pi) % (2 * math.pi) - math.pi)


# ------------------------------------------------------------------ staircase
def build_staircase(D, P):
    col = C.coll("09_Ancient_Staircase")
    st = D["stair"]
    a, b, d = st["a"], st["b"], st["dir"]
    yaw = math.atan2(d.y, d.x)
    L = st["length"]
    rise = b.z - a.z
    W = st["width"]
    n = max(8, round(rise / 0.18))
    run = L / n
    stp = rise / n
    r = C.rng("stair")
    bm = bmesh.new()
    for i in range(n):
        x0 = i * run
        ztop = (i + 1) * stp
        chip = r.random() < 0.08
        w = W - (r.uniform(0.6, 2.2) if chip else 0)
        off = (W - w) / 2 * (1 if r.random() < 0.5 else -1)
        faces = C.bm_box(bm, x0 + run / 2, off, ztop - 1.4, run + 0.02, w, 1.4)
        faces[1].material_index = 1  # tread top: snow-dusted
    me = C.mesh_from_bm(bm, "MSH_STR_Steps")
    C.set_mats(me, M("M_Stone_Weathered", "M_Snow_Dirty"))
    C.obj_from_mesh("STR_Steps", me, col, loc=a, rot=(0, 0, yaw))
    # cheek walls (broken in places) and a buried core
    for side in (-1, 1):
        bm = bmesh.new()
        seg = 4.0
        k = 0
        x = 0.0
        while x < L + 2.0:
            if r.random() < 0.13 and 6 < x < L - 6:
                x += seg; k += 1
                continue
            h = 1.1 if r.random() > 0.2 else r.uniform(0.2, 0.7)
            zc = min(x / L, 1.0) * rise
            C.bm_box(bm, x + seg / 2, side * (W / 2 + 1.0), zc - 8.0, seg - 0.05, 2.0, 8.0 + h + 0.6)
            x += seg; k += 1
        me = C.mesh_from_bm(bm, f"MSH_STR_Cheek{side:+d}")
        C.set_mats(me, M("M_Stone_Weathered"))
        C.obj_from_mesh(f"STR_CheekWall_{'L' if side < 0 else 'R'}", me, col, loc=a, rot=(0, 0, yaw))
    # rubble on the flight
    blk = C.proto("MSH_STR_Block", lambda nm: p_block(nm, 1.2, 0.7, 0.6))
    for j in range(9):
        t = r.uniform(0.1, 0.95)
        p = a + Vector((d.x, d.y, 0)) * (L * t) + Vector((-d.y, d.x, 0)) * r.uniform(-W / 2 + 0.6, W / 2 - 0.6)
        o = C.inst(f"STR_Fallen_{j:02d}", blk, col, (p.x, p.y, a.z + rise * t + 0.05), (r.uniform(-0.3, 0.3), r.uniform(-0.3, 0.3), r.uniform(0, 6.28)), r.uniform(0.6, 1.1))
    # flanking lantern-less marker posts at the foot (weathered stone)
    post = C.proto("MSH_STR_Post", lambda nm: p_block(nm, 0.9, 0.9, 2.6))
    for side in (-1, 1):
        p = a + Vector((-d.y, d.x, 0)) * side * (W / 2 + 0.6) - Vector((d.x, d.y, 0)) * 0.6
        C.inst(f"STR_FootPost_{'L' if side < 0 else 'R'}", post, col, (p.x, p.y, a.z - 0.3), (0, 0, yaw))
    return {"steps": n, "riser": round(stp, 3), "tread": round(run, 3)}


# ------------------------------------------------------------------ terrace
def build_terrace(D):
    col = C.coll("08_Intermediate_Terrace")
    tr = D["terrace"]
    c, R = tr["c"], tr["radius"]
    r = C.rng("terrace")
    floor = disc_mesh("MSH_TRC_Floor", R, -0.5, 0.06, 48, "M_Stone_Paving")
    C.obj_from_mesh("TRC_Floor", floor, col, loc=c)
    wall = ring_mesh("MSH_TRC_Retaining", R - 0.2, R + 1.0, -16.0, 0.35, 48, "M_Stone_Weathered")
    C.obj_from_mesh("TRC_RetainingWall", wall, col, loc=c)
    # buttresses on the downhill half
    st = D["stair"]
    stair_ang = math.atan2(st["dir"].y, st["dir"].x)
    out_ang = math.atan2(c.y, c.x)
    bt = C.proto("MSH_TRC_Buttress", lambda nm: p_block(nm, 2.2, 1.6, 15.0))
    for k in range(7):
        a = out_ang + (k - 3) * 0.38
        p = Vector((c.x + math.cos(a) * (R + 1.4), c.y + math.sin(a) * (R + 1.4), 0))
        o = C.inst(f"TRC_Buttress_{k}", bt, col, (p.x, p.y, c.z - 15.5 + r.uniform(-0.6, 0.2)), (0, 0, a))
    # low broken parapet, open towards the stair and the pilgrim path
    pil_end = D["routes"]["pilgrim_path"]["pts"][-1]
    pil_ang = math.atan2(pil_end[1] - c.y, pil_end[0] - c.x)
    blk = C.proto("MSH_TRC_Parapet", lambda nm: p_block(nm, 1.8, 0.6, 0.75))
    n = 0
    for i in range(36):
        a = 2 * math.pi * i / 36
        if ang_diff(a, stair_ang) < 0.5 or ang_diff(a, pil_ang) < 0.42:
            continue
        if r.random() < 0.3:
            continue
        p = Vector((c.x + math.cos(a) * (R - 0.35), c.y + math.sin(a) * (R - 0.35), c.z))
        h = 1.0 if r.random() > 0.25 else r.uniform(0.35, 0.7)
        C.inst(f"TRC_Parapet_{n:02d}", blk, col, (p.x, p.y, c.z), (r.uniform(-0.04, 0.04), 0, a + math.pi / 2), (1.0, 1.0, h))
        n += 1
    # fallen stones on the floor
    for j in range(7):
        a = r.uniform(0, 6.28); rr = r.uniform(3, R - 2)
        C.inst(f"TRC_Fallen_{j}", blk, col, (c.x + math.cos(a) * rr, c.y + math.sin(a) * rr, c.z + 0.05), (r.uniform(-0.3, 0.3), r.uniform(1.2, 1.6), r.uniform(0, 6.28)), 0.8)


# ------------------------------------------------------------------ courtyard
def build_courtyard(D):
    col = C.coll("10_Summit_Courtyard")
    cc = D["courtyard"]["c"]
    R = D["courtyard"]["radius"]
    tf = D["temple"]
    axis_ang = math.atan2(tf["axis"].y, tf["axis"].x)   # towards the temple
    stair_side = axis_ang + math.pi                       # towards the stair
    r = C.rng("courtyard")
    C.obj_from_mesh("CRT_Paving", disc_mesh("MSH_CRT_Paving", R, -0.6, 0.08, 72, "M_Stone_Paving"), cc and C.coll("10_Summit_Courtyard"), loc=cc)
    # concentric inlay bands (darker marble, flush, no glow) + kerb
    for k, (ri, ro) in enumerate(((7.75, 8.05), (15.75, 16.05), (R - 0.75, R - 0.45))):
        me = ring_mesh(f"MSH_CRT_Band{k}", ri, ro, 0.0, 0.1, 72, "M_Marble_Black")
        C.obj_from_mesh(f"CRT_InlayBand_{k}", me, col, loc=cc)
    C.obj_from_mesh("CRT_Kerb", ring_mesh("MSH_CRT_Kerb", R - 0.3, R + 0.4, -0.6, 0.3, 72, "M_Stone_Weathered"), col, loc=cc)
    # central low round dais (worn)
    C.obj_from_mesh("CRT_CentreStone", disc_mesh("MSH_CRT_Centre", 3.2, 0.0, 0.16, 40, "M_Stone_Weathered"), col, loc=cc)
    # balustrade with gaps, open to the stair and the temple
    bal = C.proto("MSH_CRT_Baluster", p_baluster)
    rail = C.proto("MSH_CRT_Rail", p_rail)
    N = 64
    nb = 0
    for i in range(N):
        a = 2 * math.pi * i / N
        if ang_diff(a, stair_side) < 0.24 or ang_diff(a, axis_ang) < 0.55:
            continue
        broken = r.random() < 0.22
        p = Vector((cc.x + math.cos(a) * (R - 0.1), cc.y + math.sin(a) * (R - 0.1), cc.z + 0.3))
        if broken:
            if r.random() < 0.5:  # fallen baluster lying near its base
                C.inst(f"CRT_BalusterFallen_{nb:02d}", bal, col, (p.x - math.cos(a) * 0.8, p.y - math.sin(a) * 0.8, cc.z + 0.3), (math.pi / 2, 0, a + r.uniform(-0.6, 0.6)))
            nb += 1
            continue
        C.inst(f"CRT_Baluster_{nb:02d}", bal, col, p, (0, 0, a))
        if r.random() > 0.18:
            pm = Vector((cc.x + math.cos(a + math.pi / N) * (R - 0.1), cc.y + math.sin(a + math.pi / N) * (R - 0.1), cc.z + 0.3 + 1.0))
            C.inst(f"CRT_Rail_{nb:02d}", rail, col, pm, (0, 0, a + math.pi / N + math.pi / 2), (1.0, 1, 1))
        nb += 1
    # ruined freestanding pillars: one intact, others broken, one fallen
    drum = C.proto("MSH_TMP_Drum", p_drum)
    dbr = C.proto("MSH_TMP_DrumBroken", p_drum_broken)
    base = C.proto("MSH_TMP_Base", p_base)
    cap = C.proto("MSH_TMP_Capital", p_capital)
    for k, (off, state) in enumerate(((0.95, "intact"), (-0.95, "half"), (2.25, "stub"), (-2.25, "fallen"))):
        a = axis_ang + off
        p = Vector((cc.x + math.cos(a) * 18.5, cc.y + math.sin(a) * 18.5, cc.z + 0.08))
        C.inst(f"CRT_Pillar{k}_Base", base, col, p, (0, 0, a))
        z = p.z + 1.15
        if state == "fallen":
            for j in range(3):
                q = p + Vector((math.cos(a + 1.9), math.sin(a + 1.9), 0)) * (2.2 + j * 3.45)
                C.inst(f"CRT_Pillar{k}_DrumFallen_{j}", drum, col, (q.x, q.y, cc.z + 1.15), (math.pi / 2, 0, a + 1.9 + math.pi / 2 + r.uniform(-0.1, 0.1)), 0.8)
            continue
        drums = {"intact": 3, "half": 1, "stub": 0}[state]
        for j in range(drums):
            C.inst(f"CRT_Pillar{k}_Drum_{j}", drum, col, (p.x, p.y, z), (0, 0, r.uniform(0, 6.28)), 0.8)
            z += 3.4 * 0.8
        C.inst(f"CRT_Pillar{k}_Top", dbr, col, (p.x, p.y, z), (0, 0, r.uniform(0, 6.28)), 0.8)
        if state == "intact":
            C.inst(f"CRT_Pillar{k}_Capital", cap, col, (p.x, p.y, z + 2.2 * 0.8), (0, 0, a), 0.8)
    # hooded statues on plinths (visual adaptation): two flank the approach, one toppled
    plinth = C.proto("MSH_CRT_Plinth", p_plinth)
    statue = C.import_model("gothic_statue")
    if statue is None:
        C.add_blocker(AGENT, "gothic_statue model missing -> PLH_HoodedStatue placeholders")

        def ph(nm):
            bm = bmesh.new()
            bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=0.7, radius2=0.35, depth=2.9)
            bmesh.ops.translate(bm, vec=Vector((0, 0, 1.45)), verts=bm.verts)
            s = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.38)
            bmesh.ops.translate(bm, vec=Vector((0, 0, 3.15)), verts=s["verts"])
            me = C.mesh_from_bm(bm, nm)
            return me
        smesh = C.proto("PLH_HoodedStatue", ph)
        sh = 3.5
    else:
        smesh = statue[0]
        sh = smesh.get("fn_height", 2.0)
    C.set_mats(smesh, M("M_Marble_Black"))
    sscale = 3.6 / max(0.1, sh)
    for k, off in enumerate((0.42, -0.42)):
        a = axis_ang + off
        p = Vector((cc.x + math.cos(a) * 20.0, cc.y + math.sin(a) * 20.0, cc.z + 0.08))
        C.inst(f"CRT_Plinth_{k}", plinth, col, p, (0, 0, a))
        face = math.atan2(cc.y - p.y, cc.x - p.x)  # statues look across the courtyard to the stair
        C.inst(f"CRT_HoodedStatue_{k}", smesh, col, (p.x, p.y, p.z + 2.4), (0, 0, face + math.pi / 2 + (0.15 if k else -0.1)), sscale)
    a = stair_side + 0.72
    p = Vector((cc.x + math.cos(a) * 19.5, cc.y + math.sin(a) * 19.5, cc.z + 0.08))
    C.inst("CRT_Plinth_Toppled", plinth, col, p, (0, 0, a + 0.3))
    C.inst("CRT_HoodedStatue_Toppled", smesh, col, (p.x - math.cos(a) * 3.2, p.y - math.sin(a) * 3.2, cc.z + 0.75), (math.pi / 2 - 0.12, 0.2, a + 1.2), sscale)
    # braziers (gameplay adaptation) + fire anchors
    brz = C.proto("MSH_CRT_Brazier", p_brazier)
    for k, off in enumerate((1.25, -1.25, 1.95, -1.95)):
        a = axis_ang + off
        p = Vector((cc.x + math.cos(a) * 21.6, cc.y + math.sin(a) * 21.6, cc.z + 0.08))
        C.inst(f"CRT_Brazier_{k}", brz, col, p, (0, 0, r.uniform(0, 6.28)))
        C.empty(f"FIRE_Brazier_{k}", col, (p.x, p.y, p.z + 1.45), "SPHERE", 0.3, props={"fn_fire": "brazier", "radius": 0.5})
    # fallen fragments
    blk = C.proto("MSH_CRT_Fragment", lambda nm: p_block(nm, 1.4, 0.9, 0.7))
    for j in range(14):
        a = r.uniform(0, 6.28); rr = r.uniform(6, R - 2)
        C.inst(f"CRT_Fragment_{j:02d}", blk, col, (cc.x + math.cos(a) * rr, cc.y + math.sin(a) * rr, cc.z + 0.08), (r.uniform(-0.2, 0.2), r.uniform(-0.2, 0.2), r.uniform(0, 6.28)), r.uniform(0.4, 1.0))


# ------------------------------------------------------------------ temple
def build_temple(D):
    colx = C.coll("11_Nameless_Temple")
    coli = C.coll("12_Temple_Interior")
    tf = D["temple"]
    F = Frame(tf["front"], tf["yaw"])
    Wd, Ln = tf["width"], tf["length"]
    hw = Wd / 2
    r = C.rng("temple")

    # --- crepidoma (3 giant steps) + walkable central flight
    bm = bmesh.new()
    for k, (z0, z1) in enumerate(((-0.6, 0.8), (0.8, 1.6), (1.6, FLOOR))):
        g = (2 - k) * 1.2
        u0, u1 = -4.0 - g, Ln + g
        C.bm_box(bm, (u0 + u1) / 2, 0, z0, u1 - u0, Wd + 2 * g, z1 - z0)
    me = C.mesh_from_bm(bm, "MSH_TMP_Crepidoma")
    C.set_mats(me, M("M_Marble_Black"))
    F.obj("TMP_Crepidoma", me, colx)
    bm = bmesh.new()
    nst = 12
    for i in range(nst):
        ua = -4.0 - (nst - i) * 0.6
        C.bm_box(bm, ua + 0.3, 0, -0.4, 0.62, 16.0, 0.4 + (i + 1) * 0.2)
    me = C.mesh_from_bm(bm, "MSH_TMP_FrontSteps")
    C.set_mats(me, M("M_Marble_Black"))
    F.obj("TMP_FrontSteps", me, colx)

    # --- portico columns (front row), one broken, one missing its capital
    drum = C.proto("MSH_TMP_Drum", p_drum)
    dbr = C.proto("MSH_TMP_DrumBroken", p_drum_broken)
    base = C.proto("MSH_TMP_Base", p_base)
    cap = C.proto("MSH_TMP_Capital", p_capital)
    vs = [-15, -9, -3, 3, 9, 15]
    for k, v in enumerate(vs):
        u = 0.0
        F.put(f"TMP_Column{k}_Base", base, colx, u, v, FLOOR)
        z = FLOOR + 1.15
        if k == 4:   # collapsed column: two drums stand, the rest lie on the steps
            for j in range(2):
                F.put(f"TMP_Column{k}_Drum_{j}", drum, colx, u, v, z, (0, 0, r.uniform(0, 6.28)))
                z += 3.4
            F.put(f"TMP_Column{k}_Break", dbr, colx, u, v, z, (0, 0, 0.7))
            for j in range(3):
                F.put(f"TMP_Column{k}_DrumFallen_{j}", drum, colx, -7.5 - j * 1.6, v + 2.5 + j * 2.2, 1.2 - j * 0.35,
                      (math.pi / 2 + r.uniform(-0.1, 0.1), 0, 0.5 + j * 0.25))
            F.put(f"TMP_Column{k}_CapitalFallen", cap, colx, -12.0, v + 6.0, -0.05, (0.35, 0.1, 0.8))
            continue
        for j in range(5):
            F.put(f"TMP_Column{k}_Drum_{j}", drum, colx, u, v, z, (0, 0, r.uniform(0, 6.28)))
            z += 3.4
        if k == 1:
            continue
        F.put(f"TMP_Column{k}_Capital", cap, colx, u, v, z)

    # --- cella walls with gate opening; one ruined side-wall segment
    bm = bmesh.new()
    wt = 2.5
    yW = hw - 2.25
    # side walls in 7 m segments (segment 3 on +v side is breached)
    u = 6.0
    seg = 0
    while u < Ln - 0.01:
        ul = min(7.0, Ln - u)
        for side in (-1, 1):
            if side == 1 and seg == 3:
                # breached: stepped broken top
                for kk in range(5):
                    hh = 4 + kk * 2.2 + r.uniform(-1, 1)
                    C.bm_box(bm, u + kk * ul / 5 + ul / 10, side * yW, FLOOR, ul / 5 + 0.02, wt, hh)
                continue
            C.bm_box(bm, u + ul / 2, side * yW, FLOOR, ul + 0.02, wt, WALL_TOP - FLOOR)
            # pilaster
            C.bm_box(bm, u + 0.4, side * (yW + wt / 2 + 0.25), FLOOR, 1.4, 0.5, WALL_TOP - FLOOR - 0.6)
        u += ul
        seg += 1
    # back wall
    C.bm_box(bm, Ln - wt / 2, 0, FLOOR, wt, 2 * yW + wt, WALL_TOP - FLOOR)
    # front wall with gate (opening 8 m wide, 13 m tall)
    gate_w, gate_h = 8.0, 13.0
    side_w = (2 * yW + wt - gate_w) / 2
    for side in (-1, 1):
        C.bm_box(bm, 6.0 + wt / 2, side * (gate_w / 2 + side_w / 2), FLOOR, wt, side_w, WALL_TOP - FLOOR)
    C.bm_box(bm, 6.0 + wt / 2, 0, FLOOR + gate_h, wt, gate_w + 0.04, WALL_TOP - FLOOR - gate_h)
    # string courses
    for zc in (FLOOR + 6.0, FLOOR + 13.4):
        for side in (-1, 1):
            C.bm_box(bm, (6 + Ln) / 2, side * (yW + wt / 2 + 0.15), zc, Ln - 6 - 0.2, 0.3, 0.35)
    me = C.mesh_from_bm(bm, "MSH_TMP_Walls")
    C.set_mats(me, M("M_Marble_Black"))
    F.obj("TMP_Walls", me, colx)

    # --- entablature over the portico + along the sides, frieze reliefs
    bm = bmesh.new()
    ztop_col = FLOOR + 1.15 + 5 * 3.4 + 1.5  # base + shaft + capital
    C.bm_box(bm, 0.0, 0, ztop_col, 3.6, Wd + 1.2, 1.5)                 # architrave (front)
    C.bm_box(bm, 0.0, 0, ztop_col + 1.5, 3.2, Wd + 1.0, 1.8, mat_index=0)  # frieze band
    C.bm_box(bm, 0.0, 0, ztop_col + 3.3, 4.2, Wd + 2.0, 0.7)           # cornice
    for side in (-1, 1):
        C.bm_box(bm, (Ln + 0) / 2 + 1, side * (yW + 0.2), WALL_TOP, Ln - 0.5, wt + 1.0, ztop_col + 3.3 - WALL_TOP)
        C.bm_box(bm, (Ln + 0) / 2 + 1, side * (yW + 0.5), ztop_col + 3.3, Ln, wt + 1.8, 0.7)
    # portico ceiling beams (u 0..6)
    for v in (-9, -3, 3, 9):
        C.bm_box(bm, 3.2, v, ztop_col - 0.2, 6.5, 0.9, 1.0)
    me = C.mesh_from_bm(bm, "MSH_TMP_Entablature")
    C.set_mats(me, M("M_Marble_Black"))
    F.obj("TMP_Entablature", me, colx)
    # frieze relief panels (front): 7 panels, one missing
    ztf = ztop_col + 1.5
    for k in range(7):
        if k == 5:
            continue
        pw = (Wd - 2) / 7
        me = C.proto(f"MSH_TMP_Relief{k}", lambda nm, k=k, pw=pw: p_relief_panel(nm, pw - 0.4, 1.6, 100 + k))
        F.put(f"TMP_FriezeRelief_{k}", me, colx, -1.62, -hw + 1 + pw * (k + 0.5), ztf + 0.1, (0, 0, -math.pi / 2))
    # pediment: triangular gable with the +v corner broken away
    apex = 6.2
    zc = ztop_col + 4.0
    bm = bmesh.new()
    pts = []
    broken_v = 7.0
    tri = [(-hw - 0.8, 0.0), (0.0, apex), (broken_v, apex * (1 - broken_v / (hw + 0.8)) - 1.6), (broken_v + 1.5, 0.9), (hw + 0.8, 0.0)]
    for uu in (-1.6, 1.6):
        pts.append([bm.verts.new((uu, vv, zc + zz)) for vv, zz in tri])
    bm.faces.new(pts[0])
    bm.faces.new(list(reversed(pts[1])))
    for i in range(len(tri)):
        j = (i + 1) % len(tri)
        bm.faces.new((pts[0][i], pts[1][i], pts[1][j], pts[0][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = C.mesh_from_bm(bm, "MSH_TMP_Pediment")
    C.set_mats(me, M("M_Marble_Black"))
    F.obj("TMP_Pediment", me, colx)
    tymp = C.proto("MSH_TMP_Tympanum", lambda nm: p_relief_panel(nm, 18.0, 4.2, 777, 0.3))
    F.put("TMP_TympanumRelief", tymp, colx, -1.62, -3.0, zc + 0.3, (0, 0, -math.pi / 2), (1.0, 1, 0.95))
    # fallen pediment chunks in front of the steps
    chunk = C.proto("MSH_TMP_PedimentChunk", lambda nm: C.rock_mesh(nm, 1.4, 9, 0.8, 1, 0.22))
    C.set_mats(chunk, M("M_Marble_Black"))
    for j in range(4):
        F.put(f"TMP_PedimentFallen_{j}", chunk, colx, -15.0 - r.uniform(0, 5), 9.0 + r.uniform(-1.5, 3.5), -0.3, (r.uniform(0, 6), r.uniform(0, 6), r.uniform(0, 6)), r.uniform(0.7, 1.3))

    # --- roof over the nave: tiled slabs, collapsed sections
    eave_z = ztop_col + 4.0
    ridge_z = eave_z + apex * 0.92
    half_span = hw + 0.8
    slope_len = math.hypot(half_span, ridge_z - eave_z)
    pitch = math.atan2(ridge_z - eave_z, half_span)
    slab = C.proto("MSH_TMP_RoofSlab", lambda nm: p_slab_roof(nm, slope_len + 0.4))
    missing = {(-1, 4), (-1, 5), (-1, 6), (1, 8), (1, 9), (-1, 11), (1, 3)}
    k = 0
    u = 1.25
    fallen = []
    while u < ROT_C - DOME_R - 0.5:
        for side in (-1, 1):
            idx = int((u - 1.25) / 2.5)
            if (side, idx) in missing:
                fallen.append((u, side))
                continue
            vmid = side * half_span / 2
            zmid = (eave_z + ridge_z) / 2
            F.put(f"TMP_RoofSlab_{k:02d}", slab, colx, u, vmid, zmid, (-side * pitch, 0, 0))
            k += 1
        u += 2.5
    # rotunda roof ring + dome shell
    bm = bmesh.new()
    segs = 32
    outer, inner = [], []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        ca, sa = math.cos(a), math.sin(a)
        s = max(abs(ca), abs(sa))
        sq = (ca / s * 10.0, sa / s * (yW + wt / 2))
        outer.append(bm.verts.new((ROT_C + sq[0], sq[1], WALL_TOP)))
        inner.append(bm.verts.new((ROT_C + ca * (DOME_R + 1.2), sa * (DOME_R + 1.2), WALL_TOP)))
    up_o = [bm.verts.new((v.co.x, v.co.y, WALL_TOP + 1.0)) for v in outer]
    up_i = [bm.verts.new((v.co.x, v.co.y, WALL_TOP + 1.0)) for v in inner]
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((up_o[i], up_o[j], up_i[j], up_i[i]))
        bm.faces.new((outer[i], inner[i], inner[j], outer[j]))
        bm.faces.new((outer[i], outer[j], up_o[j], up_o[i]))
    me = C.mesh_from_bm(bm, "MSH_TMP_RotundaRoof")
    C.set_mats(me, M("M_Marble_Black"))
    F.obj("TMP_RotundaRoof", me, colx)
    build_dome(F, coli, r)

    # --- smashed gates: one leaf fallen inward and split, the other hanging askew
    def leaf(nm, h):
        bm = bmesh.new()
        C.bm_box(bm, 0, 0, 0, 0.45, 4.0, h, mat_index=0)
        for zz in (1.0, h * 0.35, h * 0.7, h - 1.0):
            C.bm_box(bm, 0.0, 0, zz, 0.55, 4.05, 0.28, mat_index=1)
        me = C.mesh_from_bm(bm, nm)
        C.set_mats(me, M("M_Wood_Aged", "M_Iron_Rusted"))
        return me
    gate_low = C.proto("MSH_TMP_GateLeafLow", lambda nm: leaf(nm, 7.5))
    gate_high = C.proto("MSH_TMP_GateLeafHigh", lambda nm: leaf(nm, 5.0))
    gate_whole = C.proto("MSH_TMP_GateLeaf", lambda nm: leaf(nm, 12.6))
    # fallen leaf (two pieces) lying inside on the floor
    F.put("TMP_GateFallen_A", gate_low, coli, 10.5, -2.0, FLOOR + 0.25, (0, math.pi / 2 - 0.06, 0.18))
    F.put("TMP_GateFallen_B", gate_high, coli, 18.6, -1.2, FLOOR + 0.3, (0.1, math.pi / 2 - 0.1, -0.12))
    # hanging leaf: swung open ~75 deg, sagging
    F.put("TMP_GateHanging", gate_whole, colx, 8.6, 4.0 + 1.3, FLOOR, (0.0, 0.07, math.radians(-75)))

    # --- interior: floor, colonnades, fallen roof, snow
    bm = bmesh.new()
    C.bm_box(bm, (8.5 + Ln - wt) / 2, 0, FLOOR - 0.3, Ln - wt - 8.5, 2 * yW - wt, 0.32)
    me = C.mesh_from_bm(bm, "MSH_INT_Floor")
    C.set_mats(me, M("M_Marble_Black_Smooth"))
    F.obj("INT_Floor", me, coli)
    idrum = C.proto("MSH_INT_ColDrum", p_icol_drum)
    for side in (-1, 1):
        for k, u in enumerate((12.0, 17.5, 23.0, 28.5, 34.0)):
            if side == 1 and k == 2:
                # fallen interior column across the nave
                for j in range(4):
                    F.put(f"INT_ColFallen_{j}", idrum, coli, u + 0.6 + j * 2.4, 6.5 - j * 2.1, FLOOR + 0.85, (math.pi / 2, 0, math.radians(-40) + r.uniform(-0.05, 0.05)))
                continue
            z = FLOOR
            for j in range(4):
                F.put(f"INT_Col{side:+d}_{k}_Drum{j}", idrum, coli, u, side * 8.0, z, (0, 0, r.uniform(0, 6.28)))
                z += 3.5
            F.put(f"INT_Col{side:+d}_{k}_Cap", cap, coli, u, side * 8.0, z, (0, 0, 0), 0.62)
    # beams over the colonnade
    bm = bmesh.new()
    for side in (-1, 1):
        C.bm_box(bm, 23.0, side * 8.0, FLOOR + 14.0 + 0.9 * 0.62 + 0.4, 26.0, 1.6, 1.4)
    me = C.mesh_from_bm(bm, "MSH_INT_Beams")
    C.set_mats(me, M("M_Marble_Black"))
    F.obj("INT_ColonnadeBeams", me, coli)
    # fallen roof slabs under the holes + snow drifts beneath (moonlight falls here)
    drift = C.proto("MSH_INT_SnowDrift", lambda nm: _drift(nm))
    for i, (u, side) in enumerate(fallen):
        F.put(f"INT_RoofSlabFallen_{i}", slab, coli, u + r.uniform(-1, 1), side * r.uniform(3, 9), FLOOR + 0.4, (r.uniform(0.2, 0.5) * side, r.uniform(-0.3, 0.3), r.uniform(-0.5, 0.5)), (1.0, 0.45, 1.0))
        F.put(f"INT_SnowDrift_{i}", drift, coli, u, side * 5.5, FLOOR, (0, 0, r.uniform(0, 6.28)), (r.uniform(2.2, 3.2), r.uniform(1.6, 2.4), r.uniform(0.5, 0.9)))
    # general snow and ice on the floor (not on the altar dais)
    ice = C.proto("MSH_INT_Ice", lambda nm: _ice(nm))
    for j in range(10):
        u = r.uniform(9, 36); v = r.uniform(-10, 10)
        F.put(f"INT_Ice_{j}", ice, coli, u, v, FLOOR + 0.02, (0, 0, r.uniform(0, 6.28)), (r.uniform(1, 2.6), r.uniform(0.8, 1.6), 1))
    for j in range(6):
        u = r.uniform(9, 40); v = r.choice((-1, 1)) * r.uniform(9.5, 11.5)
        F.put(f"INT_WallDrift_{j}", drift, coli, u, v, FLOOR, (0, 0, 0), (r.uniform(2, 4), 1.0, r.uniform(0.4, 0.8)))

    # --- altar: single black marble block on a round stepped dais (snow-free)
    for k, (rad, h) in enumerate(((6.0, 0.25), (4.8, 0.25), (3.6, 0.25), (2.6, 0.25))):
        me = disc_mesh(f"MSH_INT_Dais{k}", rad, 0.0, h, 48, "M_Marble_Black")
        F.put(f"INT_AltarDais_{k}", me, coli, ROT_C, 0, FLOOR + k * 0.25)
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 1.3, 2.4, 1.1)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.03, segments=2, affect="EDGES")
    me = C.mesh_from_bm(bm, "MSH_INT_Altar")
    C.set_mats(me, M("M_Marble_Black_Smooth"))
    F.put("INT_Altar", me, coli, ROT_C, 0, FLOOR + 1.0)
    # rotunda piers
    pier = C.proto("MSH_INT_Pier", lambda nm: _pier(nm))
    for k in range(8):
        a = math.pi / 8 + k * math.pi / 4
        F.put(f"INT_Pier_{k}", pier, coli, ROT_C + math.cos(a) * 10.4, math.sin(a) * 10.4, FLOOR, (0, 0, a))
    # rubble from the oculus collapse
    rub = C.proto("MSH_INT_Rubble", lambda nm: C.rock_mesh(nm, 0.8, 12, 0.7, 1, 0.3))
    C.set_mats(rub, M("M_Marble_Black"))
    for j in range(14):
        a = r.uniform(0.3, 1.2); rr = r.uniform(5.5, 9.0)
        F.put(f"INT_Rubble_{j:02d}", rub, coli, ROT_C + math.cos(a) * rr, math.sin(a) * rr, FLOOR, (r.uniform(0, 6), r.uniform(0, 6), r.uniform(0, 6)), r.uniform(0.5, 1.6))
    F.put("INT_SnowDrift_Oculus", drift, coli, ROT_C + 6.5, 4.5, FLOOR, (0, 0, 0.8), (3.0, 2.2, 0.8))

    # --- bones of humans and monsters around the steps (canon, ch.13)
    kinds = {k: C.proto(f"MSH_TMP_Bone_{k}", lambda nm, k=k: p_bone(nm, k)) for k in ("long", "skull", "rib", "beast_rib", "beast_skull")}
    n = 0
    for j in range(260):
        u = r.uniform(-30, -5.0) if r.random() < 0.8 else r.uniform(-5, 0)
        v = r.gauss(0, 9)
        if abs(v) > hw + 6:
            continue
        z = 0.0 if u < -11.2 else (FLOOR if u > -4 else (u + 11.2) / 7.2 * FLOOR)
        kind = r.choices(("long", "skull", "rib"), (6, 1, 3))[0]
        F.put(f"TMP_Bone_{n:03d}", kinds[kind], colx, u, v, z + 0.0, (r.uniform(-0.2, 0.2), r.uniform(-0.2, 0.2), r.uniform(0, 6.28)), r.uniform(0.9, 1.3))
        n += 1
    # two fallen monster ribcages (ribs lying on their side, half buried) and skulls, near the steps
    for c_i, (uc, vc, yaw0) in enumerate(((-17.0, -11.0, 0.4), (-22.0, 9.5, -0.9))):
        for j in range(5):
            F.put(f"TMP_BeastRib_{c_i}_{j}", kinds["beast_rib"], colx, uc + math.cos(yaw0) * j * 1.0, vc + math.sin(yaw0) * j * 1.0, -0.6,
                  (r.uniform(1.15, 1.35), r.uniform(-0.15, 0.15), yaw0 + math.pi / 2 + r.uniform(-0.15, 0.15)), 0.85 - j * 0.07)
        F.put(f"TMP_BeastSkull_{c_i}", kinds["beast_skull"], colx, uc - 3.0, vc + 2.0 * (1 if c_i else -1), -0.25, (0.2, 0.15, r.uniform(0, 6.28)), 0.9)
    for j in range(20):
        F.put(f"INT_Bone_{j:02d}", kinds[r.choice(("long", "rib", "skull"))], coli, r.uniform(9, 30), r.uniform(-10, 10), FLOOR, (0, 0, r.uniform(0, 6.28)))
    # invisible guardians: trigger volume only (canon: unseen)
    g = C.empty("TMP_GuardianThreshold", colx, F.w(-8.0, 0, 1.0), "CUBE", 1.0, (0, 0, tf["yaw"]), {"fn_type": "guardian_threshold", "size": [10.0, Wd + 8, 6.0], "note": "unseen guardians - gameplay trigger only"})
    g.scale = (5.0, (Wd + 8) / 2, 3.0)
    return F


def _drift(name):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=8, radius=1.0)
    for v in bm.verts:
        v.co.z = max(v.co.z, 0.0) * 0.5
        v.co *= 1 + 0.15 * noise.noise(v.co * 2.0)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Snow_Dirty"))
    for p in me.polygons:
        p.use_smooth = True
    return me


def _ice(name):
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, radius=1.0, segments=12)
    for v in bm.verts:
        if v.co.length > 0.01:
            v.co *= 0.7 + 0.45 * noise.noise(v.co * 3) + 0.2
    bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=0.05)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Ice"))
    return me


def _pier(name):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 2.6, 2.6, 1.2)
    z = 1.2
    for k in range(5):
        w = 2.2 - (0.15 if k % 2 else 0)
        C.bm_box(bm, 0, 0, z, w, w, 3.0)
        z += 3.0
    C.bm_box(bm, 0, 0, z, 3.0, 3.0, 0.8)
    C.bm_box(bm, 0.4, 0, z + 0.8, 3.6, 3.0, DOME_Z - z - 0.8 + 0.4)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.04, segments=1, affect="EDGES")
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Marble_Black"))
    return me


def build_dome(F, coli, r):
    """Coffered hemispherical dome (stepped rings), broken oculus with a collapsed sector."""
    bm = bmesh.new()
    tiers = 9
    segs = 40
    rings = []
    for t in range(tiers + 1):
        phi = math.radians(4 + 78 * t / tiers)
        for lip in (0, 1):
            if t == tiers and lip:
                break
            rr = DOME_R * math.cos(phi) * (0.965 if lip else 1.0)
            zz = DOME_Z + DOME_R * math.sin(phi) + (0.0 if not lip else 0.12)
            ring = []
            for i in range(segs):
                a = 2 * math.pi * i / segs
                ring.append(bm.verts.new((ROT_C + math.cos(a) * rr, math.sin(a) * rr, zz)))
            rings.append((t, ring))
    for k in range(len(rings) - 1):
        tA, A = rings[k]; tB, B = rings[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            ang = 2 * math.pi * (i + 0.5) / segs
            if tA >= tiers - 3 and 0.35 < ang < 1.15:
                continue  # collapsed sector around the oculus
            bm.faces.new((A[i], B[i], B[j], A[j]))
    # ring entablature the dome sits on
    me = C.mesh_from_bm(bm, "MSH_INT_Dome")
    C.set_mats(me, M("M_Marble_Black"))
    o = F.obj("INT_Dome", me, coli)
    for p in me.polygons:
        p.use_smooth = True
    sol = o.modifiers.new("Solidify", "SOLIDIFY")
    sol.thickness = 1.1
    sol.offset = 1.0
    ring = ring_mesh("MSH_INT_DomeRing", DOME_R - 0.4, DOME_R + 1.4, DOME_Z - 0.9, DOME_Z + 0.5, 48, "M_Marble_Black")
    F.put("INT_DomeRing", ring, coli, ROT_C, 0, 0)


def save_kit():
    """architecture_kit.blend: one instance of every prototype in a grid (orchestrator calls only standalone)."""
    col = C.coll("00_References")
    i = 0
    for me in sorted(bpy.data.meshes, key=lambda m: m.name):
        if me.name.startswith(("MSH_TMP", "MSH_INT", "MSH_CRT", "MSH_STR", "MSH_TRC")):
            C.obj_from_mesh("KIT_" + me.name[4:], me, col, loc=((i % 8) * 8.0, 600 + (i // 8) * 8.0, 0))
            i += 1


def build():
    C.clear_colls(OWN)
    D = C.derived()
    C.height_grid()
    info = build_staircase(D, None)
    build_terrace(D)
    build_courtyard(D)
    build_temple(D)
    tris = 0
    for n in OWN:
        for o in bpy.data.collections[n].all_objects:
            if o.type == "MESH":
                tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    data = {"staircase": info, "triangles": tris,
            "collections": {n: len(bpy.data.collections[n].all_objects) for n in OWN},
            "canon_flags": {"statues": "visual adaptation", "courtyard": "visual adaptation", "dome": "visual adaptation",
                            "columns/pediment/frieze/gates/roof/altar/bones": "canonical (ch.13-14)"}}
    C.save_json("manifests/architecture_assets.json", data)
    C.update_task(AGENT, "built", {"triangles": tris})
    C.log(AGENT, f"architecture built, {tris} tris, stair {info}")
    return data


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
    build()
    if standalone:
        C.save_blend_copy("assets/temple.blend")
        save_kit()
        C.save_blend_copy("assets/architecture_kit.blend")


if __name__ == "__main__":
    main(standalone=True)
