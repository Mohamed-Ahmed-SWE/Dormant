"""AGENT 06 - Lighting and atmosphere (v2: full moon, torches, valley mist, the reference's camera set).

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
OWN = ["04_Lighting/Moon", "04_Lighting/Torches_Fires", "04_Lighting/Area_Lights", "04_Lighting/Volumetrics_Fog", "08_Gameplay/Cameras"]

MOON_DIR = Vector((-0.55, -0.45, 0.70)).normalized()   # light comes from the south-west, high: lights the trail face
MOON_DISC_DIR = Vector((-0.45, 0.75, 0.48)).normalized()  # where the full moon is drawn in the sky (upper left of the overview)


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
    col = C.coll("04_Lighting/Moon")
    ld = bpy.data.lights.new("LGT_Moonlight", "SUN")
    ld.energy = 3.0
    ld.color = (0.78, 0.83, 0.95)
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
    acol = C.coll("04_Lighting/Moon")
    dist = 5200.0
    center = MOON_DISC_DIR * dist
    mm = bpy.data.materials.get("M_FX_Moon") or bpy.data.materials.new("M_FX_Moon")
    mm.use_nodes = True
    b = mm.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (0, 0, 0, 1)
    b.inputs["Emission Color"].default_value = (0.85, 0.9, 1.0, 1)
    b.inputs["Emission Strength"].default_value = 9.0
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, radius=95.0, segments=48)
    me = C.mesh_from_bm(bm, "MSH_ATM_Moon")
    C.set_mats(me, [mm])
    ob = C.obj_from_mesh("ATM_Moon", me, acol, loc=center)
    ob.rotation_euler = (-MOON_DISC_DIR).to_track_quat("Z", "Y").to_euler()
    ob.visible_shadow = False
    return o


def fires():
    bpy.context.view_layer.update()
    col = C.coll("04_Lighting/Torches_Fires")
    n = 0
    for o in list(bpy.data.objects):
        if not o.name.startswith(("FIRE_", "TORCH_")):
            continue
        torch = o.name.startswith("TORCH_")
        kind = o.get("fn_fire", "torch" if torch else "campfire")
        energy = {"bonfire": 1400, "campfire": 400, "brazier": 500, "torch": 160}.get(kind, 300)
        ld = bpy.data.lights.new("FX_" + o.name, "POINT")
        ld.energy = energy
        ld.color = (1.0, 0.56, 0.26)
        ld.shadow_soft_size = 0.3
        try:
            ld.use_custom_distance = True
            ld.cutoff_distance = 25 if torch else 40
            ld.use_shadow = not torch
        except Exception:
            pass
        lo = bpy.data.objects.new("FX_" + o.name, ld)
        lo.location = o.matrix_world.translation + Vector((0, 0, 0.25))
        col.objects.link(lo)
        n += 1
    return n


def fog_volumes():
    col = C.coll("04_Lighting/Volumetrics_Fog")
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
    vbox("ATM_ValleyMist", (1600, 1600, 40), (0, 0, 8), 0.012, (0.62, 0.68, 0.82), 0.3, "M_FX_ValleyMist")
    vbox("ATM_Haze", (1800, 1800, 220), (0, 0, 110), 0.0012, (0.6, 0.66, 0.8), 0.2, "M_FX_Haze")


def snow():
    col = C.coll("04_Lighting/Volumetrics_Fog")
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
    for k, (cx, cy, cz, size) in enumerate(((0, -140, 60, 120), (0, -40, 110, 260), (0, 90, 170, 260), (0, 0, 240, 700))):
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
    (col or C.coll("08_Gameplay/Cameras")).objects.link(o)
    o.location = loc
    o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o


def cameras():
    st = C.layout_state()
    g = C.ground
    out = {}
    tr = st["trail"]
    cx, cy = st["camp"]["c"]
    sx, sy = st["summit"]["c"]; sz = st["summit"]["z"]
    ox, oy = st["outpost"]["c"]; oz = st["outpost"]["z"]
    # 00 overview like the reference: from the south, above the camp, the whole mountain in frame
    out["CAM_00_Overview"] = look("CAM_00_Overview", (60, -300, 170), (-5, 10, 50), 32)
    out["CAM_01_TopDown"] = look("CAM_01_TopDown", (0, 0, 600), (0, 0.1, 0), 50, ortho=410)
    # 1 slave caravan camp
    out["CAM_02_CaravanCamp"] = look("CAM_02_CaravanCamp", (cx + 20, cy - 20, g(cx + 20, cy - 20) + 6), (cx - 3, cy + 2, g(cx, cy) + 1.0), 26)
    # 2 frozen trail (from a switchback, looking up the trail to the mountain)
    k = len(tr) // 2
    a, b = tr[k], tr[min(len(tr) - 1, k + 40)]
    out["CAM_03_FrozenTrail"] = look("CAM_03_FrozenTrail", (a[0], a[1], a[2] + 2.2), (b[0], b[1], b[2] + 6.0), 22)
    # 3 mountain outpost
    out["CAM_04_Outpost"] = look("CAM_04_Outpost", (tr[-25][0], tr[-25][1], tr[-25][2] + 3.5), (ox, oy, oz + 1.5), 24)
    # 4 ancient staircase (from the outpost floor, looking up the flights)
    F = st["stairs"]["flights"]
    A = F[0]
    p0 = Vector((A["p0"][0], A["p0"][1], A["z0"])); d = Vector((A["dir"][0], A["dir"][1], 0))
    e = p0 - d * 8 + Vector((4.0, 0, 2.5))
    t = Vector((F[2]["p1"][0], F[2]["p1"][1], F[2]["z1"] + 3))
    out["CAM_05_Staircase"] = look("CAM_05_Staircase", tuple(e), tuple(t), 24)
    # 5 summit sanctuary (from the stair top)
    B = F[-1]
    e = Vector((B["p1"][0], B["p1"][1], B["z1"] + 2.0)) - Vector((B["dir"][0], B["dir"][1], 0)) * 1.0
    out["CAM_06_SummitSanctuary"] = look("CAM_06_SummitSanctuary", tuple(e), (sx, sy, sz + 4.0), 22)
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
    os.makedirs(C.P("previews", "cinematic"), exist_ok=True)
    done = []
    for o in sorted(C.coll("08_Gameplay/Cameras").objects, key=lambda x: x.name):
        if names and o.name not in names:
            continue
        sc.camera = o
        sc.render.filepath = C.P("previews", "cinematic", o.name.replace("CAM_", "") + ".png")
        bpy.ops.render.render(write_still=True)
        done.append(sc.render.filepath)
    return done


def build():
    C.clear_colls(OWN)
    world()
    moon_and_sky()
    n = fires()
    fog_volumes()
    snow()
    cams = cameras()
    render_settings()
    data = {"moon": {"direction_to_moon": list(MOON_DIR), "energy": 3.0, "colour": [0.78, 0.83, 0.95], "phase": "full (reference)"},
            "fires": n, "fog": ["ATM_ValleyMist 0.012", "ATM_Haze 0.0012"],
            "snow": "4 particle emitters, wind field ATM_Wind", "cameras": sorted(cams.keys()),
            "visibility_note": "exposure +1.0 AgX keeps paths readable; fire lights capped at 40 m cutoff"}
    C.save_json("manifests/lighting.json", data)
    C.update_task(AGENT, "built", {"fires": n, "cameras": len(cams)})
    C.log(AGENT, f"lighting built: {n} fires, {len(cams)} cameras")
    return data


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
        C.load_module("02_environment").build()
    build()
    if standalone:
        C.save_blend_copy("assets/lighting.blend")


if __name__ == "__main__":
    main(standalone=True)
