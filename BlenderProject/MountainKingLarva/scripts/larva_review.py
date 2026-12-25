"""Phase 1 review set for the Mountain King's Larva: proxy volumes, the player for scale, the 5 m road, renders."""
import bpy, mathutils, math, os, json

OUT = r"C:\Dormant\Dormant\BlenderProject\MountainKingLarva\review"
# Blender coordinates (+X creature's left, -Y forward, +Z up). Unity = (-x, z, -y) after the FBX export.
NAV = {"center": (0.0, -0.15, 0.0), "radius": 0.6, "height": 1.7}
HURT = [  # name, kind, a, b, radius, damage multiplier
    ("Head", "sphere", (0, -0.70, 1.48), None, 0.20, 1.40),
    ("Mouth", "sphere", (0, -0.74, 1.22), None, 0.14, 1.75),
    ("Torso", "capsule", (0, 0.10, 1.02), (0, -0.30, 1.32), 0.30, 1.00),
    ("Underside", "capsule", (0, 0.05, 0.80), (0, -0.25, 0.98), 0.17, 1.30),
    ("Spine", "capsule", (0, 0.12, 1.42), (0, -0.40, 1.68), 0.17, 0.60),
    ("Forelimb.L", "capsule", (0.45, -0.30, 1.25), (0.57, -0.55, 0.35), 0.12, 0.90),
    ("Forelimb.R", "capsule", (-0.45, -0.30, 1.25), (-0.57, -0.55, 0.35), 0.12, 0.90),
    ("Hindlimb.L", "capsule", (0.25, 0.10, 0.85), (0.33, 0.20, 0.15), 0.13, 1.00),
    ("Hindlimb.R", "capsule", (-0.25, 0.10, 0.85), (-0.33, 0.20, 0.15), 0.13, 1.00),
    ("Tail_A", "capsule", (0, 0.33, 0.82), (0, 0.72, 0.35), 0.12, 0.50),
    ("Tail_B", "capsule", (0, 0.72, 0.35), (0, 1.20, 0.25), 0.09, 0.50),
    ("Tail_C", "capsule", (0, 1.20, 0.25), (0, 1.58, 0.24), 0.06, 0.50),
]

def _coll(name):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if c.name not in bpy.context.scene.collection.children: bpy.context.scene.collection.children.link(c)
    return c

def _mat(name, rgba):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = rgba; return m

def build_proxies():
    col = _coll("Proxies")
    for o in list(col.objects): bpy.data.objects.remove(o, do_unlink=True)
    hurt = _mat("PX_Hurt", (0.95, 0.35, 0.25, 1)); weak = _mat("PX_Weak", (1.0, 0.85, 0.1, 1)); armor = _mat("PX_Armor", (0.3, 0.5, 1.0, 1))
    nav = _mat("PX_Nav", (0.2, 1.0, 0.45, 1))
    def put(o, m):
        for c in list(o.users_collection): c.objects.unlink(o)
        col.objects.link(o); o.data.materials.append(m); o.color = m.diffuse_color
    for name, kind, a, b, r, mult in HURT:
        m = weak if mult > 1.2 else armor if mult < 0.8 else hurt
        if kind == "sphere":
            bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=a, segments=16, ring_count=8)
        else:
            A, B = mathutils.Vector(a), mathutils.Vector(b); L = (B - A).length
            bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=L, location=(A + B) / 2, vertices=16)
            o = bpy.context.active_object
            o.rotation_euler = (B - A).to_track_quat('Z', 'Y').to_euler()
        o = bpy.context.active_object; o.name = "PX_" + name; put(o, m)
    bpy.ops.mesh.primitive_cylinder_add(radius=NAV["radius"], depth=NAV["height"], location=(NAV["center"][0], NAV["center"][1], NAV["height"] / 2), vertices=32)
    o = bpy.context.active_object; o.name = "PX_NavFootprint"; put(o, nav)
    return col

def road_and_player(player_name="NaelNew", player_rig="Rig", height=1.82):
    col = _coll("Context")
    p = bpy.data.objects.get(player_name); r = bpy.data.objects.get(player_rig)
    if p and r:
        bpy.context.view_layer.update()
        zs = [(p.matrix_world @ mathutils.Vector(c)).z for c in p.bound_box]
        s = height / (max(zs) - min(zs))
        r.scale = (r.scale[0] * s, r.scale[1] * s, r.scale[2] * s); r.location = (1.55, -0.6, 0)
    if "CTX_Road" not in bpy.data.objects:
        bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, -0.005))
        o = bpy.context.active_object; o.name = "CTX_Road"; o.scale = (5.0, 9.0, 1)
        for c in list(o.users_collection): c.objects.unlink(o)
        col.objects.link(o); o.data.materials.append(_mat("CTX_RoadMat", (0.32, 0.30, 0.28, 1)))
        # the turn-in-place sweep (head to tail tip around the nav centre)
        bpy.ops.mesh.primitive_circle_add(radius=1.75, location=(0, -0.15, 0.002), vertices=64, fill_type='NOTHING')
        c = bpy.context.active_object; c.name = "CTX_TurnSweep"
        for cc in list(c.users_collection): cc.objects.unlink(c)
        col.objects.link(c)
    return col

def cam_shot(name, loc, target, ortho=None, res=(1000, 1000), lens=50):
    sc = bpy.context.scene; cam = bpy.data.objects["RevCam"]
    cam.data.type = 'ORTHO' if ortho else 'PERSP'
    if ortho: cam.data.ortho_scale = ortho
    else: cam.data.lens = lens
    cam.location = loc
    cam.rotation_euler = (mathutils.Vector(target) - mathutils.Vector(loc)).normalized().to_track_quat('-Z', 'Y').to_euler()
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)

def write_contract(path):
    data = {"nav": NAV, "hurtboxes": [dict(name=n, kind=k, a=a, b=b, radius=r, multiplier=m) for n, k, a, b, r, m in HURT]}
    with open(path, "w") as f: json.dump(data, f, indent=1)
