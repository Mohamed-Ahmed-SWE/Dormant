"""AGENT 06 - Lighting and atmosphere.

Pale moonlight (thin crescent, ch.10) and cold ambient, deep natural shadows,
restrained firelight at every FIRE_* anchor, world haze + a black 'sea of
nothingness' fog in the abyss (ch.2), drifting wind-blown snow, and the ten
required cinematic cameras. Does not touch terrain or architecture geometry.

Owns: 14_Lighting 15_Atmosphere 19_Cameras (+ the World datablock and render settings)
Standalone: blender -b -P scripts/06_lighting.py -> assets/lighting.blend
"""
import bpy, bmesh, os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
from mathutils import Vector, Euler

AGENT = "06_lighting"
OWN = ["14_Lighting", "15_Atmosphere", "19_Cameras"]

MOON_DIR = Vector((-0.78, -0.32, 0.55)).normalized()   # direction *towards* the moon (W-SW, lights the road side)


def world():
    w = bpy.data.worlds.get("W_FirstNightmare") or bpy.data.worlds.new("W_FirstNightmare")
    bpy.context.scene.world = w
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld"); out.location = (900, 0)
    tc = nt.nodes.new("ShaderNodeTexCoord"); tc.location = (-1200, 0)
    sep = nt.nodes.new("ShaderNodeSeparateXYZ"); sep.location = (-1000, 0)
    nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB"); ramp.location = (-800, 150)
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (0.010, 0.013, 0.024, 1)
    ramp.color_ramp.elements[1].position = 0.45
    ramp.color_ramp.elements[1].color = (0.0015, 0.002, 0.005, 1)
    e = ramp.color_ramp.elements.new(0.08); e.color = (0.022, 0.027, 0.045, 1)
    mr = nt.nodes.new("ShaderNodeMapRange"); mr.location = (-1000, 200)
    mr.inputs["From Min"].default_value = -0.2; mr.inputs["From Max"].default_value = 1.0
    nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
    # stars: dim (ch.10)
    vor = nt.nodes.new("ShaderNodeTexVoronoi"); vor.location = (-800, -200)
    vor.inputs["Scale"].default_value = 420.0
    nt.links.new(tc.outputs["Generated"], vor.inputs["Vector"])
    st = nt.nodes.new("ShaderNodeMapRange"); st.location = (-600, -200)
    st.inputs["From Min"].default_value = 0.035; st.inputs["From Max"].default_value = 0.0
    st.inputs["To Max"].default_value = 0.35
    nt.links.new(vor.outputs["Distance"], st.inputs["Value"])
    up = nt.nodes.new("ShaderNodeMath"); up.location = (-600, -380); up.operation = "GREATER_THAN"; up.inputs[1].default_value = 0.02
    nt.links.new(sep.outputs["Z"], up.inputs[0])
    sm = nt.nodes.new("ShaderNodeMath"); sm.location = (-400, -250); sm.operation = "MULTIPLY"
    nt.links.new(st.outputs["Result"], sm.inputs[0]); nt.links.new(up.outputs[0], sm.inputs[1])
    add = nt.nodes.new("ShaderNodeMix"); add.location = (-200, 0); add.data_type = "RGBA"; add.blend_type = "ADD"
    add.inputs["Factor"].default_value = 1.0
    nt.links.new(ramp.outputs["Color"], add.inputs[6])
    nt.links.new(sm.outputs[0], add.inputs[7])
    bg = nt.nodes.new("ShaderNodeBackground"); bg.location = (100, 0)
    bg.inputs["Strength"].default_value = 1.0
    nt.links.new(add.outputs[2], bg.inputs["Color"])
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    # NOTE: no world volume - in EEVEE an infinite world volume extinguishes the sun (moonlight).
    # Haze is provided by bounded volumes in 15_Atmosphere instead.
    return w


