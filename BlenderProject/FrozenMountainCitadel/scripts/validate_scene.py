"""AGENT 08 - Scene validation (v2) -> docs/qa_report.md"""
import bpy, os, sys, math, re
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
from mathutils import Vector

GROUND_COLLS = ["Caravan", "Campsite", "Cages_Chains", "Supplies", "Debris", "Banners", "Fences_Torches", "Pine_Trees", "Dead_Trees"]


def run(script_errors=None, rerun=True):
    bpy.context.view_layer.update()
    st = C.layout_state()
    C.height_grid()
    rep = {"script_errors": script_errors or {}}
    rep["missing_textures"] = [im.name for im in bpy.data.images if im.source == "FILE" and im.filepath and not os.path.exists(bpy.path.abspath(im.filepath))]
    rep["blockers"] = C.load_json("shared/task_board.json").get("blockers", [])
    rep["duplicates"] = [o.name for o in bpy.data.objects if re.search(r"\.\d{3}$", o.name)]
    rep["rerun"] = {}
    if rerun:
        for mod, colls in (("04_architecture", ["Platforms", "Stairs"]), ("03_props", ["Caravan", "Fences_Torches"])):
            before = {c: len(bpy.data.collections[c].all_objects) for c in colls}
            C.load_module(mod).build()
            bpy.context.view_layer.update()
            after = {c: len(bpy.data.collections[c].all_objects) for c in colls}
            rep["rerun"][mod] = before == after
    floating = []
    for cn in GROUND_COLLS:
        c = bpy.data.collections.get(cn)
        if not c:
            continue
        for o in c.all_objects:
            if o.type != "MESH" or o.name.startswith(("PRP_OutpostBanner", "PRP_WagonWheel", "PRP_BrokenWheel", "PRP_Wagon_", "VEG_PineOuter", "PRP_Crate_1")):
                continue
            zmin = min((o.matrix_world @ Vector(b)).z for b in o.bound_box)
            g = C.ground(o.location.x, o.location.y)
            if zmin - g > 0.4:
                floating.append((o.name, round(zmin - g, 2)))
    rep["floating"] = floating
    pcs = C.load_module("08_optimize").polycounts()
    B = C.SPEC["budgets"]
    def tri(names):
        return sum(pcs.get(n, 0) for n in names)
    rep["poly"] = {
        "terrain_tris": (tri(["Terrain"]), B["terrain_tris"]),
        "architecture_tris": (tri(["Modular_Ruins", "Pillars", "Stairs", "Walls_Balustrades", "Platforms", "Bridges"]), B["architecture_tris"]),
        "props_tris": (tri(["Caravan", "Campsite", "Cages_Chains", "Supplies", "Debris", "Banners", "Fences_Torches"]), B["props_tris"]),
        "rocks_tris": (tri(["Rocks_Cliffs"]), B["rocks_tris"]),
    }
    total = sum(v for k, v in pcs.items() if k not in ("Terrain_Coll", "Architecture_Coll", "Props_Coll", "LOD0_High", "LOD1_Medium", "LOD2_Low"))
    rep["poly"]["scene_tris"] = (total, B["scene_tris"])
    gv = open(C.P("docs", "gameplay_validation.md"), encoding="utf-8").read() if os.path.exists(C.P("docs", "gameplay_validation.md")) else ""
    rep["traversal_ok"] = "**Overall: PASS**" in gv
    cz, oz, lz, sz = st["camp"]["z"], st["outpost"]["z"], st["stairs"]["landings"][len(st["stairs"]["landings"]) // 2]["z"], st["summit"]["z"]
    stair_len = st["stairs"]["steps"] * st["stairs"]["run"] + sum(L.get("len", 2 * L.get("reach", 0)) for L in st["stairs"]["landings"])
    H = C.height_grid()[0]
    hmax = float(H.max())
    import numpy as _np
    gy, gx = _np.gradient(H, C.LY.CELL)
    steep = float((_np.degrees(_np.arctan(_np.hypot(gx, gy))) > 40).mean())
    cliffs = sum(1 for o in bpy.data.objects if o.name.startswith(("RCK_Cliff_", "RCK_Spire_")))
    pines = sum(1 for o in bpy.data.objects if o.name.startswith("VEG_Pine_"))
    big = [o.name for o in bpy.data.objects if o.name.startswith(("ARC_Temple", "ARC_Castle", "ARC_Hall"))]
    rep["reference"] = [
        ("three tiers ascending: caravan < terrace < arena", cz < oz < sz, (cz, round(oz, 1), sz)),
        ("playable footprint 350-450 m", 350 <= C.LY.HALF * 2 <= 450, C.LY.HALF * 2),
        ("mountain elevation 120-180 m", 120 <= hmax <= 180, round(hmax, 1)),
        ("traversal 500-800 m (road + stairs)", 500 <= st["trail_len"] + stair_len <= 800, round(st["trail_len"] + stair_len, 1)),
        ("road width 4-6 m", 4 <= st["trail_w"] <= 6, st["trail_w"]),
        ("combat pull-outs on the road", len(st.get("pullouts", [])) >= 2, len(st.get("pullouts", []))),
        ("terrace 20-30 m", 20 <= 2 * st["outpost"]["r"] <= 30, 2 * st["outpost"]["r"]),
        ("staircase 4-6 m wide", 4 <= st["stairs"]["width"] <= 6, st["stairs"]["width"]),
        ("boss arena 50-60 m", 50 <= 2 * st["summit"]["arena_r"] <= 60, 2 * st["summit"]["arena_r"]),
        ("jagged: >= 15 % of the map steeper than 40 deg, modular cliff bodies placed", steep >= 0.15 and cliffs >= 60, (round(steep, 2), cliffs)),
        ("sparse vegetation (<= 200 pines in the map)", pines <= 200, pines),
        ("no temple / castle / large building at the summit", not big, big),
        ("spawn in the caravan", math.hypot(st["spawn"][0] - st["camp"]["c"][0], st["spawn"][1] - st["camp"]["c"][1]) < st["camp"]["r"], None),
        ("outliner matches the project spec", all(bpy.data.collections.get(p.split("/")[-1]) for p in C.SPEC["outliner"]), None),
    ]
    ess = [("scripts ran", not rep["script_errors"]), ("textures present", not rep["missing_textures"]),
           ("no duplicate names", not rep["duplicates"]), ("reruns idempotent", all(rep["rerun"].values()) if rep["rerun"] else True),
           ("no floating props", len(rep["floating"]) == 0), ("polygon budgets", all(a <= b for a, b in rep["poly"].values())),
           ("traversal validated", rep["traversal_ok"]), ("reference spec", all(x[1] for x in rep["reference"]))]
    rep["essential"] = ess
    rep["pass"] = all(ok for _, ok in ess)
    L = ["# QA report (v3)", "", f"**Result: {'PASS' if rep['pass'] else 'NOT COMPLETE'}**", ""]
    L += [f"- {'PASS' if ok else 'FAIL'} - {n}" for n, ok in ess]
    L += ["", "## Reference spec (Black Mountain boss level prompt)", ""]
    L += [f"- {'PASS' if ok else 'FAIL'} - {n}{'' if info is None else f' ({info})'}" for n, ok, info in rep["reference"]]
    L += ["", "| Budget | Triangles | Limit |", "|---|---|---|"] + [f"| {k} | {a:,} | {b:,} |" for k, (a, b) in rep["poly"].items()]
    L += ["", f"Floating props: {len(rep['floating'])} {rep['floating'][:8]}", f"Missing textures: {rep['missing_textures'] or 'none'}",
          f"Blockers: {rep['blockers'] or 'none'}", f"Script errors: {list(rep['script_errors']) or 'none'}", "", "Traversal: docs/gameplay_validation.md"]
    with open(C.P("docs", "qa_report.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(L) + "\n")
    return rep


if __name__ == "__main__":
    run()
