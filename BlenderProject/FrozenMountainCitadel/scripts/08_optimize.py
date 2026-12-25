"""AGENT 08 - Optimisation and export.

* Instancing audit (linked duplicates per prototype), transform/origin audit.
* LOD1 meshes (Decimate) for heavy repeated prototypes and distant peaks -> MSH_*_LOD1 (fake user).
* Exports: FBX per region group (Unity), GLB of the whole renderable scene, RAW heightmap copied to Unity.
Writes manifests/export_manifest.json
"""
import bpy, os, sys, math, shutil, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C

AGENT = "08_optimize"

GROUPS = {
    "FN2_Architecture": (["01_Architecture"], None),
    "FN2_Props":        (["02_Props"], None),
    "FN2_CaveIce":      (["Caves", "Ice"], None),
    "FN2_Distant":      (["Rocks_Cliffs"], ("DIS_",)),
    "FN2_Markers":      (["Markers"], None),
    "FN2_Collision":    (["Architecture_Coll", "Props_Coll"], None),
    "FN2_Terrain":      (["Terrain"], None),
    "FN2_Rocks":        (["Rocks_Cliffs"], ("RCK_",)),
    "FN2_Cliffs":       (["Rocks_Cliffs"], ("CLF_Proto",)),
    "FN2_ArenaVariants": (["Destructible_Variants"], None),
    "FN2_Vegetation":   (["Pine_Trees", "Dead_Trees"], None),
}
UNITY_GROUPS = ["FN2_Architecture", "FN2_Props", "FN2_CaveIce", "FN2_Distant", "FN2_Markers", "FN2_Cliffs", "FN2_ArenaVariants"]
LOD_TARGETS = ("MSH_EXT_boulder_01", "MSH_VEG_Pine", "MSH_ARC_Column")


def unity_root():
    return os.path.normpath(os.path.join(C.ROOT, "..", "..", "Assets", "_Dormant", "Environment", "FrozenCitadel"))


def instancing_report():
    rep = {}
    for me in bpy.data.meshes:
        if me.users > 1 and not me.name.endswith("_LOD1"):
            rep[me.name] = me.users - (1 if me.use_fake_user else 0)
    total_inst = sum(v for v in rep.values())
    return {"prototypes_shared": len(rep), "instances": total_inst, "top": dict(sorted(rep.items(), key=lambda kv: -kv[1])[:25])}


def make_lods():
    made = []
    cols = {1: C.coll("06_LOD/LOD1_Medium"), 2: C.coll("06_LOD/LOD2_Low")}
    hi = C.coll("06_LOD/LOD0_High")
    for o in list(hi.objects) + list(cols[1].objects) + list(cols[2].objects):
        bpy.data.objects.remove(o, do_unlink=True)
    i = 0
    for me in list(bpy.data.meshes):
        if not me.name.startswith(LOD_TARGETS) or "_LOD" in me.name:
            continue
        ref = bpy.data.objects.new("LOD0_" + me.name[4:], me)
        hi.objects.link(ref); ref.location = (i * 30.0, -900, 0); ref.hide_render = True
        for lvl, ratio in ((1, 0.35), (2, 0.1)):
            nm = f"{me.name}_LOD{lvl}"
            old = bpy.data.meshes.get(nm)
            if old:
                bpy.data.meshes.remove(old)
            tmp = bpy.data.objects.new("TMP_LOD", me)
            cols[lvl].objects.link(tmp)
            mod = tmp.modifiers.new("Dec", "DECIMATE"); mod.ratio = ratio
            dg = bpy.context.evaluated_depsgraph_get()
            lod = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
            lod.name = nm
            bpy.data.objects.remove(tmp, do_unlink=True)
            o = bpy.data.objects.new(f"LOD{lvl}_" + me.name[4:], lod)
            cols[lvl].objects.link(o); o.location = (i * 30.0, -900 - 30 * lvl, 0); o.hide_render = True
            made.append((me.name, lvl, len(me.polygons), len(lod.polygons)))
        i += 1
    return made


def transform_audit():
    issues = []
    for o in bpy.data.objects:
        if o.type == "MESH" and any(s < 0 for s in o.scale):
            issues.append(f"{o.name}: negative scale")
        if o.type == "MESH" and o.data.users == 1 and not o.data.name.startswith(("TER_", "MSH_COL", "MSH_TMP_Walls")):
            if any(abs(s - 1) > 1e-4 for s in o.scale) and not o.name.startswith(("ATM_", "DIS_")):
                issues.append(f"{o.name}: unapplied scale on unique mesh")
    return issues


