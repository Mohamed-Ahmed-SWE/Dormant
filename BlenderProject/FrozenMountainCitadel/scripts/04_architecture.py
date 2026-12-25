"""AGENT 03/04 - Architecture.
Tier 2: the intermediate combat terrace (26 m) cut into a rock shelf - weathered paving, a stone foundation drum and
buttresses down to the rock, broken perimeter walls, damaged pillars, a checkpoint shrine; the centre kept open.
Staircase: seven flights (~300 steps, 5 m) of chipped stone steps between weathered parapets, landings, one turn.
Tier 3: the circular boss arena (56 m) - concentric carved paving, a low central platform (22 cm, chamfered so dodges
and the boss never catch on it), eight monumental perimeter columns (three broken, their drums fallen), a weathered
balustrade with breaks, irregular ruined walls on the rear arc, braziers, snow drifted against the edge, the hooded
statue on a rock pedestal behind the rear rim. Everything solid stays beyond r 24.2 (>= 75 % of the arena is open).
Destructible variants (fractured column and balustrade) go to 07_Export/Destructible_Variants as separate assets.
Owns: 01_Architecture/*, 07_Export/Destructible_Variants
Every walkable surface also gets an entry in manifests/walk_surfaces.json (used by 07 for collision).
"""
import bpy, bmesh, os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
from mathutils import Vector, Matrix, noise

AGENT = "04_architecture"
OWN = ["01_Architecture/Modular_Ruins", "01_Architecture/Pillars", "01_Architecture/Stairs", "01_Architecture/Walls_Balustrades",
       "01_Architecture/Platforms", "01_Architecture/Bridges", "07_Export/Destructible_Variants"]
OPEN_R = 24.3                # arena: nothing solid inside this radius
WALK = []   # oriented boxes: {"name","c":[x,y,z],"size":[sx,sy,sz],"yaw":rad,"pitch":rad}
SOLID = []  # oriented boxes for blocking geometry


def M(*n):
    return [C.mat(x) for x in n]


def V(*a):
    return Vector(a)


# ---------------------------------------------------------------- prototypes
def p_column(name, h=6.0, r=0.55, broken=False, seed=0):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 1.6, 1.6, 0.45)
    C.bm_cyl(bm, 0, 0, 0.45, r * 1.15, r * 1.05, 0.25, seg=20)
    vb, vt = C.bm_cyl(bm, 0, 0, 0.7, r, r * 0.92, h, seg=20, flute=0.05, flutes=12)
    if broken:
        for i, v in enumerate(vt):
            v.co.z = 0.7 + h * (0.55 + 0.25 * noise.noise(Vector((math.cos(i), math.sin(i), seed)))) - (0.6 if i % 5 < 2 else 0)
    else:
        C.bm_cyl(bm, 0, 0, 0.7 + h, r * 0.92, r * 1.3, 0.4, seg=20)
        C.bm_box(bm, 0, 0, 1.1 + h, 1.5, 1.5, 0.35)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_RoughStone"))
    return me


def p_block(name, sx, sy, sz, mat="M_RoughStone"):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, sx, sy, sz)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.04, segments=1, affect="EDGES")
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M(mat))
    return me


def p_baluster(name):
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 0.36, 0.36, 0.15)
    C.bm_cyl(bm, 0, 0, 0.15, 0.12, 0.17, 0.3, seg=10)
    C.bm_cyl(bm, 0, 0, 0.45, 0.17, 0.1, 0.35, seg=10)
    C.bm_box(bm, 0, 0, 0.8, 0.32, 0.32, 0.1)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_CarvedStone"))
    return me


def p_brazier(name):
    bm = bmesh.new()
    C.bm_cyl(bm, 0, 0, 0, 0.35, 0.25, 0.15, seg=12)
    C.bm_cyl(bm, 0, 0, 0.15, 0.09, 0.09, 1.0, seg=8)
    C.bm_cyl(bm, 0, 0, 1.15, 0.25, 0.55, 0.35, seg=14)
    C.bm_cyl(bm, 0, 0, 1.42, 0.48, 0.45, 0.06, seg=12, mat_index=1)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_RustyIron", "M_Ember"))
    return me


def p_monument_column(name, h=12.0, r=0.85, broken_at=None, seed=0):
    """Monumental fluted column on a stepped plinth; broken_at = height of a jagged break (None = intact with capital)."""
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, 0, 2.6, 2.6, 0.5)
    C.bm_box(bm, 0, 0, 0.5, 2.2, 2.2, 0.35)
    C.bm_cyl(bm, 0, 0, 0.85, r * 1.2, r * 1.08, 0.35, seg=24)
    top = h if broken_at is None else broken_at
    vb, vt = C.bm_cyl(bm, 0, 0, 1.2, r, r * 0.9, top, seg=24, flute=0.06, flutes=16)
    if broken_at is not None:
        for i, v in enumerate(vt):
            v.co.z = 1.2 + top * (0.86 + 0.14 * noise.noise(Vector((math.cos(i * 0.9), math.sin(i * 0.9), seed)))) - (0.5 if i % 6 < 2 else 0)
    else:
        C.bm_cyl(bm, 0, 0, 1.2 + h, r * 0.9, r * 1.35, 0.55, seg=24)
        C.bm_box(bm, 0, 0, 1.75 + h, 2.2, 2.2, 0.45)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_CarvedStone"))
    return me


def p_drum(name, r=0.85, L=1.6):
    """A fallen column drum lying along local X."""
    bm = bmesh.new()
    C.bm_cyl(bm, 0, 0, -L / 2, r * 0.95, r * 0.9, L, seg=20, flute=0.06, flutes=16)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector((0, 0, r * 0.85)), verts=bm.verts)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_CarvedStone"))
    return me


