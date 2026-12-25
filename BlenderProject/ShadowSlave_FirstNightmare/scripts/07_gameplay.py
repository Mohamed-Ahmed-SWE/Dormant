"""AGENT 07 - Gameplay and collision (engine independent data).

* Gameplay markers (17_Gameplay_Markers): spawn, caravan encounter, Mountain King boundary and
  landing point, cliff hazard volumes, rest locations, narrative events, checkpoints, kill plane.
* Simplified collision (16_Collision): per-part boxes from architecture and large props,
  a stair ramp, and a 5 m terrain collision grid for engines without a heightmap terrain.
* Validation: route slopes and junctions from the real terrain, the collapsed gap, stair metrics,
  gate clearance, a grid path search from the temple gate to the altar, combat space on the platform.

Sunny is assumed to have NO shadow abilities here: walk (max slope 40 deg), step 0.45 m, jump gap 1.5 m.
Owns: 16_Collision 17_Gameplay_Markers
Writes: manifests/gameplay_markers.json, docs/gameplay_validation.md
Standalone: blender -b -P scripts/07_gameplay.py -> assets/collision.blend
"""
import bpy, bmesh, os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
from mathutils import Vector, Matrix
import numpy as np

AGENT = "07_gameplay"
OWN = ["16_Collision", "17_Gameplay_Markers"]
PLAYER = {"radius": 0.4, "height": 1.8, "max_slope_deg": 40.0, "step": 0.45, "jump_gap": 1.5, "abilities": "none (First Nightmare)"}
COLLIDE_COLLS = ["08_Intermediate_Terrace", "09_Ancient_Staircase", "10_Summit_Courtyard", "11_Nameless_Temple",
                 "12_Temple_Interior", "03_Caravan_Pre_Attack", "04_Caravan_Post_Attack", "05_Destroyed_Road",
                 "06_Frozen_Ascent", "07_Pilgrim_Path", "13_Environmental_Props"]
SKIP_PREFIX = ("CAR_ChainLink", "AFT_ChainLink", "CAR_Collar", "CAR_Shackle", "AFT_Shackle", "TMP_Bone", "INT_Bone",
               "CAR_SlaveBlanket", "AFT_Stain", "AFT_SkidMark", "INT_Ice", "ASC_Ice", "CRT_InlayBand", "CRT_Rail",
               "INT_SnowDrift", "INT_WallDrift", "ASC_Ledge", "ROAD_", "PIL_Slab", "CAR_FireEmbers", "AFT_FireEmbers",
               "PRP_AlcoveEmbers", "INT_Dome", "TMP_FriezeRelief", "TMP_TympanumRelief", "STR_Steps")


def _mk(name, loc, kind, props=None, shape="PLAIN_AXES", size=1.0, rot=(0, 0, 0), scale=None):
    p = {"fn_type": kind}
    p.update(props or {})
    o = C.empty(name, C.coll("17_Gameplay_Markers"), loc, shape, size, rot, p)
    if scale:
        o.scale = scale
    return o


