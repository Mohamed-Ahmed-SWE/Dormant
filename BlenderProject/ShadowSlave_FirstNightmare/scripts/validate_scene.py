"""AGENT 08 - Scene validation -> docs/qa_report.md

Checks: script failures (passed in), missing textures, placeholders/missing assets, duplicate names,
rerun idempotency (no duplicate generation), scale sanity, floating props, buried props, caravan prop
overlaps, collision mesh validity, polygon budgets, traversal (from 07), lore rules, reference composition.
"""
import bpy, os, sys, math, re
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
from mathutils import Vector

GROUND_COLLS = ["02_Ancient_Road", "03_Caravan_Pre_Attack", "04_Caravan_Post_Attack", "05_Destroyed_Road",
                "06_Frozen_Ascent", "07_Pilgrim_Path", "13_Environmental_Props"]
FLOAT_SKIP = ("CAR_WagonWheel", "CAR_Wagon", "AFT_LostWheel", "CAR_Spear", "CAR_Shield", "CAR_Crate_2", "ASC_AlcoveShelter",
              "PIL_HiddenCave", "AFT_IceShard", "AFT_BrokenEdge", "DST_Lip")


def _world_bbox(o):
    return [o.matrix_world @ Vector(c) for c in o.bound_box]


def check_textures():
    missing = []
    for im in bpy.data.images:
        if im.source == "FILE" and im.filepath and not os.path.exists(bpy.path.abspath(im.filepath)):
            missing.append(im.name)
    return missing


def check_dupes():
    pat = re.compile(r"\.\d{3}$")
    return [o.name for o in bpy.data.objects if pat.search(o.name)]


def check_rerun():
    out = {}
    for mod, colls in (("04_architecture", ["10_Summit_Courtyard", "11_Nameless_Temple"]), ("03_caravan", ["03_Caravan_Pre_Attack", "04_Caravan_Post_Attack"])):
        before = {c: len(bpy.data.collections[c].all_objects) for c in colls}
        meshes_before = len(bpy.data.meshes)
        C.load_module(mod).build()
        bpy.context.view_layer.update()
        after = {c: len(bpy.data.collections[c].all_objects) for c in colls}
        out[mod] = {"same_counts": before == after, "before": before, "after": after, "mesh_datablocks_delta": len(bpy.data.meshes) - meshes_before}
    return out


def check_scale():
    probs = []
    for name, lo, hi in (("TMP_Column0_Base", 2.5, 3.5),):
        o = bpy.data.objects.get(name)
        if o:
            d = max(o.dimensions)
            if not lo <= d <= hi:
                probs.append(f"{name} dimension {d:.2f} outside {lo}-{hi}")
    w = bpy.data.objects.get("CAR_Wagon_01")
    if w and not 6.0 <= w.dimensions.x <= 9.0:
        probs.append(f"wagon length {w.dimensions.x:.2f} m (expected 7-8 incl. pole)")
    st = bpy.data.objects.get("STR_Steps")
    if st and not 40 <= st.dimensions.x <= 70:
        probs.append(f"stair run {st.dimensions.x:.1f} m")
    return probs


def check_floating():
    floating, buried = [], []
    for cn in GROUND_COLLS:
        c = bpy.data.collections.get(cn)
        if not c:
            continue
        for o in c.all_objects:
            if o.type != "MESH" or o.name.startswith(FLOAT_SKIP):
                continue
            bb = _world_bbox(o)
            zmin = min(p.z for p in bb); zmax = max(p.z for p in bb)
            g = C.ground(o.location.x, o.location.y)
            if zmin - g > 0.35:
                floating.append((o.name, round(zmin - g, 2)))
            if zmax < g - 0.05:
                buried.append((o.name, round(g - zmax, 2)))
    return floating, buried


def check_overlaps():
    """Large caravan props whose bounding spheres overlap more than half (pre-attack only)."""
    big = [o for o in bpy.data.collections["03_Caravan_Pre_Attack"].all_objects
           if o.type == "MESH" and max(o.dimensions) > 0.6 and not o.name.startswith(("CAR_ChainLink", "CAR_WagonWheel", "CAR_SlaveBlanket", "CAR_FireLog", "CAR_Spear", "CAR_FireEmbers"))]
    hits = []
    for i in range(len(big)):
        for j in range(i + 1, len(big)):
            a, b = big[i], big[j]
            ra = max(a.dimensions) / 2 * 0.6; rb = max(b.dimensions) / 2 * 0.6
            ca = sum((Vector(p) for p in _world_bbox(a)), Vector()) / 8
            cb = sum((Vector(p) for p in _world_bbox(b)), Vector()) / 8
            if (ca - cb).length < (ra + rb) * 0.5:
                hits.append((a.name, b.name))
    return hits