def p_ruin_wall(name, L=3.2, h=3.0, seed=0):
    """A wall fragment with a broken, stepped top (bisected), 0.9 m thick."""
    bm = bmesh.new()
    C.bm_box(bm, 0, 0, -1.0, L, 0.9, h + 1.0)
    r = C.rng(name)
    for k in range(3):
        co = Vector((r.uniform(-L / 2, L / 2), 0, h * r.uniform(0.45, 0.9)))
        nrm = Vector((r.uniform(-0.8, 0.8), r.uniform(-0.2, 0.2), 1.0)).normalized()
        res = bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), dist=1e-4, plane_co=co, plane_no=nrm, clear_outer=True)
        bmesh.ops.holes_fill(bm, edges=[e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)], sides=0)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.03, segments=1, affect="EDGES")
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_RoughStone"))
    return me


def p_platform(name, r=5.0, h=0.22, chamfer=0.7):
    """The low central platform: a flat disc whose edge slopes down over `chamfer` m (no lip to catch a roll)."""
    bm = bmesh.new()
    segs = 64
    bot = [bm.verts.new((math.cos(2 * math.pi * i / segs) * (r + chamfer), math.sin(2 * math.pi * i / segs) * (r + chamfer), -0.3)) for i in range(segs)]
    mid = [bm.verts.new((math.cos(2 * math.pi * i / segs) * (r + chamfer), math.sin(2 * math.pi * i / segs) * (r + chamfer), 0.0)) for i in range(segs)]
    top = [bm.verts.new((math.cos(2 * math.pi * i / segs) * r, math.sin(2 * math.pi * i / segs) * r, h)) for i in range(segs)]
    bm.faces.new(top); bm.faces.new(list(reversed(bot)))
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((bot[i], bot[j], mid[j], mid[i]))
        bm.faces.new((mid[i], mid[j], top[j], top[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_CarvedStone"))
    return me


def snow_drift(name, r0, r1, seed=0, gaps=()):
    """A low drift of snow against the inside of a rim (r0 inner, r1 outer), lumpy, 0.1-0.4 m."""
    bm = bmesh.new()
    segs = 160
    rows = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        if any(_angdiff(a, g) < hw / r1 for g, hw in gaps):
            rows.append(None); continue
        hgt = 0.12 + 0.28 * (0.5 + 0.5 * noise.noise(Vector((math.cos(a) * 3, math.sin(a) * 3, seed))))
        c, s_ = math.cos(a), math.sin(a)
        rows.append([bm.verts.new((c * r0, s_ * r0, -0.02)), bm.verts.new((c * (r0 + (r1 - r0) * 0.55), s_ * (r0 + (r1 - r0) * 0.55), hgt)),
                     bm.verts.new((c * r1, s_ * r1, hgt * 0.8)), bm.verts.new((c * r1, s_ * r1, -0.02))])
    for i in range(segs):
        A, B = rows[i], rows[(i + 1) % segs]
        if A is None or B is None:
            continue
        for q in range(3):
            bm.faces.new((A[q], B[q], B[q + 1], A[q + 1]))
    for f in bm.faces:
        f.smooth = True
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_Snow"))
    return me


def _angdiff(a, b):
    return abs((a - b + math.pi) % (2 * math.pi) - math.pi)


def ring(name, r_in, r_out, z0, z1, segs=72, mat="M_CarvedStone", gaps=()):
    """Closed ring section; gaps = [(angle, half_width_m)] leave openings (ends capped)."""
    bm = bmesh.new()
    def skip(a):
        return any(_angdiff(a, g) < hw / r_out for g, hw in gaps)
    for i in range(segs):
        a0 = 2 * math.pi * i / segs; a1 = 2 * math.pi * (i + 1) / segs
        if skip((a0 + a1) / 2):
            continue
        vs = []
        for (rr, zz) in ((r_in, z0), (r_out, z0), (r_out, z1), (r_in, z1)):
            vs.append((bm.verts.new((math.cos(a0) * rr, math.sin(a0) * rr, zz)), bm.verts.new((math.cos(a1) * rr, math.sin(a1) * rr, zz))))
        for k in range(4):
            A, B = vs[k], vs[(k + 1) % 4]
            bm.faces.new((A[0], A[1], B[1], B[0]))
        bm.faces.new([v[0] for v in vs]); bm.faces.new([v[1] for v in vs])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M(mat))
    return me


def disc(name, r, z0, z1, segs=72, mat="M_Paving"):
    bm = bmesh.new()
    bot = [bm.verts.new((math.cos(2 * math.pi * i / segs) * r, math.sin(2 * math.pi * i / segs) * r, z0)) for i in range(segs)]
    top = [bm.verts.new((v.co.x, v.co.y, z1)) for v in bot]
    bm.faces.new(top); bm.faces.new(list(reversed(bot)))
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((bot[i], bot[j], top[j], top[i]))
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M(mat))
    return me


def carved_pattern(name, radii, spokes, r_max, mat="M_CarvedStone"):
    """Engraved rings and spokes (raised 3 cm, no emission)."""
    bm = bmesh.new()
    for rr in radii:
        segs = 64
        rows = []
        for (r_, zz) in ((rr - 0.12, 0), (rr + 0.12, 0), (rr + 0.12, 0.035), (rr - 0.12, 0.035)):
            rows.append([bm.verts.new((math.cos(2 * math.pi * i / segs) * r_, math.sin(2 * math.pi * i / segs) * r_, zz)) for i in range(segs)])
        for k in range(4):
            A, B = rows[k], rows[(k + 1) % 4]
            for i in range(segs):
                j = (i + 1) % segs
                bm.faces.new((A[i], A[j], B[j], B[i]))
    for s in range(spokes):
        a = 2 * math.pi * s / spokes
        mid = (radii[0] + r_max) / 2
        C.bm_box(bm, math.cos(a) * mid, math.sin(a) * mid, 0, r_max - radii[0], 0.22, 0.035, rot_z=a)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M(mat))
    return me


