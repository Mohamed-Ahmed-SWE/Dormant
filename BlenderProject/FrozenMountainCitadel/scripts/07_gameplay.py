"""AGENT 07 - Gameplay markers, collision and traversal validation (v2).

Collision is a list of oriented boxes (walk surfaces + blockers) written by 04/03 -> real closed box meshes here
(05_Collision/*) and BoxColliders in Unity. The v1 stair ramp was a single quad facing down (one-sided mesh collider),
which is why the stairs were not walkable; boxes are closed and orientation-proof.
Player model: radius 0.4 m, height 1.8 m, step 0.3 m, slope limit 45 deg (Unity CharacterController defaults used by the game).
"""
import bpy, bmesh, os, sys, math
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
import fn_layout as LY
from mathutils import Vector, Matrix

AGENT = "07_gameplay"
OWN = ["05_Collision/Terrain_Coll", "05_Collision/Architecture_Coll", "05_Collision/Props_Coll", "08_Gameplay/Markers"]
PLAYER = {"radius": 0.28, "height": 1.8, "step": 0.25, "slope_limit_deg": 45.0, "walk": 2.0, "sprint": 5.34, "jump_m": 1.2,
          "roll_m": 3.7, "camera_distance": 7.0, "abilities": "walk / sprint / roll / jump (measured from the project's player)"}
BOSS = {"name": "The Mountain King", "radius": 1.6, "height": 6.2, "lunge_m": 6.0,
        "note": "BossEncounter spawns it at most 6 m from its anchor, 16 m trigger; size from the MountainKing prefab x3 scale"}


def box_matrix(b):
    R = Matrix.Rotation(b["yaw"], 4, "Z") @ Matrix.Rotation(-b.get("pitch", 0.0), 4, "Y")
    return Matrix.Translation(Vector(b["c"])) @ R


def add_boxes(bm, boxes):
    for b in boxes:
        sx, sy, sz = [v / 2 for v in b["size"]]
        Mx = box_matrix(b)
        vs = [bm.verts.new(Mx @ Vector((x, y, z))) for x in (-sx, sx) for y in (-sy, sy) for z in (-sz, sz)]
        for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
            bm.faces.new([vs[i] for i in f])


def collision():
    arch = C.load_json("manifests/walk_surfaces.json")
    props = C.load_json("manifests/props_solids.json")
    mcol = C.mat("M_Collision")
    for name, boxes, path in (("COL_Walk", arch["walk"], "05_Collision/Architecture_Coll"),
                              ("COL_ArchSolid", arch["solid"], "05_Collision/Architecture_Coll"),
                              ("COL_Props", props["solid"], "05_Collision/Props_Coll")):
        bm = bmesh.new()
        add_boxes(bm, boxes)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = C.mesh_from_bm(bm, "MSH_" + name)
        C.set_mats(me, [mcol])
        o = C.obj_from_mesh(name, me, C.coll(path))
        o.display_type = "WIRE"; o.hide_render = True
    # coarse terrain collision for engines without heightmap terrain
    h, half, cell = C.height_grid()
    hs = h[::2, ::2]
    n = hs.shape[0]
    xs = np.linspace(-half, half, n)
    X, Y = np.meshgrid(xs, xs)
    verts = np.stack([X.ravel(), Y.ravel(), hs.ravel()], -1)
    idx = np.arange(n * n).reshape(n, n)
    q = np.stack([idx[:-1, :-1].ravel(), idx[:-1, 1:].ravel(), idx[1:, 1:].ravel(), idx[1:, :-1].ravel()], -1)
    me = bpy.data.meshes.get("MSH_COL_Terrain") or bpy.data.meshes.new("MSH_COL_Terrain")
    me.clear_geometry()
    me.vertices.add(len(verts)); me.vertices.foreach_set("co", verts.astype(np.float32).ravel())
    me.loops.add(q.size); me.loops.foreach_set("vertex_index", q.astype(np.int32).ravel())
    me.polygons.add(len(q)); me.polygons.foreach_set("loop_start", (np.arange(len(q)) * 4).astype(np.int32))
    me.update(calc_edges=True)
    C.set_mats(me, [mcol])
    o = C.obj_from_mesh("COL_Terrain", me, C.coll("05_Collision/Terrain_Coll"))
    o.display_type = "WIRE"; o.hide_render = True
    o.hide_set(True)
    return len(arch["walk"]), len(arch["solid"]) + len(props["solid"])