def moon_and_sky():
    col = C.coll("14_Lighting")
    ld = bpy.data.lights.new("LGT_Moonlight", "SUN")
    ld.energy = 3.0
    ld.color = (0.66, 0.74, 0.95)
    ld.angle = math.radians(1.2)
    try:
        ld.use_shadow = True
        ld.shadow_cascade_max_distance = 600
    except Exception:
        pass
    o = bpy.data.objects.new("LGT_Moonlight", ld)
    col.objects.link(o)
    o.rotation_euler = (-MOON_DIR).to_track_quat("-Z", "Y").to_euler()
    # weak cold fill from the opposite side (sky bounce) without shadows
    fd = bpy.data.lights.new("LGT_SkyFill", "SUN")
    fd.energy = 0.08; fd.color = (0.45, 0.55, 0.8)
    try:
        fd.use_shadow = False
    except Exception:
        pass
    f = bpy.data.objects.new("LGT_SkyFill", fd)
    col.objects.link(f)
    f.rotation_euler = Vector((0.4, -0.5, -0.75)).to_track_quat("-Z", "Y").to_euler()
    # crescent moon: emissive disc partly covered by a black disc, far away
    acol = C.coll("15_Atmosphere")
    dist = 5200.0
    center = MOON_DIR * dist
    mm = bpy.data.materials.get("M_FX_Moon") or bpy.data.materials.new("M_FX_Moon")
    mm.use_nodes = True
    b = mm.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (0, 0, 0, 1)
    b.inputs["Emission Color"].default_value = (0.85, 0.9, 1.0, 1)
    b.inputs["Emission Strength"].default_value = 6.0
    mo = bpy.data.materials.get("M_FX_MoonShadow") or bpy.data.materials.new("M_FX_MoonShadow")
    mo.use_nodes = True
    mo.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (0.002, 0.003, 0.006, 1)
    for nm, m, off, rad in (("ATM_Moon", mm, Vector((0, 0, 0)), 70.0), ("ATM_MoonShadow", mo, None, 70.0)):
        bm = bmesh.new()
        bmesh.ops.create_circle(bm, cap_ends=True, radius=rad, segments=48)
        me = C.mesh_from_bm(bm, "MSH_" + nm)
        C.set_mats(me, [m])
        loc = center if off is not None else center - MOON_DIR * 40 + Vector((-MOON_DIR.y, MOON_DIR.x, 0)).normalized() * 26 + Vector((0, 0, 10))
        ob = C.obj_from_mesh(nm, me, acol, loc=loc)
        ob.rotation_euler = (-MOON_DIR).to_track_quat("Z", "Y").to_euler()
        ob.visible_shadow = False
    return o


def fires():
    bpy.context.view_layer.update()
    col = C.coll("14_Lighting")
    n = 0
    for o in list(bpy.data.objects):
        if not o.name.startswith("FIRE_"):
            continue
        kind = o.get("fn_fire", "campfire")
        energy = {"bonfire": 900, "campfire": 350, "brazier": 450, "smoulder": 90}.get(kind, 300)
        ld = bpy.data.lights.new("FX_" + o.name[5:], "POINT")
        ld.energy = energy
        ld.color = (1.0, 0.46, 0.17)
        ld.shadow_soft_size = 0.35
        try:
            ld.use_custom_distance = True
            ld.cutoff_distance = 40
        except Exception:
            pass
        lo = bpy.data.objects.new("FX_" + o.name[5:], ld)
        lo.location = o.matrix_world.translation + Vector((0, 0, 0.3))
        lo["fn_fire_anchor"] = o.name
        col.objects.link(lo)
        n += 1
    return n


def interior_bounce():
    """Cold low-energy area lights standing in for moonlight bounce inside the hall (EEVEE has no GI bounce here)."""
    col = C.coll("14_Lighting")
    D = C.derived()
    tf = D["temple"]
    ax = Vector((tf["axis"].x, tf["axis"].y, 0))
    for k, (u, h, e) in enumerate(((22.0, 14.0, 5000.0), (48.5, 16.0, 7000.0))):
        ld = bpy.data.lights.new(f"LGT_InteriorBounce_{k}", "AREA")
        ld.shape = "DISK"; ld.size = 14.0; ld.energy = e; ld.color = (0.55, 0.62, 0.85)
        try:
            ld.use_shadow = False
        except Exception:
            pass
        o = bpy.data.objects.new(ld.name, ld)
        p = tf["front"] + ax * u
        o.location = (p.x, p.y, p.z + 2.4 + h)
        col.objects.link(o)
    # a faint shaft of moonlight through the broken oculus onto the altar (spot, cold)
    sd = bpy.data.lights.new("LGT_OculusShaft", "SPOT")
    sd.energy = 6000.0; sd.color = (0.7, 0.78, 1.0); sd.spot_size = math.radians(22); sd.spot_blend = 0.6
    so = bpy.data.objects.new("LGT_OculusShaft", sd)
    p = tf["front"] + ax * 52.0 + Vector((tf["side"].x, tf["side"].y, 0)) * 4.0
    so.location = (p.x, p.y, p.z + 34)
    tgt = tf["front"] + ax * 48.5
    so.rotation_euler = (Vector((tgt.x, tgt.y, tgt.z + 2.4)) - so.location).to_track_quat("-Z", "Y").to_euler()
    col.objects.link(so)