def arch(name, span=4.0, h=5.0, broken=False, seed=0):
    bm = bmesh.new()
    for sx in (-span / 2 - 0.5, span / 2 + 0.5):
        C.bm_box(bm, sx, 0, 0, 1.0, 1.1, h)
    n = 11
    R = span / 2 + 0.5
    for k in range(n):
        if broken and k > n * 0.55:
            break
        a0 = math.pi * k / n; a1 = math.pi * (k + 1) / n
        am = (a0 + a1) / 2
        cx, cz = math.cos(am) * R, h + math.sin(am) * R * 0.9
        f = C.bm_box(bm, 0, 0, 0, R * (a1 - a0) * 1.05, 1.1, 0.95)
        vs = list({v for face in f for v in face.verts})
        bmesh.ops.transform(bm, matrix=Matrix.Translation((cx, 0, cz - 0.45)) @ Matrix.Rotation(-(am - math.pi / 2), 4, "Y"), verts=vs)
    me = C.mesh_from_bm(bm, name)
    C.set_mats(me, M("M_RoughStone"))
    return me


def place(name, me, col, x, y, z, yaw=0.0, s=1.0, rot=None):
    return C.inst(name, me, col, (x, y, z), rot if rot else (0, 0, yaw), s)


def solid(name, c, size, yaw=0.0, pitch=0.0):
    SOLID.append({"name": name, "c": [float(v) for v in c], "size": [float(v) for v in size], "yaw": float(yaw), "pitch": float(pitch)})


def walk(name, c, size, yaw=0.0, pitch=0.0):
    WALK.append({"name": name, "c": [float(v) for v in c], "size": [float(v) for v in size], "yaw": float(yaw), "pitch": float(pitch)})