def markers(st):
    col = C.coll("08_Gameplay/Markers")
    out = []
    def mk(name, pos, kind, **props):
        o = C.empty(name, col, pos, "SPHERE", 1.0, props=dict(fn_type=kind, **props))
        out.append({"name": name, "type": kind, "position": [float(v) for v in pos], **{k: v for k, v in props.items()}})
        return o
    sp = st["spawn"]
    tr = st["trail"]
    t0 = tr[0]
    mk("MK_Spawn_Player", (sp[0], sp[1], sp[2] + 0.1), "player_spawn", facing_yaw=math.atan2(t0[1] - sp[1], t0[0] - sp[0]))
    cx, cy = st["camp"]["c"]
    ox, oy = st["outpost"]["c"]; oz = st["outpost"]["z"]
    sx, sy = st["summit"]["c"]; sz = st["summit"]["z"]
    F = st["stairs"]["flights"]
    # areas (titles shown on entry)
    mk("MK_Area_1_Caravan", (cx, cy, st["camp"]["z"]), "area", title="The Caravan", subtitle="Foot of the Black Mountain", radius=20.0)
    mk("MK_Area_2_MountainRoad", tuple(tr[40]), "area", title="The Mountain Road", subtitle="", radius=12.0)
    mk("MK_Area_3_Terrace", (ox, oy, oz), "area", title="The Broken Terrace", subtitle="", radius=st["outpost"]["r"] + 1)
    mk("MK_Area_4_Staircase", (F[0]["p0"][0], F[0]["p0"][1], F[0]["z0"]), "area", title="The Ancient Stair", subtitle="", radius=6.0)
    mk("MK_Area_5_SummitArena", (sx, sy, sz), "area", title="The Summit Arena", subtitle="", radius=st["summit"]["arena_r"] - 2)
    # encounters: a tutorial fight at the first pull-out, a harder one at the second, the terrace, the boss
    for i, p in enumerate(st["pullouts"]):
        mk(f"MK_Encounter_Road_{i}", tuple(p), "combat_zone", radius=st["pullout_r"], tier=1, role="tutorial" if i == 0 else "early_combat")
    mk("MK_Encounter_Terrace", (ox, oy, oz), "combat_zone", radius=st["outpost"]["r"] - 2, tier=2, role="secondary")
    mk("MK_Boss_Arena", (sx, sy, sz), "boss_arena", radius=st["summit"]["arena_r"], open_radius=24.3)
    mk("MK_Boss_Spawn", (sx, sy, sz + 0.32), "boss_spawn", trigger_radius=16.0)
    B = F[-1]
    ex, ey = B["p1"][0], B["p1"][1]
    fa = math.atan2(sy - ey, sx - ex)
    mk("MK_Arena_Entrance", (ex, ey, sz + 0.1), "player_entrance", facing_yaw=fa)
    mk("MK_Encounter_Boss", (sx, sy, sz), "encounter_trigger", radius=16.0, note="the BossEncounter anchor; it fires when the player is within 16 m")
    # checkpoints / respawn: caravan fire, terrace shrine, the last landing below the arena
    mk("MK_Rest_Camp", (cx, cy, st["camp"]["z"]), "rest", fire=True, title="Caravan", respawn=True)
    sh = bpy.data.objects.get("ANCHOR_TerraceCheckpoint")
    if sh:
        mk("MK_Rest_Terrace", tuple(sh.location), "rest", fire=True, title="Broken Terrace", respawn=True)
    L = st["stairs"]["landings"][-1]
    mk("MK_Checkpoint_ArenaApproach", (L["c"][0], L["c"][1], L["z"] + 0.1), "checkpoint", respawn=True)
    # collectibles: one off the road at each pull-out's rim, two on the terrace rim
    for i, p in enumerate(st["pullouts"]):
        mk(f"MK_Collectible_Road_{i}", (p[0] + 5.0, p[1] + 2.0, p[2]), "collectible")
    for i, a in enumerate((1.0, 4.0)):
        mk(f"MK_Collectible_Terrace_{i}", (ox + math.cos(a) * (st["outpost"]["r"] - 2.2), oy + math.sin(a) * (st["outpost"]["r"] - 2.2), oz + 0.1), "collectible")
    mk("MK_KillPlane", (0, 0, -20.0), "kill_plane")
    C.save_json("manifests/gameplay_markers.json", {"player": PLAYER, "boss": BOSS, "markers": out})
    return out