def fog_volumes():
    col = C.coll("15_Atmosphere")
    # the black sea of nothingness: dense dark volume filling the abyss
    def vbox(name, size, loc, density, colr, aniso=0.0, mat_name=None):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        me = C.mesh_from_bm(bm, "MSH_" + name)
        m = bpy.data.materials.get(mat_name) or bpy.data.materials.new(mat_name)
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        pv = nt.nodes.new("ShaderNodeVolumePrincipled")
        pv.inputs["Density"].default_value = density
        pv.inputs["Color"].default_value = (*colr, 1)
        pv.inputs["Anisotropy"].default_value = aniso
        # density fades upwards
        tc = nt.nodes.new("ShaderNodeTexCoord")
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
        mr = nt.nodes.new("ShaderNodeMapRange")
        mr.inputs["From Min"].default_value = 1.0; mr.inputs["From Max"].default_value = 0.0
        mr.inputs["To Min"].default_value = 0.0; mr.inputs["To Max"].default_value = density
        nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
        nt.links.new(mr.outputs["Result"], pv.inputs["Density"])
        nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
        C.set_mats(me, [m])
        o = C.obj_from_mesh(name, me, col, loc=loc, scale=size)
        o.visible_shadow = False
        return o
    vbox("ATM_AbyssFog", (5200, 5200, 150), (0, 0, -150), 0.03, (0.015, 0.018, 0.026), 0.2, "M_FX_AbyssFog")
    vbox("ATM_MountainMist", (1400, 1400, 120), (0, 0, 20), 0.0022, (0.55, 0.6, 0.72), 0.3, "M_FX_Mist")
    vbox("ATM_SummitHaze", (900, 900, 140), (0, 0, 150), 0.0009, (0.6, 0.66, 0.8), 0.2, "M_FX_Haze")


def snow():
    col = C.coll("15_Atmosphere")
    # flake: tiny quad
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=0.035)
    me = C.mesh_from_bm(bm, "MSH_ATM_Flake")
    m = bpy.data.materials.get("M_FX_Snowflake") or bpy.data.materials.new("M_FX_Snowflake")
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (0.85, 0.88, 0.95, 1)
    b.inputs["Emission Color"].default_value = (0.6, 0.65, 0.75, 1)
    b.inputs["Emission Strength"].default_value = 0.25
    C.set_mats(me, [m])
    flake = C.obj_from_mesh("ATM_SnowFlake", me, col, loc=(0, 0, -900))
    flake.hide_render = True
    emitters = []
    for k, (cx, cy, cz, size) in enumerate(((-90, -220, 70, 260), (-160, -30, 160, 220), (-40, 40, 230, 200), (0, 0, 330, 900))):
        bm = bmesh.new()
        bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=size / 2)
        em_me = C.mesh_from_bm(bm, f"MSH_ATM_SnowEmitter{k}")
        em = C.obj_from_mesh(f"ATM_SnowEmitter_{k}", em_me, col, loc=(cx, cy, cz))
        em.hide_render = True
        ps = em.modifiers.new("Snow", "PARTICLE_SYSTEM").particle_system
        s = ps.settings
        s.name = f"PS_Snow{k}"
        s.count = 60000 if k < 3 else 40000
        s.frame_start = -300; s.frame_end = 200
        s.lifetime = 400
        s.normal_factor = 0.0
        s.factor_random = 0.6
        s.effector_weights.gravity = 0.025
        s.render_type = "OBJECT"
        s.instance_object = flake
        s.particle_size = 1.0
        s.size_random = 0.6
        s.use_rotations = True
        s.rotation_factor_random = 1.0
        ps.seed = 11 + k
        emitters.append(em)
    wd = bpy.data.objects.new("ATM_Wind", None)
    col.objects.link(wd)
    wd.location = (300, -200, 150)
    wd.rotation_euler = Vector((-0.8, 0.5, -0.15)).to_track_quat("Z", "Y").to_euler()
    bpy.context.view_layer.update()
    try:
        wd.field.type = "WIND"
    except Exception:
        with bpy.context.temp_override(object=wd):
            bpy.ops.object.forcefield_toggle()
        wd.field.type = "WIND"
    wd.field.strength = 2.5
    wd.field.noise = 1.2
    bpy.context.scene.frame_set(140)
    return emitters