# ---------------------------------------------------------------- outpost
def build_outpost(st):
    """Tier 2: the intermediate combat terrace, cut into the shelf, its downhill side carried by a foundation drum."""
    o = st["outpost"]
    cx, cy = o["c"]; z = o["z"]; R = o["r"]
    plat = C.coll("01_Architecture/Platforms")
    ruins = C.coll("01_Architecture/Modular_Ruins")
    pil = C.coll("01_Architecture/Pillars")
    walls = C.coll("01_Architecture/Walls_Balustrades")
    r = C.rng("terrace")
    C.obj_from_mesh("ARC_Terrace_Floor", disc("MSH_ARC_TerraceFloor", R, -3.0, 0.08, 72, "M_Paving"), plat, loc=(cx, cy, z))
    C.obj_from_mesh("ARC_Terrace_Rings", carved_pattern("MSH_ARC_TerraceRings", [3.0, 7.0, 10.5], 12, 11.5), plat, loc=(cx, cy, z + 0.08))
    tr = st["trail"]
    trail_ang = math.atan2(tr[-1][1] - cy, tr[-1][0] - cx)
    F0 = st["stairs"]["flights"][0]
    stair_ang = math.atan2(F0["p0"][1] - cy, F0["p0"][0] - cx)
    W = st["stairs"]["width"]
    gaps = ((trail_ang, 3.2), (stair_ang, W / 2 + 0.7))
    # foundation: a stone drum down to the rock, with buttresses where the ground falls away
    C.obj_from_mesh("ARC_Terrace_Foundation", ring("MSH_ARC_TerraceFoundation", R - 0.4, R + 0.6, -16.0, 0.25, 72, "M_RoughStone", gaps=gaps), plat, loc=(cx, cy, z))
    but = C.proto("MSH_ARC_Buttress", lambda n: p_block(n, 1.4, 1.8, 15.0))
    nb = 0
    for i in range(16):
        a = 2 * math.pi * i / 16
        if any(_angdiff(a, g) < (hw + 1.5) / R for g, hw in gaps):
            continue
        x, y = cx + math.cos(a) * (R + 1.2), cy + math.sin(a) * (R + 1.2)
        if C.ground(x + math.cos(a) * 1.5, y + math.sin(a) * 1.5) < z - 2.5:
            place(f"ARC_Terrace_Buttress_{nb}", but, plat, x, y, z - 15.2, rot=(0, 0, a))
            nb += 1
    walk("WALK_Terrace", (cx, cy, z - 0.42), (R * 1.41, R * 1.41, 1.0))
    # broken perimeter wall: blocks of varying height, gaps, never across the two entries
    blk = C.proto("MSH_ARC_WallBlock", lambda n: p_block(n, 1.9, 0.6, 1.0))
    k = 0
    for i in range(34):
        a = 2 * math.pi * i / 34
        if any(_angdiff(a, g) < (hw + 0.8) / R for g, hw in gaps):
            continue
        if r.random() < 0.3:
            continue
        h = 1.1 if r.random() > 0.35 else r.uniform(0.3, 0.7)
        place(f"ARC_TerraceWall_{k:02d}", blk, walls, cx + math.cos(a) * (R - 0.15), cy + math.sin(a) * (R - 0.15), z + 0.25,
              rot=(0, r.uniform(-0.04, 0.04), a + math.pi / 2), s=(1, 1, h))
        k += 1
    for i in range(36):                     # the edge is always blocked (except the entries), whatever the wall looks like
        a = 2 * math.pi * (i + 0.5) / 36
        if any(_angdiff(a, g) < (hw + 0.3) / R for g, hw in gaps):
            continue
        solid(f"SOL_TerraceEdge_{i:02d}", (cx + math.cos(a) * (R + 0.1), cy + math.sin(a) * (R + 0.1), z + 1.0),
              (2 * math.pi * R / 36 + 0.2, 0.6, 2.2), a + math.pi / 2)
    # damaged pillars on the rim, sparse debris
    colm = C.proto("MSH_ARC_ColumnBroken", lambda n: p_column(n, 5.0, 0.5, True, 1))
    pa = [a for a in (stair_ang + 0.75, stair_ang - 0.75, trail_ang + 1.2, trail_ang - 1.2)]
    for k2, a in enumerate(pa):
        x, y = cx + math.cos(a) * (R - 1.1), cy + math.sin(a) * (R - 1.1)
        place(f"ARC_TerracePillar_{k2}", colm, pil, x, y, z + 0.08, r.uniform(0, 6))
        solid(f"SOL_TerracePillar_{k2}", (x, y, z + 2.0), (1.4, 1.4, 4.0))
    rub = C.proto("MSH_ARC_Rubble", lambda n: p_block(n, 0.7, 0.5, 0.35))
    for k2 in range(10):
        a = r.uniform(0, 2 * math.pi)
        if any(_angdiff(a, g) < 0.5 for g, _ in gaps):
            continue
        rr = R - r.uniform(0.6, 1.8)
        place(f"ARC_TerraceRubble_{k2}", rub, ruins, cx + math.cos(a) * rr, cy + math.sin(a) * rr, z + 0.08,
              rot=(r.uniform(-0.3, 0.3), r.uniform(-0.3, 0.3), r.uniform(0, 6)), s=r.uniform(0.6, 1.3))
    # checkpoint: a small shrine with a brazier on the uphill rim (the resting place)
    a_up = max((2 * math.pi * i / 72 for i in range(72)), key=lambda a: min(_angdiff(a, trail_ang), _angdiff(a, stair_ang)) + 0.001 * C.ground(cx + math.cos(a) * (R + 4), cy + math.sin(a) * (R + 4)))
    sx_, sy_ = cx + math.cos(a_up) * (R - 1.6), cy + math.sin(a_up) * (R - 1.6)
    shrine = C.proto("MSH_ARC_Shrine", lambda n: p_block(n, 1.6, 1.2, 1.0, "M_CarvedStone"))
    place("ARC_TerraceShrine", shrine, ruins, sx_, sy_, z + 0.08, a_up + math.pi / 2)
    brz = C.proto("MSH_ARC_Brazier", p_brazier)
    place("ARC_TerraceShrineBrazier", brz, ruins, sx_, sy_, z + 1.08, s=0.75)
    C.empty("FIRE_TerraceShrine_Brazier", ruins, (sx_, sy_, z + 2.2), "SPHERE", 0.3, props={"fn_fire": "brazier"})
    solid("SOL_TerraceShrine", (sx_, sy_, z + 1.0), (1.8, 1.4, 2.0), a_up + math.pi / 2)
    C.empty("ANCHOR_TerraceCheckpoint", ruins, (cx + math.cos(a_up) * (R - 3.5), cy + math.sin(a_up) * (R - 3.5), z + 0.1), "ARROWS", 0.6)
    for k2, a in enumerate((trail_ang + 0.42, trail_ang - 0.42, stair_ang + 0.5, stair_ang - 0.5)):
        x, y = cx + math.cos(a) * (R - 1.4), cy + math.sin(a) * (R - 1.4)
        place(f"ARC_TerraceBrazier_{k2}", brz, ruins, x, y, z + 0.08)
        C.empty(f"FIRE_TerraceBrazier_{k2}", ruins, (x, y, z + 1.55), "SPHERE", 0.3, props={"fn_fire": "brazier"})
        solid(f"SOL_TerraceBrazier_{k2}", (x, y, z + 0.8), (0.9, 0.9, 1.6))


# ---------------------------------------------------------------- stairs
WALL_T, WALL_H = 0.55, 0.95       # stair walls: thickness, height above the step nosings


def _prism(bm, xs, y0, y1, ztop, zbot, mat_index):
    """Box-like prism along local X whose top / bottom follow ztop(x), zbot(x) (linear between xs[0], xs[1])."""
    vs = []
    for x in xs:
        for y in (y0, y1):
            vs.append(bm.verts.new((x, y, zbot(x)))); vs.append(bm.verts.new((x, y, ztop(x))))
    # vs index: x0: (y0,b)0 (y0,t)1 (y1,b)2 (y1,t)3 ; x1: +4
    for q in ((0, 4, 5, 1), (2, 3, 7, 6), (1, 5, 7, 3), (0, 2, 6, 4), (0, 1, 3, 2), (4, 6, 7, 5)):
        f_ = bm.faces.new([vs[i] for i in q]); f_.material_index = mat_index


def _box(bm, cx, cy, cz0, sx, sy, sz, mat_index, bevel=0.0):
    faces = C.bm_box(bm, cx, cy, cz0, sx, sy, sz)
    for f_ in faces:
        f_.material_index = mat_index
    return faces