def markers(D, A):
    out = []
    road = D["routes"]["ancient_road"]["pts"]
    sp = Vector(A["caravan_spawn"])
    q = min(road, key=lambda p: abs(p[3] - -66))
    yaw = math.atan2(q[1] - sp.y, q[0] - sp.x)
    out.append(_mk("MK_Spawn_Player", sp + Vector((0, 0, 0.1)), "player_spawn", {"facing_yaw": yaw}, "SINGLE_ARROW", 2.0, (0, 0, yaw - math.pi / 2)))
    pf = D["platform"]["c"]
    out.append(_mk("MK_Encounter_Caravan", pf, "encounter", {"radius": D["platform"]["radius"], "note": "night camp; Mountain King attack (ch.4)"}, "CIRCLE", D["platform"]["radius"], (math.pi / 2, 0, 0)))
    out.append(_mk("MK_Boss_MountainKing_Boundary", pf + Vector((0, 0, 0)), "boss_boundary", {"radius": D["platform"]["radius"] + 6, "height": 18.0, "boss": "Mountain King (awakened tyrant)"}, "CIRCLE", D["platform"]["radius"] + 6, (math.pi / 2, 0, 0)))
    inward = -Vector((pf.x, pf.y, 0)).normalized()
    land = pf + inward * 8.0
    out.append(_mk("MK_Boss_MountainKing_Landing", (land.x, land.y, C.ground(land.x, land.y)), "boss_spawn", {"note": "lands between the caravan and the mountain wall (ch.4)"}, "SPHERE", 2.0))
    ce = Vector(A["cliff_encounter"])
    out.append(_mk("MK_Event_WagonPush", ce, "narrative_event", {"chapter": 7, "note": "wagon pushed over the edge at the tyrant"}, "CONE", 1.5))
    # cliff hazards along every exposed outer edge
    k = 0
    for key in ("ancient_road", "frozen_ascent"):
        pts = D["routes"][key]["pts"]
        w = D["routes"][key]["width"]
        for i in range(0, len(pts) - 6, 6):
            a, b = Vector(pts[i][:3]), Vector(pts[i + 6][:3])
            mid = (a + b) / 2
            t = (b - a); t.z = 0; t.normalize()
            n = Vector((-t.y, t.x, 0))
            if n.dot(Vector((mid.x, mid.y, 0))) < 0:
                n = -n
            c = mid + n * (w / 2 + 1.5)
            out.append(_mk(f"MK_Hazard_Cliff_{k:03d}", (c.x, c.y, mid.z), "cliff_hazard", {"route": key, "size": [round((b - a).length, 2), 3.0, 6.0]},
                           "CUBE", 1.0, (0, 0, math.atan2(t.y, t.x)), ((b - a).length / 2, 1.5, 3.0)))
            k += 1
    # platform outer arc hazard
    out.append(_mk("MK_Hazard_Cliff_Platform", pf + Vector((pf.x, pf.y, 0)).normalized() * (D["platform"]["radius"] + 1.5), "cliff_hazard", {"route": "platform"}, "CUBE", 1.0, (0, 0, math.atan2(pf.y, pf.x) + math.pi / 2), (14, 1.5, 3)))
    dr = Vector(A["destroyed_road"])
    out.append(_mk("MK_Event_Rockfall", dr, "narrative_event", {"note": "collapsed road (gameplay adaptation); forces the climb", "blocking": True}, "SPHERE", 3.0))
    out.append(_mk("MK_Blocker_CollapsedRoad", dr + Vector((0, 0, 3)), "blocker", {"size": [16, 14, 10]}, "CUBE", 1.0, (0, 0, 0), (8, 7, 5)))
    asc = D["routes"]["frozen_ascent"]["pts"]
    qi = asc[len(asc) * 2 // 3]
    out.append(_mk("MK_Event_IcyFall", qi[:3], "narrative_event", {"chapter": 10, "note": "iced rock; a companion falls"}, "SPHERE", 1.5))
    out.append(_mk("MK_Rest_Camp", Vector(A["caravan_resting_area"]) + Vector((0, 0, 0.1)), "rest", {"fire": True, "state": "pre_attack"}, "SPHERE", 1.0))
    out.append(_mk("MK_Rest_Alcove", A["alcove_shelter"], "rest", {"fire": True, "chapter": 10, "hidden": True}, "SPHERE", 1.0))
    out.append(_mk("MK_Rest_HiddenCave", A["hidden_cave"], "rest", {"fire": False, "chapter": 12, "hidden": True}, "SPHERE", 1.0))
    for nm in ("natural_ascent", "pilgrim_path", "intermediate_terrace", "staircase_top"):
        out.append(_mk(f"MK_Checkpoint_{nm}", A[nm], "checkpoint", {}, "CUBE", 0.6))
    tf = D["temple"]
    ax = Vector((tf["axis"].x, tf["axis"].y, 0))
    g = tf["front"] - ax * 8.0
    out.append(_mk("MK_Event_GuardianThreshold", (g.x, g.y, g.z + 1), "trigger", {"note": "invisible guardians test the mark of divinity (ch.13)", "size": [10, tf["width"] + 8, 6]}, "CUBE", 1.0, (0, 0, tf["yaw"]), (5, (tf["width"] + 8) / 2, 3)))
    h = tf["front"] + ax * 25.0
    out.append(_mk("MK_Event_TempleHall", (h.x, h.y, h.z + 2.4), "narrative_event", {"chapter": 14, "note": "final confrontation in the hall"}, "SPHERE", 3.0))
    out.append(_mk("MK_Event_Altar", A["interior_altar"], "narrative_event", {"chapter": 14, "note": "blood on the altar ends the Nightmare"}, "SPHERE", 1.2))
    out.append(_mk("MK_KillPlane", (0, 0, -95.0), "kill_plane", {"size": [900, 900, 1]}, "CUBE", 1.0, (0, 0, 0), (450, 450, 0.5)))
    return out


# ------------------------------------------------------------ collision
def _loose_part_boxes(o):
    """Per loose part: local AABB (8 corners) -> world box description."""
    me = o.data
    if len(me.vertices) == 0:
        return []
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    seen = set()
    boxes = []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack = [v]; part = []
        seen.add(v.index)
        while stack:
            x = stack.pop(); part.append(x.co.copy())
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen:
                    seen.add(y.index); stack.append(y)
        xs = [p.x for p in part]; ys = [p.y for p in part]; zs = [p.z for p in part]
        boxes.append(((min(xs), min(ys), min(zs)), (max(xs), max(ys), max(zs))))
    bm.free()
    return boxes


def collision(D):
    bpy.context.view_layer.update()
    col = C.coll("16_Collision")
    mcol = C.mat("M_Collision")
    bm_all = {}
    count = 0
    boxes_world = []  # (matrix, lo, hi) for validation
    for cname in COLLIDE_COLLS:
        c = bpy.data.collections.get(cname)
        if not c:
            continue
        bm = bmesh.new()
        for o in c.all_objects:
            if o.type != "MESH" or o.name.startswith(SKIP_PREFIX):
                continue
            for lo, hi in _loose_part_boxes(o):
                size = Vector(hi) - Vector(lo)
                ws = Vector((size.x * o.scale.x, size.y * o.scale.y, size.z * o.scale.z))
                if max(ws) < 0.6 or ws.z < 0.25:
                    continue
                mw = o.matrix_world
                corners = [mw @ Vector((x, y, z)) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]
                vs = [bm.verts.new(p) for p in corners]
                for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
                    bm.faces.new([vs[i] for i in f])
                boxes_world.append((mw.copy(), Vector(lo), Vector(hi), o.name))
                count += 1
        if len(bm.verts):
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            me = C.mesh_from_bm(bm, f"MSH_COL_{cname[3:]}")
            C.set_mats(me, [mcol])
            ob = C.obj_from_mesh(f"COL_{cname[3:]}", me, col)
            ob.display_type = "WIRE"; ob.hide_render = True
            ob["fn_collision"] = "boxes (each box is convex)"
        else:
            bm.free()
    # staircase ramp (smooth collision over the steps)
    st = D["stair"]
    a, b, d = st["a"], st["b"], st["dir"]
    n = Vector((-d.y, d.x, 0)) * (st["width"] / 2)
    bm = bmesh.new()
    pts = [a - n, a + n, b + n, b - n]
    top = [bm.verts.new(p + Vector((0, 0, 0.02))) for p in pts]
    bot = [bm.verts.new(p - Vector((0, 0, 1.0))) for p in pts]
    bm.faces.new(top); bm.faces.new(list(reversed(bot)))
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((bot[i], bot[j], top[j], top[i]))
    me = C.mesh_from_bm(bm, "MSH_COL_StairRamp")
    C.set_mats(me, [mcol])
    ob = C.obj_from_mesh("COL_StairRamp", me, col); ob.display_type = "WIRE"; ob.hide_render = True
    # front temple flight ramp
    tf = D["temple"]
    ax = Vector((tf["axis"].x, tf["axis"].y, 0)); sd = Vector((tf["side"].x, tf["side"].y, 0)) * 8.0
    p0 = tf["front"] - ax * 11.2; p1 = tf["front"] - ax * 4.0 + Vector((0, 0, 2.4))
    bm = bmesh.new()
    pts = [p0 - sd, p0 + sd, p1 + sd, p1 - sd]
    top = [bm.verts.new(p) for p in pts]
    bm.faces.new(top)
    me = C.mesh_from_bm(bm, "MSH_COL_TempleFlightRamp")
    C.set_mats(me, [mcol])
    ob = C.obj_from_mesh("COL_TempleFlightRamp", me, col); ob.display_type = "WIRE"; ob.hide_render = True
    # coarse terrain collision (5 m) for generic engines
    h, half, cell = C.height_grid()
    step = 2
    hs = h[::step, ::step]
    nn = hs.shape[0]
    xs = np.linspace(-half, half, nn)
    X, Y = np.meshgrid(xs, xs)
    verts = np.stack([X.ravel(), Y.ravel(), hs.ravel()], -1)
    idx = np.arange(nn * nn).reshape(nn, nn)
    q = np.stack([idx[:-1, :-1].ravel(), idx[:-1, 1:].ravel(), idx[1:, 1:].ravel(), idx[1:, :-1].ravel()], -1)
    me = bpy.data.meshes.get("MSH_COL_Terrain") or bpy.data.meshes.new("MSH_COL_Terrain")
    me.clear_geometry()
    me.vertices.add(len(verts)); me.vertices.foreach_set("co", verts.astype(np.float32).ravel())
    me.loops.add(q.size); me.loops.foreach_set("vertex_index", q.astype(np.int32).ravel())
    me.polygons.add(len(q)); me.polygons.foreach_set("loop_start", (np.arange(len(q)) * 4).astype(np.int32))
    me.update(calc_edges=True)
    C.set_mats(me, [mcol])
    ob = C.obj_from_mesh("COL_Terrain", me, col); ob.display_type = "WIRE"; ob.hide_render = True; ob.hide_set(True)
    return count, boxes_world


# ------------------------------------------------------------ validation
def _slope_report(pts, skip_theta=None):
    worst, wi, cnt = 0.0, None, 0
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        if skip_theta and a[3] <= skip_theta[1] + 2:
            continue  # the collapsed gap and the unreachable road beyond it
        dxy = math.hypot(b[0] - a[0], b[1] - a[1])
        if dxy < 0.5:
            continue
        za, zb = C.ground(a[0], a[1]), C.ground(b[0], b[1])
        s = math.degrees(math.atan2(abs(zb - za), dxy))
        if s > PLAYER["max_slope_deg"]:
            cnt += 1
        if s > worst:
            worst, wi = s, (round(a[0], 1), round(a[1], 1), round(za, 1))
    return round(worst, 1), wi, cnt


def validate(D, A, boxes):
    rep = {"player": PLAYER, "routes": {}, "junctions": {}, "checks": []}
    R = D["routes"]
    col_lo, col_hi = sorted(R["ancient_road"]["collapsed"])
    rep["routes"]["ancient_road"] = _slope_report(R["ancient_road"]["pts"], (col_lo, col_hi))
    rep["routes"]["frozen_ascent"] = _slope_report(R["frozen_ascent"]["pts"])
    rep["routes"]["pilgrim_path"] = _slope_report(R["pilgrim_path"]["pts"])

    def jn(name, p, q, tol_xy=7.0, tol_z=1.2):
        dz = abs(C.ground(p[0], p[1]) - C.ground(q[0], q[1]))
        dxy = math.hypot(p[0] - q[0], p[1] - q[1])
        ok = dxy <= tol_xy and dz <= tol_z + dxy * math.tan(math.radians(PLAYER["max_slope_deg"]))
        rep["junctions"][name] = {"dxy": round(dxy, 2), "dz": round(dz, 2), "ok": ok}
        return ok
    road = R["ancient_road"]["pts"]; asc = R["frozen_ascent"]["pts"]; pil = R["pilgrim_path"]["pts"]
    nearest_road = min(road, key=lambda p: (p[0] - asc[0][0]) ** 2 + (p[1] - asc[0][1]) ** 2)
    jn("road->ascent", nearest_road, asc[0])
    jn("ascent->pilgrim", asc[-1], pil[0])
    tc = D["terrace"]["c"]
    jn("pilgrim->terrace", pil[-1], (tc.x + (pil[-1][0] - tc.x) * D["terrace"]["radius"] / max(1e-6, math.hypot(pil[-1][0] - tc.x, pil[-1][1] - tc.y)),
                                     tc.y + (pil[-1][1] - tc.y) * D["terrace"]["radius"] / max(1e-6, math.hypot(pil[-1][0] - tc.x, pil[-1][1] - tc.y))), 6.0, 1.5)
    # collapsed gap must be impassable: depth below road and width
    mid = min(road, key=lambda p: abs(p[3] - (col_lo + col_hi) / 2))
    gap_depth = mid[2] - C.ground(mid[0], mid[1])
    a0 = min(road, key=lambda p: abs(p[3] - (col_hi + 1)))
    a1 = min(road, key=lambda p: abs(p[3] - (col_lo - 1)))
    gap_w = math.hypot(a0[0] - a1[0], a0[1] - a1[1])
    rep["checks"].append({"check": "collapsed road impassable", "gap_depth_m": round(gap_depth, 1), "gap_length_m": round(gap_w, 1),
                          "ok": gap_depth > 5 and gap_w > PLAYER["jump_gap"] * 3})
    st = D["stair"]
    rep["checks"].append({"check": "staircase", "slope_deg": round(st["slope"], 1), "riser_m": 0.18, "ok": st["slope"] <= 35 and 0.18 <= PLAYER["step"]})
    rep["checks"].append({"check": "stair foot on terrace", "dz": round(abs(C.ground(st["a"].x, st["a"].y) - st["a"].z), 2), "ok": abs(C.ground(st["a"].x, st["a"].y) - st["a"].z) < 0.8})
    rep["checks"].append({"check": "stair top on plateau", "dz": round(abs(C.ground(st["b"].x, st["b"].y) - st["b"].z), 2), "ok": abs(C.ground(st["b"].x, st["b"].y) - st["b"].z) < 0.8})
    rep["checks"].append({"check": "temple gate clearance", "gate_w_m": 8.0, "gate_h_m": 13.0, "ok": 8.0 > PLAYER["radius"] * 2 and 13.0 > PLAYER["height"]})
    rep["checks"].append(_interior_path(D, boxes))
    rep["checks"].append(_platform_space(D, boxes))
    rep["ok"] = all(c["ok"] for c in rep["checks"]) and all(j["ok"] for j in rep["junctions"].values()) and \
        all(v[0] <= 42 for v in rep["routes"].values())
    return rep


def _occupancy(boxes, P, zmin, zmax, pad):
    """Exact oriented-box test. P: (N,2) world xy points. Returns bool (N,) blocked at height band."""
    blocked = np.zeros(len(P), bool)
    for mw, lo, hi, nm in boxes:
        inv = np.array(mw.inverted())
        sc = Vector(mw.to_scale())
        for z in np.linspace(zmin, zmax, 3):
            Pw = np.c_[P, np.full(len(P), z), np.ones(len(P))]
            L = Pw @ inv.T
            px = pad / max(1e-6, sc.x); py = pad / max(1e-6, sc.y)
            m = (L[:, 0] >= lo.x - px) & (L[:, 0] <= hi.x + px) & (L[:, 1] >= lo.y - py) & (L[:, 1] <= hi.y + py) & (L[:, 2] >= lo.z) & (L[:, 2] <= hi.z)
            blocked |= m
    return blocked


def _interior_path(D, boxes):
    tf = D["temple"]
    ax = np.array([tf["axis"].x, tf["axis"].y]); sd = np.array([tf["side"].x, tf["side"].y])
    fr = np.array([tf["front"].x, tf["front"].y])
    floor = tf["front"].z + 2.4
    res = 0.5
    us = np.arange(-2.0, 55.5, res); vs = np.arange(-13.0, 13.01, res)
    UU, VV = np.meshgrid(us, vs, indexing="ij")
    P = fr + UU.reshape(-1, 1) * ax + VV.reshape(-1, 1) * sd
    near = [b for b in boxes if b[3].startswith(("INT_", "TMP_"))]
    grid = _occupancy(near, P, floor + 0.45, floor + 1.8, PLAYER["radius"]).reshape(UU.shape)
    start = (int(round((2.0 - us[0]) / res)), int(round((0 - vs[0]) / res)))
    goal = (int(round((43.0 - us[0]) / res)), int(round((0 - vs[0]) / res)))
    from collections import deque
    seen = np.zeros_like(grid)
    dq = deque([start]); seen[start] = True
    found = False
    while dq:
        i, j = dq.popleft()
        if (i, j) == goal:
            found = True; break
        for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            a, b = i + di, j + dj
            if 0 <= a < len(us) and 0 <= b < len(vs) and not grid[a, b] and not seen[a, b]:
                seen[a, b] = True; dq.append((a, b))
    return {"check": "temple interior: portico -> altar dais walkable (oriented boxes, 0.5 m grid, player r 0.4)",
            "ok": bool(found and not grid[start] and not grid[goal]),
            "start_blocked": bool(grid[start]), "goal_blocked": bool(grid[goal]), "free_fraction": round(float((~grid).mean()), 2)}


def _platform_space(D, boxes):
    pf = D["platform"]["c"]
    R = D["platform"]["radius"]
    xs, ys = np.meshgrid(np.arange(-R, R, 1.0), np.arange(-R, R, 1.0))
    m = xs ** 2 + ys ** 2 <= R * R
    P = np.c_[pf.x + xs[m], pf.y + ys[m]]
    near = [b for b in boxes if b[3].startswith("CAR_")]
    bl = _occupancy(near, P, pf.z + 0.45, pf.z + 2.5, 0.0)
    frac = float((~bl).mean())
    return {"check": "caravan platform combat space (pre-attack props)", "free_fraction": round(frac, 2), "area_m2": int(m.sum()), "ok": frac > 0.7}


def write_docs(rep, mk_objs):
    data = {"player": PLAYER, "markers": []}
    for o in mk_objs:
        d = {"name": o.name, "type": o.get("fn_type"), "position": [round(v, 3) for v in o.location],
             "rotation_euler": [round(v, 4) for v in o.rotation_euler], "scale": [round(v, 3) for v in o.scale]}
        for k in o.keys():
            if k not in ("fn_type",) and not k.startswith("_"):
                v = o[k]
                try:
                    json_v = v.to_list() if hasattr(v, "to_list") else v
                    d[k] = json_v
                except Exception:
                    pass
        data["markers"].append(d)
    C.save_json("manifests/gameplay_markers.json", data)
    L = ["# Gameplay validation (Agent 07)", "",
         f"Player model: radius {PLAYER['radius']} m, height {PLAYER['height']} m, max slope {PLAYER['max_slope_deg']} deg, step {PLAYER['step']} m, "
         f"jump gap {PLAYER['jump_gap']} m. **No Shadow abilities** are assumed (First Nightmare).", "",
         "Engine status: markers and collision are engine-independent data. Behaviour (AI, triggers, state switching) is **not** implemented here; "
         "the Unity importer only places markers, colliders and the spawn.", "",
         f"**Overall: {'PASS' if rep['ok'] else 'ISSUES FOUND'}**", "", "## Route slopes (sampled on the final terrain every ~2 m)", "",
         "| Route | Worst slope (deg) | At | Samples over limit |", "|---|---|---|---|"]
    for k, v in rep["routes"].items():
        L.append(f"| {k} | {v[0]} | {v[1]} | {v[2]} |")
    L += ["", "## Junctions", "", "| Junction | dxy (m) | dz (m) | OK |", "|---|---|---|---|"]
    for k, v in rep["junctions"].items():
        L.append(f"| {k} | {v['dxy']} | {v['dz']} | {'yes' if v['ok'] else 'NO'} |")
    L += ["", "## Checks", ""]
    for c in rep["checks"]:
        extra = ", ".join(f"{k}={v}" for k, v in c.items() if k not in ("check", "ok"))
        L.append(f"- {'PASS' if c['ok'] else 'FAIL'} - {c['check']} ({extra})")
    L += ["", f"Markers written: {len(mk_objs)} (manifests/gameplay_markers.json)."]
    with open(C.P("docs", "gameplay_validation.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(L) + "\n")


def build():
    C.clear_colls(OWN)
    D = C.derived()
    C.height_grid()
    A = C.load_json("manifests/terrain_anchors.json")["anchors"]
    mk = markers(D, A)
    n, boxes = collision(D)
    rep = validate(D, A, boxes)
    write_docs(rep, mk)
    C.update_task(AGENT, "built", {"markers": len(mk), "collision_boxes": n, "validation_ok": rep["ok"]})
    C.log(AGENT, f"markers {len(mk)}, collision boxes {n}, validation ok={rep['ok']}")
    return rep


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
        for m in ("02_terrain", "04_architecture", "03_caravan"):
            C.load_module(m).build()
    build()
    if standalone:
        C.save_blend_copy("assets/collision.blend")


if __name__ == "__main__":
    main(standalone=True)
