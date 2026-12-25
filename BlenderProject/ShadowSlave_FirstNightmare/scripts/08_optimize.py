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
    "FN_Road":         ["02_Ancient_Road", "05_Destroyed_Road", "06_Frozen_Ascent", "07_Pilgrim_Path"],
    "FN_Architecture": ["08_Intermediate_Terrace", "09_Ancient_Staircase", "10_Summit_Courtyard", "11_Nameless_Temple", "12_Temple_Interior"],
    "FN_Caravan_Pre":  ["03_Caravan_Pre_Attack"],
    "FN_Caravan_Post": ["04_Caravan_Post_Attack"],
    "FN_Props":        ["13_Environmental_Props"],
    "FN_Distant":      ["18_Distant_Mountains"],
    "FN_Collision":    ["16_Collision"],
    "FN_Markers":      ["17_Gameplay_Markers"],
    "FN_Terrain":      ["01_Black_Mountain"],
}
UNITY_GROUPS = ["FN_Road", "FN_Architecture", "FN_Caravan_Pre", "FN_Caravan_Post", "FN_Props", "FN_Distant", "FN_Collision", "FN_Markers"]
LOD_TARGETS = ("MSH_TMP_Drum", "MSH_INT_ColDrum", "MSH_INT_Pier", "MSH_CAR_Wagon", "MSH_CAR_Wheel", "MSH_DIS_Peak", "MSH_ROAD_Rock",
               "MSH_ASC_Rock", "MSH_DST_Rock", "MSH_PIL_Rock", "MSH_AFT_Rock", "MSH_EXT_gothic_statue")


def unity_root():
    return os.path.normpath(os.path.join(C.ROOT, "..", "..", "Assets", "_Dormant", "Environment", "FirstNightmare"))


def instancing_report():
    rep = {}
    for me in bpy.data.meshes:
        if me.users > 1 and not me.name.endswith("_LOD1"):
            rep[me.name] = me.users - (1 if me.use_fake_user else 0)
    total_inst = sum(v for v in rep.values())
    return {"prototypes_shared": len(rep), "instances": total_inst, "top": dict(sorted(rep.items(), key=lambda kv: -kv[1])[:25])}


def make_lods(ratio=0.35):
    made = []
    col = C.coll("00_References")
    for me in list(bpy.data.meshes):
        if not me.name.startswith(LOD_TARGETS) or me.name.endswith("_LOD1"):
            continue
        nm = me.name + "_LOD1"
        old = bpy.data.meshes.get(nm)
        if old:
            bpy.data.meshes.remove(old)
        tmp = bpy.data.objects.new("TMP_LOD", me)
        col.objects.link(tmp)
        mod = tmp.modifiers.new("Dec", "DECIMATE")
        mod.ratio = ratio
        dg = bpy.context.evaluated_depsgraph_get()
        ev = tmp.evaluated_get(dg)
        lod = bpy.data.meshes.new_from_object(ev)
        lod.name = nm
        lod.use_fake_user = True
        bpy.data.objects.remove(tmp, do_unlink=True)
        made.append((me.name, len(me.polygons), len(lod.polygons)))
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


def _select_groups(colls):
    bpy.ops.object.select_all(action="DESELECT") if bpy.context.mode == "OBJECT" else None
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
    objs = _select_groups(GROUPS[group])
    if not objs:
        return 0
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "EMPTY"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False,
                             use_custom_props=True, path_mode="AUTO")
    return len(objs)


def export_glb(path):
    groups = [g for g in GROUPS if g not in ("FN_Collision",)]
    colls = sum((GROUPS[g] for g in groups), [])
    objs = _select_groups(colls)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True,
                              export_extras=True, export_yup=True, export_lights=False)
    return len(objs)


def export_all(unity=True):
    t0 = time.time()
    car = None
    try:
        car = C.load_module("03_caravan")
        for c in ("03_Caravan_Pre_Attack", "04_Caravan_Post_Attack"):
            bc = bpy.data.collections.get(c)
            if bc:
                bc.hide_viewport = False
                bc.hide_render = False
    except Exception:
        pass
    col_terrain = bpy.data.objects.get("COL_Terrain")
    out = {"fbx": {}, "glb": None, "unity": {}}
    for g in GROUPS:
        p = C.P("exports", "fbx", g + ".fbx")
        n = export_fbx(g, p)
        out["fbx"][g] = {"file": os.path.relpath(p, C.ROOT).replace("\\", "/"), "objects": n, "bytes": os.path.getsize(p) if os.path.exists(p) else 0}
    p = C.P("exports", "glb", "ShadowSlave_FirstNightmare.glb")
    out["glb"] = {"file": "exports/glb/ShadowSlave_FirstNightmare.glb", "objects": export_glb(p), "bytes": os.path.getsize(p) if os.path.exists(p) else 0}
    if unity:
        ur = unity_root()
        os.makedirs(os.path.join(ur, "Models"), exist_ok=True)
        os.makedirs(os.path.join(ur, "Terrain"), exist_ok=True)
        for g in UNITY_GROUPS:
            src = C.P("exports", "fbx", g + ".fbx")
            if os.path.exists(src):
                shutil.copy2(src, os.path.join(ur, "Models", g + ".fbx"))
                out["unity"][g] = "Assets/_Dormant/Environment/FirstNightmare/Models/" + g + ".fbx"
        for f in ("FN_Height.raw", "FN_Mask.raw", "FN_Terrain.json"):
            src = C.P("exports", "unity", f)
            dst = os.path.join(ur, "Terrain", f.replace(".raw", ".bytes"))
            shutil.copy2(src, dst)
            out["unity"][f] = "Assets/_Dormant/Environment/FirstNightmare/Terrain/" + os.path.basename(dst)
        for f in ("manifests/gameplay_markers.json", "manifests/terrain_anchors.json"):
            shutil.copy2(C.P(f), os.path.join(ur, os.path.basename(f)))
    if car:
        car.set_state("pre")
    if col_terrain:
        col_terrain.hide_set(True)
    out["seconds"] = round(time.time() - t0, 1)
    return out


def polycounts():
    res = {}
    for cn in C.SPEC["collections"]:
        c = bpy.data.collections.get(cn)
        if not c:
            continue
        t = 0
        for o in c.all_objects:
            if o.type == "MESH":
                t += sum(len(p.vertices) - 2 for p in o.data.polygons)
        res[cn] = t
    return res


def build(export=True, unity=True):
    lods = make_lods()
    inst = instancing_report()
    issues = transform_audit()
    pc = polycounts()
    ex = export_all(unity) if export else {}
    data = {"instancing": inst, "lods": [{"mesh": a, "tris_lod0": b, "tris_lod1": c} for a, b, c in lods],
            "transform_issues": issues, "polycounts": pc, "exports": ex,
            "unity_notes": ["Unity uses FN_Height/FN_Mask (.bytes) for a Unity Terrain; FN_Terrain.fbx is for other engines",
                            "Axis: FBX -Z forward / Y up; Unity maps Blender (x, y, z) to (-x, z, -y)"]}
    C.save_json("manifests/export_manifest.json", data)
    C.update_task(AGENT, "built", {"lods": len(lods), "exports": len(ex.get("fbx", {}))})
    C.log(AGENT, f"lods {len(lods)}, instancing {inst['instances']} instances of {inst['prototypes_shared']} prototypes")
    return data


def main(standalone=False):
    build()


if __name__ == "__main__":
    main()