def build_flight(name, f, W):
    """Stone stair flight: each step two bevelled stone blocks, a solid body beneath, low walls with coping on both
    sides, newel posts at both ends. Local frame: X up the flight, Y across, Z up, origin = bottom edge centre."""
    col = C.coll("01_Architecture/Stairs")
    p0 = Vector((f["p0"][0], f["p0"][1], f["z0"]))
    d = Vector((f["dir"][0], f["dir"][1], 0)).normalized()
    yaw = math.atan2(d.y, d.x)
    n = f["n"]
    run = C.LY.STEP_RUN; rise = C.LY.STEP_RISE
    L = n * run; Hh = n * rise; k = rise / run
    r = C.rng(name)
    # steps: 0 = carved stone treads
    bm = bmesh.new()
    for i in range(n):
        ztop = (i + 1) * rise
        split = r.uniform(-0.9, 0.9)
        for (ya, yb) in ((-W / 2, split), (split, W / 2)):
            worn = r.random()
            dz = -r.uniform(0.02, 0.045) if worn < 0.07 else r.uniform(-0.006, 0.006)      # sunken / worn stones
            fz = C.bm_box(bm, i * run + run / 2 + 0.02, (ya + yb) / 2, ztop - 0.45 + dz, run + 0.05 - (0.06 if worn > 0.97 else 0), (yb - ya) - 0.012, 0.45)
            for f_ in fz:
                f_.material_index = 0
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.018, segments=1, affect="EDGES")
    # body under the steps: 1 = rough stone
    _prism(bm, (0.0, L), -W / 2, W / 2, lambda x: x * k - 0.44, lambda x: x * k - 3.2, 1)
    # walls (1) + coping (2) + newel posts (2)
    for side in (-1, 1):
        yi, yo = side * W / 2, side * (W / 2 + WALL_T)
        y0, y1 = min(yi, yo), max(yi, yo)
        _prism(bm, (-0.2, L + 0.2), y0, y1, lambda x: x * k + WALL_H, lambda x: x * k - 3.0, 1)
        xs_ = [-0.2] + [x_ for x_ in [1.6 * q for q in range(1, int(L / 1.6) + 1)] if x_ < L] + [L + 0.2]
        for q in range(len(xs_) - 1):                          # weathered coping: segments, a few missing
            if r.random() < 0.09 and 0 < q < len(xs_) - 2:
                continue
            _prism(bm, (xs_[q] + 0.02, xs_[q + 1] - 0.02), y0 - 0.07, y1 + 0.07, lambda x: x * k + WALL_H + 0.14, lambda x: x * k + WALL_H, 2)
        yc = side * (W / 2 + WALL_T / 2)
        for xe, ze in ((-0.15, 0.0), (L + 0.15, Hh)):
            _box(bm, xe, yc, ze - 1.0, 0.85, 0.85, 2.55, 2)
            _box(bm, xe, yc, ze + 1.55, 1.0, 1.0, 0.18, 2)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = C.mesh_from_bm(bm, f"MSH_ARC_{name}")
    C.set_mats(me, M("M_CarvedStone", "M_RoughStone", "M_CarvedStone"))
    C.obj_from_mesh(f"ARC_{name}", me, col, loc=p0, rot=(0, 0, yaw))
    # walk ramp through the step nosings: its top runs exactly from floor z0 to floor z1
    pitch = math.atan2(Hh, L)
    mid = p0 + d * (L / 2) + Vector((0, 0, Hh / 2))
    up = Vector((-math.sin(pitch) * d.x, -math.sin(pitch) * d.y, math.cos(pitch)))       # ramp normal
    walk(f"WALK_{name}", mid - up * 0.25, (math.hypot(L, Hh), W, 0.5), yaw, pitch)       # top face exactly on the nosing line
    for side in (-1, 1):
        sc = mid + Vector((-d.y, d.x, 0)) * side * (W / 2 + WALL_T / 2) + Vector((0, 0, 0.6))
        solid(f"SOL_{name}_Wall{side:+d}", sc, (math.hypot(L, Hh) + 0.4, WALL_T, 2.2), yaw, pitch)
    return p0, d, L


def build_landing_straight(name, Ld, W):
    col = C.coll("01_Architecture/Stairs")
    c = Vector((Ld["c"][0], Ld["c"][1], Ld["z"])); d = Vector((Ld["dir_in"][0], Ld["dir_in"][1], 0)).normalized()
    yaw = math.atan2(d.y, d.x); Ll = Ld["len"]
    bm = bmesh.new()
    _box(bm, 0, 0, -3.0, Ll + 0.1, W + 0.02, 3.0, 0)
    for side in (-1, 1):
        yc = side * (W / 2 + WALL_T / 2)
        _box(bm, 0, yc, -3.0, Ll + 0.1, WALL_T, 3.0 + WALL_H, 1)
        _box(bm, 0, yc, WALL_H, Ll + 0.1, WALL_T + 0.14, 0.14, 2)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = C.mesh_from_bm(bm, f"MSH_ARC_{name}")
    C.set_mats(me, M("M_Paving", "M_RoughStone", "M_CarvedStone"))
    C.obj_from_mesh(f"ARC_{name}", me, col, loc=c, rot=(0, 0, yaw))
    walk(f"WALK_{name}", c - Vector((0, 0, 0.5)), (Ll + 0.02, W + 0.4, 1.0), yaw)
    for side in (-1, 1):
        solid(f"SOL_{name}_Wall{side:+d}", c + Vector((-d.y, d.x, 0)) * side * (W / 2 + WALL_T / 2) + Vector((0, 0, 0.6)), (Ll + 0.4, WALL_T, 2.2), yaw)