def check_collision():
    bad = []
    import bmesh
    for o in bpy.data.collections["16_Collision"].all_objects:
        if o.type != "MESH":
            continue
        if len(o.data.polygons) == 0:
            bad.append(f"{o.name}: empty")
            continue
        if o.name in ("COL_Terrain", "COL_TempleFlightRamp"):
            continue
        bm = bmesh.new(); bm.from_mesh(o.data)
        open_edges = sum(1 for e in bm.edges if len(e.link_faces) != 2)
        bm.free()
        if open_edges:
            bad.append(f"{o.name}: {open_edges} open edges")
    return bad


def check_lore(D):
    res = []
    banned = re.compile(r"(Tower|Cage|Crystal|Castle|Crenel|Glow)", re.I)
    names = [o.name for o in bpy.data.objects if banned.search(o.name)]
    res.append(("no towers/cages/crystals/glowing rings", not names, names[:5]))
    emissive = [m.name for m in bpy.data.materials if m.use_nodes and any(
        n.type == "BSDF_PRINCIPLED" and n.inputs["Emission Strength"].default_value > 0.5 for n in m.node_tree.nodes)]
    res.append(("emission only on embers / moon", set(emissive) <= {"M_Ember", "M_FX_Moon"}, emissive))
    alt = bpy.data.objects.get("INT_Altar")
    ok = alt is not None and D["in_temple"](alt.location.x, alt.location.y)
    res.append(("single-block altar inside the temple hall", ok, alt.name if alt else None))
    bones = len([o for o in bpy.data.objects if o.name.startswith(("TMP_Bone", "TMP_Beast"))])
    res.append(("bones of humans and monsters around the steps", bones > 100, bones))
    snow_free = not any(o.name.startswith("INT_SnowDrift") and (Vector(o.location) - alt.location).length < 6.5 for o in bpy.data.objects) if alt else False
    res.append(("altar dais free of snow", snow_free, None))
    res.append(("wagon present before / absent after attack", bpy.data.objects.get("CAR_Wagon_01") is not None and not any(o.name.startswith("AFT_Wagon_") for o in bpy.data.objects), None))
    return res


def check_composition(D):
    pf, tr, cc = D["platform"]["c"].z, D["terrace"]["c"].z, D["courtyard"]["c"].z
    road = D["routes"]["ancient_road"]["pts"]
    arc = abs(road[-1][3] - road[0][3])
    return [("three tiers ascending (road platform < terrace < summit)", pf < tr < cc, (round(pf, 1), round(tr, 1), round(cc, 1))),
            ("winding road wraps the mountain (> 90 deg)", arc > 90, round(arc, 1)),
            ("stair connects terrace to the summit courtyard", abs(D["stair"]["a"].z - tr) < 0.5 and abs(D["stair"]["b"].z - cc) < 0.5, round(D["stair"]["slope"], 1)),
            ("temple behind the courtyard on the stair axis", D["temple"]["axis"].dot(D["stair"]["dir"]) > 0.95, None)]