# ------------------------------------------------------------ cameras
def look(name, loc, target, lens=35.0, ortho=None, col=None):
    cd = bpy.data.cameras.new(name)
    cd.lens = lens
    cd.clip_start = 0.1
    cd.clip_end = 9000
    if ortho:
        cd.type = "ORTHO"
        cd.ortho_scale = ortho
    o = bpy.data.objects.new(name, cd)
    (col or C.coll("19_Cameras")).objects.link(o)
    o.location = loc
    o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o


def cameras():
    D = C.derived()
    A = C.load_json("manifests/terrain_anchors.json")["anchors"]
    g = C.ground
    V = lambda a: Vector(a)
    out = {}
    # 01 overview: high oblique from the south-west, all three tiers + the road (ss-arena1 angle)
    out["CAM_01_Overview"] = look("CAM_01_Overview", polar3(-150, 760, 560), (-35, -30, 85), 40)
    # 02 top-down ortho
    out["CAM_02_TopDown"] = look("CAM_02_TopDown", (-40, -30, 900), (-40, -29.9, 0), 50, ortho=640)
    # 03 caravan at ground level: stand on the road just downhill of the platform, look up the road at the camp
    pf = D["platform"]["c"]
    S = _site(D)
    eye = S["p"](-15.0, 2.0); tgt = S["p"](-2.0, -3.0)
    out["CAM_03_Caravan"] = look("CAM_03_Caravan", (eye.x, eye.y, g(eye.x, eye.y) + 2.2), (tgt.x, tgt.y, g(tgt.x, tgt.y) + 1.0), 26)
    # 04 cliffside road: rock wall on the right, abyss on the left
    road = D["routes"]["ancient_road"]["pts"]
    q0 = min(road, key=lambda p: abs(p[3] - -70)); q1 = min(road, key=lambda p: abs(p[3] - -88))
    n0 = Vector((q0[0], q0[1], 0)).normalized()
    e = Vector((q0[0], q0[1], 0)) + n0 * 3.0
    out["CAM_04_CliffRoad"] = look("CAM_04_CliffRoad", (e.x, e.y, g(e.x, e.y) + 1.7), (q1[0], q1[1], q1[2] + 2.5), 24)
    # 05 aftermath: from the outer edge, looking back across the crater to the wall
    e = S["p"](7.0, 12.0); t = S["p"](-2.0, -6.0)
    out["CAM_05_Aftermath"] = look("CAM_05_Aftermath", (e.x, e.y, g(e.x, e.y) + 2.1), (t.x, t.y, g(t.x, t.y) + 0.4), 26)
    # 06 destroyed road + frozen ascent: from the road before the gap, looking at the gap and up the slope
    lo, hi = sorted(D["routes"]["ancient_road"]["collapsed"])
    qa = min(road, key=lambda p: abs(p[3] - (hi + 9)))
    qb = min(road, key=lambda p: abs(p[3] - (lo + hi) / 2))
    na = Vector((qa[0], qa[1], 0)).normalized()
    e = Vector((qa[0], qa[1], 0)) + na * 3.2
    out["CAM_06_DestroyedRoad"] = look("CAM_06_DestroyedRoad", (e.x, e.y, g(e.x, e.y) + 2.0), (qb[0] * 0.92, qb[1] * 0.92, qb[2] + 14), 22)
    # 07 pilgrim path + terrace: on the path, looking at the terrace and the stair beyond
    pil = D["routes"]["pilgrim_path"]["pts"]
    qp = pil[int(len(pil) * 0.62)]
    tr = D["terrace"]["c"]
    out["CAM_07_PilgrimTerrace"] = look("CAM_07_PilgrimTerrace", (qp[0], qp[1], qp[2] + 3.5), (tr.x, tr.y, tr.z + 9), 24)
    # 08 staircase: from the terrace floor looking up the flight
    st = D["stair"]
    e = st["a"] - Vector((st["dir"].x, st["dir"].y, 0)) * 9.0
    out["CAM_08_Staircase"] = look("CAM_08_Staircase", (e.x, e.y, st["a"].z + 1.7), (st["b"].x, st["b"].y, st["b"].z + 6), 26)
    # 09 courtyard + temple: from the stair top (like the statue courtyard reference)
    e = st["b"] + Vector((st["dir"].x, st["dir"].y, 0)) * 2.0
    tf = D["temple"]
    tt = tf["front"] + Vector((tf["axis"].x, tf["axis"].y, 0)) * 4.0
    out["CAM_09_CourtyardTemple"] = look("CAM_09_CourtyardTemple", (e.x, e.y, e.z + 1.8), (tt.x, tt.y, tt.z + 11), 24)
    # 10 interior: inside the nave, looking to the altar under the dome
    ax = Vector((tf["axis"].x, tf["axis"].y, 0))
    e = tf["front"] + ax * 24.0 + Vector((tf["side"].x, tf["side"].y, 0)) * -4.0
    t = tf["front"] + ax * 48.5
    out["CAM_10_TempleInterior"] = look("CAM_10_TempleInterior", (e.x, e.y, e.z + 2.4 + 1.7), (t.x, t.y, t.z + 2.4 + 8.0), 16)
    return out