def build_landing_turn(name, Ld, W):
    col = C.coll("01_Architecture/Stairs")
    c = Vector((Ld["c"][0], Ld["c"][1], Ld["z"]))
    din = Vector((Ld["dir_in"][0], Ld["dir_in"][1], 0)).normalized(); dout = Vector((Ld["dir_out"][0], Ld["dir_out"][1], 0)).normalized()
    R = Ld["radius"]; reach = Ld["reach"]
    a_in = math.atan2(-din.y, -din.x); a_out = math.atan2(dout.y, dout.x)
    plat = disc(f"MSH_ARC_{name}Floor", R, -3.0, 0.0, 40, "M_Paving")
    # cut the floor flush with the end of the incoming ramp: no 1 m lip over the top steps
    import bmesh
    bm = bmesh.new(); bm.from_mesh(plat)
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(-din * reach), plane_no=din, clear_inner=True)
    edges = [e for e in bm.edges if e.is_boundary]
    if edges:
        bmesh.ops.holes_fill(bm, edges=edges)
    bm.to_mesh(plat); bm.free(); plat.update()
    C.obj_from_mesh(f"ARC_{name}_Floor", plat, col, loc=c)
    hw = W / 2 + WALL_T + 0.05
    wall = ring(f"MSH_ARC_{name}Wall", R - WALL_T, R, -3.0, WALL_H, 40, "M_RoughStone", gaps=((a_in, hw * 1.25), (a_out, hw * 1.25)))
    C.obj_from_mesh(f"ARC_{name}_Wall", wall, col, loc=c)
    cop = ring(f"MSH_ARC_{name}Coping", R - WALL_T - 0.07, R + 0.07, WALL_H, WALL_H + 0.14, 40, "M_CarvedStone", gaps=((a_in, hw * 1.25), (a_out, hw * 1.25)))
    C.obj_from_mesh(f"ARC_{name}_Coping", cop, col, loc=c)
    for k, dd in enumerate((din, dout, (din + dout).normalized())):
        # in / out boxes end exactly where the ramps end; the middle box stays inside that circle (never a lip over a ramp)
        if k == 1:      # the out box only reaches forward: behind the centre it would hang over the incoming ramp
            walk(f"WALK_{name}_{k}", c + dd * (reach / 2) - Vector((0, 0, 0.5)), (reach + 0.02, W + 0.6, 1.0), math.atan2(dd.y, dd.x))
            continue
        walk(f"WALK_{name}_{k}", c - Vector((0, 0, 0.5)), (2 * reach + 0.02 if k < 2 else 2 * reach * 0.7, W + 0.6 if k < 2 else 2 * reach * 0.7, 1.0), math.atan2(dd.y, dd.x))
    for i in range(16):
        a = 2 * math.pi * (i + 0.5) / 16
        if _angdiff(a, a_in) < hw * 1.25 / R + 0.12 or _angdiff(a, a_out) < hw * 1.25 / R + 0.12:
            continue
        solid(f"SOL_{name}_Ring{i:02d}", c + Vector((math.cos(a), math.sin(a), 0)) * (R - WALL_T / 2) + Vector((0, 0, 0.6)), (2 * math.pi * R / 16 + 0.15, WALL_T, 2.2), a + math.pi / 2)
    # two braziers on the outer side of the turn, clear of the path
    outer = -(dout - din).normalized() if (dout - din).length > 1e-3 else Vector((-din.y, din.x, 0))
    bis = (-din + dout).normalized()
    ao = math.atan2(-bis.y, -bis.x)
    brz = C.proto("MSH_ARC_Brazier", p_brazier)
    for k, off in enumerate((-0.55, 0.55)):
        x, y = c.x + math.cos(ao + off) * (R - 1.25), c.y + math.sin(ao + off) * (R - 1.25)
        place(f"ARC_{name}_Brazier_{k}", brz, col, x, y, c.z)
        C.empty(f"FIRE_{name}_Brazier_{k}", col, (x, y, c.z + 1.55), "SPHERE", 0.3, props={"fn_fire": "brazier"})
        solid(f"SOL_{name}_Brazier_{k}", (x, y, c.z + 0.8), (0.9, 0.9, 1.6))


def build_stairs(st):
    S = st["stairs"]
    W = S["width"]
    for i, f in enumerate(S["flights"]):
        build_flight(f"StairFlight_{i}", f, W)
    for i, Ld in enumerate(S["landings"]):
        if Ld["kind"] == "straight":
            build_landing_straight(f"StairLanding_{i}", Ld, W)
        else:
            build_landing_turn(f"StairTurn_{i}", Ld, W)