def _select_groups(colls, prefixes=None):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    objs = []
    for cn in colls:
        c = bpy.data.collections.get(cn)
        if not c:
            continue
        c.hide_viewport = False
        lc = _layer_coll(bpy.context.view_layer.layer_collection, cn)
        if lc:
            lc.exclude = False
            lc.hide_viewport = False
        for o in c.all_objects:
            if prefixes and not o.name.startswith(prefixes):
                continue
            o.hide_set(False)
            objs.append(o)
    for o in objs:
        try:
            o.select_set(True)
        except Exception:
            pass
    if objs:
        bpy.context.view_layer.objects.active = objs[0]
    return objs


def _layer_coll(lc, name):
    if lc.collection.name == name:
        return lc
    for ch in lc.children:
        r = _layer_coll(ch, name)
        if r:
            return r
    return None


def export_fbx(group, path):
    objs = _select_groups(*GROUPS[group])
    if not objs:
        return 0
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "EMPTY", "OTHER"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False,
                             use_custom_props=True, path_mode="AUTO")
    return len(objs)


def export_glb(path):
    colls = ["01_Architecture", "02_Props", "00_Environment", "03_Vegetation", "Markers"]
    objs = _select_groups(colls)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True,
                              export_extras=True, export_yup=True, export_lights=False)
    return len(objs)


def export_all(unity=True):
    t0 = time.time()
    col_terrain = bpy.data.objects.get("COL_Terrain")
    out = {"fbx": {}, "glb": None, "unity": {}}
    for g in GROUPS:
        p = C.P("exports", "fbx", g + ".fbx")
        n = export_fbx(g, p)
        out["fbx"][g] = {"file": "exports/fbx/" + g + ".fbx", "objects": n, "bytes": os.path.getsize(p) if os.path.exists(p) else 0}
    p = C.P("exports", "glb", "FrozenMountainCitadel.glb")
    out["glb"] = {"file": "exports/glb/FrozenMountainCitadel.glb", "objects": export_glb(p), "bytes": os.path.getsize(p) if os.path.exists(p) else 0}
    # engine export presets (07_Export collections document them)
    out["presets"] = {"Unity_Export": "FBX -Z fwd / Y up, bake axis conversion in the importer, + RAW heightmap + JSON dressing/colliders",
                      "UE_Export": "FBX same groups, X fwd / Z up recommended at import; heightmap RAW 16-bit",
                      "Godot_Export": "GLB (exports/glb), Y up"}
    if unity:
        ur = unity_root()
        for d in ("Models", "Terrain", "Data"):
            os.makedirs(os.path.join(ur, d), exist_ok=True)
        for g in UNITY_GROUPS:
            src = C.P("exports", "fbx", g + ".fbx")
            if os.path.exists(src):
                shutil.copy2(src, os.path.join(ur, "Models", g + ".fbx"))
                out["unity"][g] = "Models/" + g + ".fbx"
        for f in ("FN_Height.raw", "FN_Mask.raw", "FN_Terrain.json"):
            dst = os.path.join(ur, "Terrain", f.replace(".raw", ".bytes"))
            shutil.copy2(C.P("exports", "unity", f), dst)
        for f in ("manifests/gameplay_markers.json", "manifests/dressing.json", "manifests/walk_surfaces.json",
                  "manifests/props_solids.json", "cache/layout_state.json"):
            shutil.copy2(C.P(f), os.path.join(ur, "Data", os.path.basename(f)))
    if col_terrain:
        col_terrain.hide_set(True)
    out["seconds"] = round(time.time() - t0, 1)
    return out


def polycounts():
    res = {}
    for c in bpy.data.collections:
        if c.children:
            continue
        res[c.name] = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in c.all_objects if o.type == "MESH")
    return res


def build(export=True, unity=True):
    lods = make_lods()
    inst = instancing_report()
    issues = transform_audit()
    pc = polycounts()
    ex = export_all(unity) if export else {}
    data = {"instancing": inst, "lods": [{"mesh": a, "level": l, "tris_lod0": b, "tris": c} for a, l, b, c in lods],
            "transform_issues": issues, "polycounts": pc, "exports": ex,
            "unity_notes": ["Unity builds a Terrain from FN_Height/FN_Mask (.bytes); rocks, pines and dead trees are placed from dressing.json using the project's own Poly Haven / pine assets",
                            "Axis (measured): Unity (x, y, z) = Blender (x, z, y) with bakeAxisConversion"]}
    C.save_json("manifests/export_manifest.json", data)
    C.update_task(AGENT, "built", {"lods": len(lods), "exports": len(ex.get("fbx", {}))})
    C.log(AGENT, f"lods {len(lods)}, instancing {inst['instances']} instances of {inst['prototypes_shared']} prototypes")
    return data


def main(standalone=False):
    build()


if __name__ == "__main__":
    main()