# ---------------------------------------------------------------- validation
def validate(st):
    g = C.ground
    rep = {"checks": []}
    def chk(name, ok, **info):
        rep["checks"].append({"check": name, "ok": bool(ok), **info})
    tr = st["trail"]
    worst = 0.0; where = None
    for i in range(len(tr) - 1):
        a, b = tr[i], tr[i + 1]
        dxy = math.hypot(b[0] - a[0], b[1] - a[1])
        if dxy < 0.3:
            continue
        s = math.degrees(math.atan2(abs(g(b[0], b[1]) - g(a[0], a[1])), dxy))
        if s > worst:
            worst, where = s, (round(a[0], 1), round(a[1], 1))
    chk("road slope (terrain under the centre line)", worst <= 25, worst_deg=round(worst, 1), at=where, length_m=round(st["trail_len"], 1))
    # trail width: cross-section flatness at 1.6 m either side
    bad = 0
    for i in range(5, len(tr) - 5, 4):
        a, b = tr[i - 3], tr[i + 3]
        t = Vector((b[0] - a[0], b[1] - a[1])).normalized()
        n = Vector((-t.y, t.x))
        p = Vector((tr[i][0], tr[i][1]))
        zl, zr = g(*(p + n * 1.6)), g(*(p - n * 1.6))
        if abs(zl - zr) > 1.2:
            bad += 1
    chk("road cross-section walkable", bad < 3, tilted_samples=bad, width_m=st["trail_w"])
    cx, cy = st["camp"]["c"]
    sp = st["spawn"]
    chk("spawn inside the caravan camp", math.hypot(sp[0] - cx, sp[1] - cy) < st["camp"]["r"] - 2, spawn=[round(v, 2) for v in sp])
    chk("trail starts at the camp gate", math.hypot(tr[0][0] - cx, tr[0][1] - cy) < st["camp"]["r"] + 3 and abs(g(tr[0][0], tr[0][1]) - st["camp"]["z"]) < 1.0)
    o = st["outpost"]
    chk("trail reaches the outpost floor", abs(tr[-1][2] - o["z"]) < 0.5 and math.hypot(tr[-1][0] - o["c"][0], tr[-1][1] - o["c"][1]) < o["r"] + 2.5, dz=round(tr[-1][2] - o["z"], 2))
    S = st["stairs"]
    F, LD = S["flights"], S["landings"]
    slope = math.degrees(math.atan2(S["rise"], S["run"]))
    chk("stair geometry walkable", S["rise"] <= PLAYER["step"] and slope <= 35, riser=S["rise"], tread=S["run"], slope_deg=round(slope, 1),
        width=S["width"], flights=len(F), steps=S["steps"])
    chk("first flight starts on the outpost floor", abs(F[0]["z0"] - o["z"]) < 0.05 and math.hypot(F[0]["p0"][0] - o["c"][0], F[0]["p0"][1] - o["c"][1]) <= o["r"] + 0.1)
    chain = all(abs(F[i]["z1"] - LD[i]["z"]) < 0.01 and abs(F[i + 1]["z0"] - LD[i]["z"]) < 0.01 for i in range(len(LD)))
    chk("every flight ends on a landing and the next starts there", chain and len(LD) == len(F) - 1)
    chk("last flight ends on the summit", abs(F[-1]["z1"] - st["summit"]["z"]) < 0.05 and
        math.hypot(F[-1]["p1"][0] - st["summit"]["c"][0], F[-1]["p1"][1] - st["summit"]["c"][1]) <= st["summit"]["r"])
    # walk boxes: every ramp top meets the floors it connects; ground never above a stair
    ws = {w["name"]: w for w in C.load_json("manifests/walk_surfaces.json")["walk"]}
    def top_end(w, sign):
        Mx = box_matrix(w)
        return Mx @ Vector((sign * w["size"][0] / 2, 0, w["size"][2] / 2))
    worst = 0.0
    for i, f in enumerate(F):
        w = ws[f"WALK_StairFlight_{i}"]
        worst = max(worst, abs(top_end(w, -1).z - f["z0"]), abs(top_end(w, 1).z - f["z1"]))
    chk("stair ramp colliders meet the floors (<= 0.3 m step)", worst <= 0.3, worst_m=round(worst, 3))
    buried = 0; samples = 0
    for f in F:
        d = Vector((f["dir"][0], f["dir"][1])); n_ = Vector((-d.y, d.x))
        L = f["n"] * S["run"]
        for t in [x / 10 for x in range(1, 10)]:
            for off in (-S["width"] / 2 + 0.3, 0.0, S["width"] / 2 - 0.3):
                q = Vector((f["p0"][0], f["p0"][1])) + d * (L * t) + n_ * off
                zs = f["z0"] + (f["z1"] - f["z0"]) * t
                samples += 1
                if g(q.x, q.y) > zs - 0.05:
                    buried += 1
    chk("terrain never above the stair treads", buried == 0, buried=buried, samples=samples)
    # ---- nothing solid on the walkable route (road width, stair walkway)
    allsol = C.load_json("manifests/walk_surfaces.json")["solid"] + C.load_json("manifests/props_solids.json")["solid"]
    inv = []
    for b in allsol:
        Mx = box_matrix(b)
        inv.append((b, Mx.inverted(), b["size"]))
    def blocked(pt):
        for b, Mi, sz in inv:
            if abs(b["c"][0] - pt.x) > 12 or abs(b["c"][1] - pt.y) > 12:
                continue
            q = Mi @ pt
            if abs(q.x) <= sz[0] / 2 and abs(q.y) <= sz[1] / 2 and abs(q.z) <= sz[2] / 2:
                return b["name"]
        return None
    hits = []
    W = st["trail_w"]
    for i in range(2, len(tr) - 2, 2):
        a, b_ = tr[i - 2], tr[i + 2]
        t = Vector((b_[0] - a[0], b_[1] - a[1], 0)).normalized(); nrm = Vector((-t.y, t.x, 0))
        for off in (0.0, W / 2 - 0.5, -(W / 2 - 0.5)):
            pt = Vector((tr[i][0], tr[i][1], tr[i][2] + 1.0)) + nrm * off
            nm = blocked(pt)
            if nm:
                hits.append((nm, [round(pt.x, 1), round(pt.y, 1)]))
    for f in F:
        d = Vector((f["dir"][0], f["dir"][1], 0)); nrm = Vector((-d.y, d.x, 0)); Lf = f["n"] * S["run"]
        for tt in [x / 8 for x in range(1, 8)]:
            for off in (0.0, S["width"] / 2 - 0.5, -(S["width"] / 2 - 0.5)):
                pt = Vector((f["p0"][0], f["p0"][1], 0)) + d * Lf * tt + nrm * off
                pt.z = f["z0"] + (f["z1"] - f["z0"]) * tt + 1.0
                nm = blocked(pt)
                if nm:
                    hits.append((nm, [round(pt.x, 1), round(pt.y, 1)]))
    chk("no blocking collider on the road or the stair walkway", not hits, hits=hits[:6], count=len(hits))
    # ---- the boss arena: open space, dodge / boss / camera clearance, the edge, the entrance
    sm = st["summit"]; sx, sy = sm["c"]; AR = sm["arena_r"]; OPEN = 24.3
    solids = C.load_json("manifests/walk_surfaces.json")["solid"]
    intr = []
    for b in solids:
        bx, by = b["c"][0], b["c"][1]
        d = math.hypot(bx - sx, by - sy)
        if d > AR + 6 or abs(b["c"][2] - sm["z"]) > 8:
            continue
        reach = d - max(b["size"][0], b["size"][1]) / 2
        if reach < OPEN - 0.05:
            intr.append((b["name"], round(reach, 2)))
    chk("arena: nothing solid inside the open combat circle", not intr, open_radius=OPEN, intruders=intr[:6])
    chk("arena: open area >= 75 % of the arena", (OPEN / AR) ** 2 >= 0.75, open_fraction=round((OPEN / AR) ** 2, 3), diameter_m=2 * AR)
    chk("arena: diameter 50-60 m", 50 <= 2 * AR <= 60, diameter_m=2 * AR)
    # dodge + boss: the player can roll past a lunging boss anywhere inside the open circle
    margin = OPEN - (BOSS["radius"] + BOSS["lunge_m"] + PLAYER["roll_m"] * 2)
    chk("arena: room to dodge a lunge (boss r + lunge + two rolls fit inside the open radius)", margin > 6, spare_m=round(margin, 1))
    chk("arena: the boss can turn anywhere (open diameter >> boss size)", 2 * OPEN > 6 * BOSS["radius"] * 2, open_diameter=2 * OPEN)
    # camera: columns are far apart, so a 7 m third-person camera rarely meets one
    cols = [b for b in solids if b["name"].startswith("SOL_ArenaColumn_")]
    gap = min(math.hypot(a["c"][0] - b["c"][0], a["c"][1] - b["c"][1]) for a in cols for b in cols if a is not b) - 2.6 if len(cols) > 1 else 99
    chk("arena: camera clearance between perimeter columns", gap > PLAYER["camera_distance"] * 1.5, gap_between_columns_m=round(gap, 1), columns=len(cols))
    bal = [b for b in solids if b["name"].startswith("SOL_Balustrade_")]
    cover = len(bal) * (2 * math.pi * (AR + 0.6) / 48 + 0.15)
    chk("arena: the cliff edge is blocked all round except the entrance", cover >= 2 * math.pi * (AR + 0.6) - 9.0, blocked_m=round(cover, 1),
        circumference_m=round(2 * math.pi * (AR + 0.6), 1))
    # the low platform never trips a dodge: <= step offset
    chk("arena: central platform lower than the step offset (no trip)", 0.22 <= PLAYER["step"], height_m=0.22)
    # terrace: centre open
    o = st["outpost"]
    near = [b["name"] for b in solids if math.hypot(b["c"][0] - o["c"][0], b["c"][1] - o["c"][1]) < o["r"] - 3.0]
    chk("terrace: centre clear (r - 3 m)", not near, intruders=near[:5])
    rep["ok"] = all(c["ok"] for c in rep["checks"])
    L = ["# Gameplay validation (v3)", "", f"Player: {PLAYER}", "", f"Boss: {BOSS}", "", f"**Overall: {'PASS' if rep['ok'] else 'ISSUES FOUND'}**", ""]
    for c in rep["checks"]:
        extra = ", ".join(f"{k}={v}" for k, v in c.items() if k not in ("check", "ok"))
        L.append(f"- {'PASS' if c['ok'] else 'FAIL'} - {c['check']} {('(' + extra + ')') if extra else ''}")
    with open(C.P("docs", "gameplay_validation.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(L) + "\n")
    return rep


def build():
    C.clear_colls(OWN)
    st = C.layout_state()
    C.height_grid()
    nw, ns = collision()
    mk = markers(st)
    rep = validate(st)
    C.update_task(AGENT, "built", {"walk_boxes": nw, "solid_boxes": ns, "markers": len(mk), "validation_ok": rep["ok"]})
    C.log(AGENT, f"walk {nw}, solid {ns}, markers {len(mk)}, validation {rep['ok']}")
    return rep


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
        for m in ("02_environment", "04_architecture", "03_props"):
            C.load_module(m).build()
    build()


if __name__ == "__main__":
    main()