# ---------------------------------------------------------------- summit sanctuary
def build_summit(st):
    """Tier 3: the circular boss arena."""
    s = st["summit"]
    cx, cy = s["c"]; z = s["z"]; AR = s["arena_r"]
    plat = C.coll("01_Architecture/Platforms")
    ruins = C.coll("01_Architecture/Modular_Ruins")
    pil = C.coll("01_Architecture/Pillars")
    walls = C.coll("01_Architecture/Walls_Balustrades")
    r = C.rng("arena")
    B = st["stairs"]["flights"][-1]
    entry = math.atan2(B["p1"][1] - cy, B["p1"][0] - cx)
    back = entry + math.pi
    egap = ((entry, 3.6),)
    # floor, concentric carved rings and spokes, the low central platform
    C.obj_from_mesh("ARC_Arena_Floor", disc("MSH_ARC_ArenaFloor", AR + 0.6, -1.0, 0.1, 128, "M_Paving"), plat, loc=(cx, cy, z))
    C.obj_from_mesh("ARC_Arena_Rings", carved_pattern("MSH_ARC_ArenaRings", [6.2, 10.0, 15.0, 20.0, OPEN_R], 16, OPEN_R - 0.5), plat, loc=(cx, cy, z + 0.1))
    C.obj_from_mesh("ARC_Arena_Platform", p_platform("MSH_ARC_ArenaPlatform", s["altar_r"], 0.22, 0.7), plat, loc=(cx, cy, z + 0.1))
    C.obj_from_mesh("ARC_Arena_PlatformRing", carved_pattern("MSH_ARC_PlatformRing", [2.0, 4.0], 8, 4.6), plat, loc=(cx, cy, z + 0.32))
    walk("WALK_Arena", (cx, cy, z - 0.4), (AR * 1.41, AR * 1.41, 1.0))
    walk("WALK_ArenaPlatform", (cx, cy, z + 0.32 - 0.25), (s["altar_r"] * 1.41, s["altar_r"] * 1.41, 0.5))
    # snow drifted against the rim
    C.obj_from_mesh("ARC_Arena_SnowDrift", snow_drift("MSH_ARC_ArenaDrift", AR - 1.4, AR + 0.2, 3, egap), plat, loc=(cx, cy, z + 0.1))
    # weathered balustrade: breaks and missing runs (the edge stays blocked everywhere but the entry)
    bal = C.proto("MSH_ARC_Baluster", p_baluster)
    rail = C.proto("MSH_ARC_Rail", lambda n: p_block(n, 1.15, 0.42, 0.16, "M_CarvedStone"))
    rub = C.proto("MSH_ARC_Rubble", lambda n: p_block(n, 0.7, 0.5, 0.35))
    NB = 150
    k = 0
    missing = [r.uniform(0, 2 * math.pi) for _ in range(5)]
    for i in range(NB):
        a = 2 * math.pi * i / NB
        if _angdiff(a, entry) < 3.6 / (AR + 0.4):
            continue
        x, y = cx + math.cos(a) * (AR + 0.4), cy + math.sin(a) * (AR + 0.4)
        if any(_angdiff(a, m) < 0.05 for m in missing):
            if r.random() < 0.6:
                place(f"ARC_BalRubble_{k:03d}", rub, ruins, x + r.uniform(-0.6, 0.6), y + r.uniform(-0.6, 0.6), z + 0.1,
                      rot=(r.uniform(-0.4, 0.4), r.uniform(-0.4, 0.4), r.uniform(0, 6)), s=r.uniform(0.5, 1.1))
            k += 1
            continue
        if r.random() < 0.06:
            continue
        place(f"ARC_Baluster_{k:03d}", bal, walls, x, y, z + 0.1, a)
        if r.random() > 0.12:
            am = a + math.pi / NB
            place(f"ARC_Rail_{k:03d}", rail, walls, cx + math.cos(am) * (AR + 0.4), cy + math.sin(am) * (AR + 0.4), z + 0.98, am + math.pi / 2)
        k += 1
    for i in range(48):
        a = 2 * math.pi * (i + 0.5) / 48
        if _angdiff(a, entry) < 3.4 / (AR + 0.4):
            continue
        solid(f"SOL_Balustrade_{i:02d}", (cx + math.cos(a) * (AR + 0.6), cy + math.sin(a) * (AR + 0.6), z + 1.1), (2 * math.pi * (AR + 0.6) / 48 + 0.15, 0.6, 2.4), a + math.pi / 2)
    # eight monumental perimeter columns (the entry falls between two), three broken with their drums fallen inward-tangent
    CR = 25.8
    intact = C.proto("MSH_ARC_MonumentColumn", lambda n: p_monument_column(n, 12.0, 0.85, None))
    brk = [C.proto(f"MSH_ARC_MonumentColumnBroken{q}", lambda n, q=q: p_monument_column(n, 12.0, 0.85, [3.8, 6.5, 2.4][q], q)) for q in range(3)]
    drum = C.proto("MSH_ARC_Drum", lambda n: p_drum(n, 0.85, 1.6))
    broken_slots = {1: 0, 4: 1, 6: 2}
    for i in range(8):
        a = entry + 2 * math.pi * (i + 0.5) / 8
        x, y = cx + math.cos(a) * CR, cy + math.sin(a) * CR
        me = brk[broken_slots[i]] if i in broken_slots else intact
        place(f"ARC_ArenaColumn_{i}", me, pil, x, y, z + 0.1, a + r.uniform(-0.1, 0.1))
        solid(f"SOL_ArenaColumn_{i}", (x, y, z + 3.0), (2.6, 2.6, 6.0), a)
        if i in broken_slots:
            tang = a + math.pi / 2 * (1 if i % 2 else -1)
            for q in range(3):
                d = 2.4 + q * 1.75
                dx, dy = x + math.cos(tang) * d, y + math.sin(tang) * d
                dr = math.hypot(dx - cx, dy - cy)
                if dr < OPEN_R + 0.9:                 # keep the fallen drums out of the open combat circle
                    dx, dy = cx + (dx - cx) * (OPEN_R + 0.9) / dr, cy + (dy - cy) * (OPEN_R + 0.9) / dr
                place(f"ARC_ArenaDrum_{i}_{q}", drum, ruins, dx, dy, z + 0.1, rot=(r.uniform(-0.05, 0.05), 0, tang + r.uniform(-0.35, 0.35)))
                solid(f"SOL_ArenaDrum_{i}_{q}", (dx, dy, z + 0.85), (1.6, 1.7, 1.7), tang)
    # irregular ruined walls on the rear arc, outside the balustrade, on the plateau's edge
    for q in range(7):
        a = back + (q - 3) * 0.26 + r.uniform(-0.06, 0.06)
        rr = AR + r.uniform(1.6, 2.4)
        me = C.proto(f"MSH_ARC_RuinWall{q % 4}", lambda n, q=q: p_ruin_wall(n, r.uniform(2.6, 4.2), r.uniform(1.8, 4.2), q))
        x, y = cx + math.cos(a) * rr, cy + math.sin(a) * rr
        place(f"ARC_ArenaRuinWall_{q}", me, ruins, x, y, z + 0.05, rot=(0, r.uniform(-0.05, 0.05), a + math.pi / 2 + r.uniform(-0.15, 0.15)))
    # braziers between the columns, just inside the balustrade
    brz = C.proto("MSH_ARC_Brazier", p_brazier)
    for i in range(6):
        a = entry + 2 * math.pi * (i + 0.5) / 6 + 0.26
        x, y = cx + math.cos(a) * (AR - 1.5), cy + math.sin(a) * (AR - 1.5)
        place(f"ARC_ArenaBrazier_{i}", brz, ruins, x, y, z + 0.1)
        C.empty(f"FIRE_ArenaBrazier_{i}", ruins, (x, y, z + 1.6), "SPHERE", 0.3, props={"fn_fire": "brazier"})
        solid(f"SOL_ArenaBrazier_{i}", (x, y, z + 0.8), (0.9, 0.9, 1.6))
    # the hooded statue: on a rock pedestal rising from the cliff behind the rear rim, facing the arena
    statue = C.import_model("gothic_statue")
    px, py = cx + math.cos(back) * (AR + 5.0), cy + math.sin(back) * (AR + 5.0)
    ped = C.proto("MSH_ARC_StatuePedestal", lambda n: p_block(n, 4.2, 4.2, 14.0, "M_CarvedStone"))
    place("ARC_StatuePedestal", ped, ruins, px, py, z - 12.5, back)
    if statue:
        me = statue[0]
        if len(me.materials) == 0:
            me.materials.append(C.load_module("05_materials").model_material("gothic_statue", 0.35, (0.62, 0.63, 0.68)))
        sc = 9.0 / max(0.3, me.get("fn_height", 2.0))
        place("ARC_HoodedStatue", me, ruins, px, py, z + 1.5, back + math.pi / 2, sc)
    C.empty("ANCHOR_ArenaEntrance", ruins, (B["p1"][0], B["p1"][1], z + 0.1), "ARROWS", 0.8)
    C.empty("ANCHOR_BossSpawn", ruins, (cx, cy, z + 0.32), "ARROWS", 1.0)