def run(script_errors=None, rerun=True):
    bpy.context.view_layer.update()
    D = C.derived()
    C.height_grid()
    rep = {}
    rep["script_errors"] = script_errors or {}
    rep["missing_textures"] = check_textures()
    tb = C.load_json("shared/task_board.json")
    rep["blockers"] = tb.get("blockers", [])
    rep["placeholders"] = [o.name for o in bpy.data.objects if o.data and o.data.name.startswith("PLH_")] if True else []
    rep["duplicates"] = check_dupes()
    rep["rerun"] = check_rerun() if rerun else {}
    rep["scale"] = check_scale()
    rep["floating"], rep["buried"] = check_floating()
    rep["overlaps"] = check_overlaps()
    rep["collision"] = check_collision()
    pcs = C.load_module("08_optimize").polycounts()
    budgets = C.SPEC["budgets"]
    groups = {"terrain_tris": ["01_Black_Mountain"], "architecture_tris": ["08_Intermediate_Terrace", "09_Ancient_Staircase", "10_Summit_Courtyard", "11_Nameless_Temple", "12_Temple_Interior"],
              "caravan_tris": ["03_Caravan_Pre_Attack", "04_Caravan_Post_Attack"], "props_tris": ["02_Ancient_Road", "05_Destroyed_Road", "06_Frozen_Ascent", "07_Pilgrim_Path", "13_Environmental_Props"],
              "distant_tris": ["18_Distant_Mountains"]}
    rep["polybudget"] = {k: {"tris": sum(pcs.get(c, 0) for c in v), "budget": budgets[k], "ok": sum(pcs.get(c, 0) for c in v) <= budgets[k]} for k, v in groups.items()}
    total = sum(v for k, v in pcs.items() if k not in ("16_Collision", "15_Atmosphere", "00_References"))
    rep["polybudget"]["scene_tris"] = {"tris": total, "budget": budgets["scene_tris"], "ok": total <= budgets["scene_tris"]}
    gv = ""
    p = C.P("docs", "gameplay_validation.md")
    if os.path.exists(p):
        gv = open(p, encoding="utf-8").read()
    rep["traversal_ok"] = "**Overall: PASS**" in gv
    rep["lore"] = check_lore(D)
    rep["composition"] = check_composition(D)

    essential = [
        ("scripts ran", not rep["script_errors"]),
        ("textures present", not rep["missing_textures"]),
        ("no duplicate names", not rep["duplicates"]),
        ("reruns idempotent", all(v["same_counts"] for v in rep["rerun"].values()) if rep["rerun"] else True),
        ("scale sane", not rep["scale"]),
        ("no floating props", len(rep["floating"]) == 0),
        ("collision valid", not rep["collision"]),
        ("polygon budgets", all(v["ok"] for v in rep["polybudget"].values())),
        ("traversal validated", rep["traversal_ok"]),
        ("lore rules", all(x[1] for x in rep["lore"])),
        ("reference composition", all(x[1] for x in rep["composition"])),
    ]
    rep["essential"] = essential
    rep["pass"] = all(ok for _, ok in essential)
    write(rep)
    return rep


def write(rep):
    L = ["# QA report (Agent 08)", "", f"**Result: {'PASS' if rep['pass'] else 'NOT COMPLETE - see failures'}**", "", "## Essential checks", ""]
    for name, ok in rep["essential"]:
        L.append(f"- {'PASS' if ok else 'FAIL'} - {name}")
    L += ["", "## Details", ""]
    L.append(f"- Script errors: {rep['script_errors'] or 'none'}")
    L.append(f"- Missing textures: {rep['missing_textures'] or 'none'}")
    L.append(f"- Blockers on task board: {len(rep['blockers'])} {rep['blockers'][:3] if rep['blockers'] else ''}")
    L.append(f"- Placeholders in scene: {len(rep['placeholders'])}")
    L.append(f"- Duplicate object names: {len(rep['duplicates'])} {rep['duplicates'][:5]}")
    for k, v in rep["rerun"].items():
        L.append(f"- Rerun {k}: same object counts = {v['same_counts']}, mesh datablock delta = {v['mesh_datablocks_delta']}")
    L.append(f"- Scale problems: {rep['scale'] or 'none'}")
    L.append(f"- Floating props (>0.35 m above terrain): {len(rep['floating'])} {rep['floating'][:8]}")
    L.append(f"- Fully buried props: {len(rep['buried'])} {rep['buried'][:8]}")
    L.append(f"- Large caravan prop overlaps: {len(rep['overlaps'])} {rep['overlaps'][:6]}")
    L.append(f"- Collision mesh problems: {rep['collision'] or 'none'}")
    L += ["", "| Budget | Triangles | Budget | OK |", "|---|---|---|---|"]
    for k, v in rep["polybudget"].items():
        L.append(f"| {k} | {v['tris']:,} | {v['budget']:,} | {'yes' if v['ok'] else 'NO'} |")
    L += ["", "## Lore rules", ""]
    for name, ok, info in rep["lore"]:
        L.append(f"- {'PASS' if ok else 'FAIL'} - {name} {'' if info is None else f'({info})'}")
    L += ["", "## Reference composition (ss-arena1)", ""]
    for name, ok, info in rep["composition"]:
        L.append(f"- {'PASS' if ok else 'FAIL'} - {name} {'' if info is None else f'({info})'}")
    L += ["", "Traversal details: docs/gameplay_validation.md. Renders for visual comparison: previews/cinematic/."]
    with open(C.P("docs", "qa_report.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(L) + "\n")


if __name__ == "__main__":
    run()
