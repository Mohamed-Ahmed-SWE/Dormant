"""Orchestrator: assemble the Frozen Mountain Citadel (v2).

Background:   blender -b -P scripts/build_all.py -- [--render] [--no-export] [--no-unity]
Interactive:  import build_all; build_all.run(interactive=True)

Order: 05 materials -> 02 terrain -> 04 architecture -> 03 caravan -> 06 lighting -> 07 gameplay
       -> 08 optimise/export -> validate -> save master + greybox (+ optional renders).
"""
import bpy, os, sys, time, traceback
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C

ORDER = ["05_materials", "02_environment", "04_architecture", "03_props", "06_lighting", "07_gameplay"]


def clean_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for blk in (bpy.data.meshes, bpy.data.materials, bpy.data.lights, bpy.data.cameras, bpy.data.particles, bpy.data.images, bpy.data.curves):
        for d in list(blk):
            blk.remove(d)
    C.ensure_scene_units()
    C.build_outliner()


ASSET_LIBS = {
    "assets/environment.blend": ["00_Environment", "03_Vegetation"],
    "assets/architecture.blend": ["01_Architecture"],
    "assets/props.blend": ["02_Props"],
    "assets/lighting.blend": ["04_Lighting", "Cameras"],
    "assets/collision.blend": ["05_Collision", "Markers"],
    "assets/lod.blend": ["06_LOD"],
}


def write_asset_libraries():
    """Each agent's collections as its own .blend (no concurrent writes to one file)."""
    out = {}
    for rel, colls in ASSET_LIBS.items():
        blocks = set(bpy.data.collections[c] for c in colls if c in bpy.data.collections)
        if rel.endswith("lighting.blend") and bpy.context.scene.world:
            blocks.add(bpy.context.scene.world)
        path = C.P(rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        bpy.data.libraries.write(path, blocks, fake_user=True, compress=True)
        out[rel] = len(blocks)
    mats = set(m for m in bpy.data.materials if m.name.startswith("M_"))
    bpy.data.libraries.write(C.P("assets/material_library.blend"), mats, fake_user=True, compress=True)
    kit = set(m for m in bpy.data.meshes if m.name.startswith(("MSH_ARC", "MSH_PRP", "MSH_VEG")))
    bpy.data.libraries.write(C.P("assets/architecture_kit.blend"), kit, fake_user=True, compress=True)
    out["assets/material_library.blend"] = len(mats)
    out["assets/architecture_kit.blend"] = len(kit)
    return out


def save_greybox():
    sc = bpy.context.scene
    vl = bpy.context.view_layer
    grey = C.mat("M_Greybox")
    prev = (vl.material_override, sc.render.engine)
    vl.material_override = grey
    for n in ("Volumetrics_Fog",):
        c = bpy.data.collections.get(n)
        if c:
            c.hide_render = True
    path = C.save_blend_copy("FrozenMountainCitadel_Greybox.blend")
    vl.material_override = prev[0]
    c = bpy.data.collections.get("Volumetrics_Fog")
    if c:
        c.hide_render = False
    return path


def run(interactive=False, export=True, unity=True, render=False, validate=True, rerun_check=True):
    t0 = time.time()
    if interactive:
        clean_scene()
    else:
        C.reset_empty_scene()
        C.build_outliner()
    errors = {}
    timings = {}
    tb = C.load_json("shared/task_board.json")       # blockers are per build: clear the ones a previous run left behind
    tb["blockers"] = []
    C.save_json("shared/task_board.json", tb)
    for m in ORDER:
        t = time.time()
        try:
            mod = C.load_module(m)
            if m == "05_materials":
                mod.main(standalone=False)
            else:
                mod.build()
        except Exception:
            errors[m] = traceback.format_exc()[-1500:]
            C.add_blocker("orchestrator", f"{m} failed: {errors[m].splitlines()[-1]}")
        timings[m] = round(time.time() - t, 2)
    C.sort_collections()
    exp = {}
    if not errors:
        t = time.time()
        try:
            exp = C.load_module("08_optimize").build(export=export, unity=unity)
        except Exception:
            errors["08_optimize"] = traceback.format_exc()[-1500:]
        timings["08_optimize"] = round(time.time() - t, 2)
    rep = None
    if validate:
        try:
            rep = C.load_module("validate_scene").run(errors, rerun=rerun_check)
        except Exception:
            errors["validate_scene"] = traceback.format_exc()[-1500:]
    if rerun_check:
        # the rerun check rebuilt 04 and 03; re-run 06/07 so lights and collision follow the rebuilt objects
        for m in ("06_lighting", "07_gameplay"):
            try:
                C.load_module(m).build()
            except Exception:
                errors[m + "_rerun"] = traceback.format_exc()[-800:]
        C.sort_collections()
    try:
        libs = write_asset_libraries()
    except Exception:
        errors["asset_libraries"] = traceback.format_exc()[-800:]
    master = C.save_blend_copy("FrozenMountainCitadel.blend")
    grey = save_greybox()
    renders = []
    if render and not errors:
        renders = C.load_module("06_lighting").render_all()
    tb = C.load_json("shared/task_board.json")
    tb["phase"] = "4-final-validation"
    tb["last_build"] = {"seconds": round(time.time() - t0, 1), "timings": timings, "errors": list(errors.keys()),
                        "qa_pass": bool(rep and rep.get("pass")), "master": os.path.basename(master), "greybox": os.path.basename(grey)}
    C.save_json("shared/task_board.json", tb)
    C.log("orchestrator", f"build done in {time.time() - t0:.1f}s errors={list(errors)} qa_pass={bool(rep and rep.get('pass'))}")
    return {"errors": errors, "timings": timings, "qa_pass": bool(rep and rep.get("pass")),
            "essential": rep.get("essential") if rep else None, "renders": renders}


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    res = run(interactive=False, export="--no-export" not in argv, unity="--no-unity" not in argv, render="--render" in argv)
    print(res)