def build_variants():
    """Destructible variants as separate assets (not placed): a fractured monumental column and a balustrade section,
    each as loose chunks under one empty, far below the map."""
    col = C.coll("07_Export/Destructible_Variants")
    root = C.empty("VAR_DestructibleColumn", col, (0, 0, -600), "PLAIN_AXES", 1.0)
    r = C.rng("variants")
    cuts = [1.2, 3.6, 6.2, 8.9, 11.0, 13.2]
    for q in range(len(cuts) - 1):
        bm = bmesh.new()
        C.bm_cyl(bm, 0, 0, cuts[q], 0.85, 0.85, cuts[q + 1] - cuts[q], seg=24, flute=0.06, flutes=16)
        me = C.mesh_from_bm(bm, f"MSH_VAR_ColumnChunk{q}")
        C.set_mats(me, M("M_CarvedStone"))
        o = C.obj_from_mesh(f"VAR_DestructibleColumn_Chunk{q}", me, col)
        o.parent = root
        o.location = (0, 0, 0)
    base = C.obj_from_mesh("VAR_DestructibleColumn_Base", C.proto("MSH_ARC_MonumentColumnBroken2", lambda n: p_monument_column(n, 12.0, 0.85, 0.2, 2)), col)
    base.parent = root
    root2 = C.empty("VAR_DestructibleBalustrade", col, (10, 0, -600), "PLAIN_AXES", 1.0)
    bal = C.proto("MSH_ARC_Baluster", p_baluster)
    for q in range(5):
        o = C.inst(f"VAR_DestructibleBalustrade_Baluster{q}", bal, col, (q * 0.8 - 1.6, 0, 0))
        o.parent = root2
    rail = C.proto("MSH_ARC_Rail", lambda n: p_block(n, 1.15, 0.42, 0.16, "M_CarvedStone"))
    for q in range(3):
        o = C.inst(f"VAR_DestructibleBalustrade_Rail{q}", rail, col, (q * 1.2 - 1.2, 0, 0.88))
        o.parent = root2


def map_bounds():
    """Invisible walls just inside the map edge: the outer ring is scenery, not play space."""
    h = C.LY.HALF - 0.6
    for nm, c, yaw in (("N", (0, h, 100), 0.0), ("S", (0, -h, 100), 0.0), ("E", (h, 0, 100), math.pi / 2), ("W", (-h, 0, 100), math.pi / 2)):
        solid(f"SOL_MapBound_{nm}", c, (2 * C.LY.HALF, 1.0, 320.0), yaw)


def build():
    C.clear_colls(OWN)
    WALK.clear(); SOLID.clear()
    st = C.layout_state()
    build_outpost(st)
    build_stairs(st)
    build_summit(st)
    build_variants()
    map_bounds()
    C.save_json("manifests/walk_surfaces.json", {"walk": WALK, "solid": SOLID,
                "note": "oriented boxes in Blender space: c=center, size=(along yaw, across, thickness), yaw about Z, then pitch about the local Y (positive = rising along +X)"})
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.collections["01_Architecture"].all_objects if o.type == "MESH")
    C.update_task(AGENT, "built", {"triangles": tris, "walk": len(WALK), "solid": len(SOLID)})
    C.log(AGENT, f"architecture built {tris} tris, walk {len(WALK)}, solid {len(SOLID)}")
    return tris


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
    build()
    if standalone:
        C.save_blend_copy("assets/architecture.blend")


if __name__ == "__main__":
    main()