def polar3(theta, r, z):
    p = C.polar(theta, r)
    return (p.x, p.y, z)


def _site(D):
    pf = D["platform"]["c"]
    road = D["routes"]["ancient_road"]["pts"]
    i = min(range(len(road)), key=lambda j: (road[j][0] - pf.x) ** 2 + (road[j][1] - pf.y) ** 2)
    a, b = road[max(0, i - 2)], road[min(len(road) - 1, i + 2)]
    t = Vector((b[0] - a[0], b[1] - a[1], 0)).normalized()
    n = Vector((-t.y, t.x, 0))
    if n.dot(Vector((pf.x, pf.y, 0))) < 0:
        n = -n
    c = Vector((pf.x, pf.y, 0))
    return {"p": lambda x, y: c + t * x + n * y}


def render_settings(samples=48):
    sc = bpy.context.scene
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            sc.render.engine = eng
            break
        except Exception:
            continue
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    ee = sc.eevee
    for attr, val in (("taa_render_samples", samples), ("use_shadows", True), ("volumetric_tile_size", "4"),
                      ("volumetric_end", 2500.0), ("volumetric_start", 0.5), ("use_volumetric_shadows", True),
                      ("volumetric_samples", 48), ("use_gtao", True), ("gtao_distance", 2.0), ("use_raytracing", True),
                      ("shadow_ray_count", 2), ("shadow_step_count", 8)):
        try:
            setattr(ee, attr, val)
        except Exception:
            pass
    vs = sc.view_settings
    try:
        vs.view_transform = "AgX"
        vs.look = "AgX - Medium High Contrast"
    except Exception:
        try:
            vs.view_transform = "Filmic"
        except Exception:
            pass
    vs.exposure = 1.0
    sc.render.image_settings.file_format = "PNG"


def render_all(names=None, res=(1920, 1080), samples=48):
    sc = bpy.context.scene
    render_settings(samples)
    sc.render.resolution_x, sc.render.resolution_y = res
    car = C.load_module("03_caravan")
    os.makedirs(C.P("previews", "cinematic"), exist_ok=True)
    done = []
    for o in sorted(C.coll("19_Cameras").objects, key=lambda x: x.name):
        if names and o.name not in names:
            continue
        car.set_state("post" if "Aftermath" in o.name else "pre")
        sc.camera = o
        sc.render.filepath = C.P("previews", "cinematic", o.name.replace("CAM_", "") + ".png")
        bpy.ops.render.render(write_still=True)
        done.append(sc.render.filepath)
    car.set_state("pre")
    return done


def build():
    C.clear_colls(OWN)
    for m in ("M_FX_Moon", "M_FX_MoonShadow"):
        pass
    world()
    moon_and_sky()
    n = fires()
    interior_bounce()
    fog_volumes()
    snow()
    cams = cameras()
    render_settings()
    data = {"moon": {"direction_to_moon": list(MOON_DIR), "energy": 3.0, "colour": [0.66, 0.74, 0.95], "phase": "thin crescent (ch.10)"},
            "fires": n, "fog": ["ATM_AbyssFog 0.02 (black sea of nothingness)", "ATM_MountainMist 0.0022", "ATM_SummitHaze 0.0009"],
            "snow": "4 particle emitters, wind field ATM_Wind", "cameras": sorted(cams.keys()),
            "visibility_note": "exposure +1.0 AgX keeps paths readable; fire lights capped at 40 m cutoff"}
    C.save_json("manifests/lighting.json", data)
    C.update_task(AGENT, "built", {"fires": n, "cameras": len(cams)})
    C.log(AGENT, f"lighting built: {n} fires, {len(cams)} cameras")
    return data


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
        C.load_module("02_terrain").build()
    build()
    if standalone:
        C.save_blend_copy("assets/lighting.blend")


if __name__ == "__main__":
    main(standalone=True)
