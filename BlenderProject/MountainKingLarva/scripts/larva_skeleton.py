# Blender rest-pose joints (metres, Blender axes: +X = creature's left, -Y = forward, +Z = up)
J = {
 "root": (0,0.10,0.0),
 "pelvis": (0,0.17,0.96), "spine1": (0,0.08,1.10), "spine2": (0,-0.02,1.24), "spine3": (0,-0.13,1.36),
 "chest": (0,-0.24,1.43), "neck1": (0,-0.38,1.46), "neck2": (0,-0.50,1.48), "head": (0,-0.60,1.49), "head_end": (0,-0.86,1.52),
 "jaw": (0,-0.62,1.37), "jaw_end": (0,-0.80,1.04),
 "shoulder.L": (0.12,-0.22,1.40), "upperarm.L": (0.42,-0.28,1.30), "forearm.L": (0.55,-0.40,0.90),
 "hand.L": (0.58,-0.56,0.46), "hand_end.L": (0.55,-0.62,0.27),
 "thigh.L": (0.24,0.13,0.88), "shin.L": (0.32,-0.10,0.52), "foot.L": (0.34,0.28,0.27), "toe.L": (0.37,0.06,0.06), "toe_end.L": (0.38,-0.10,0.03),
}
TAIL = [(0,0.33,0.82),(0,0.45,0.62),(0,0.58,0.46),(0,0.72,0.35),(0,0.86,0.29),(0,1.00,0.26),(0,1.14,0.245),(0,1.28,0.24),(0,1.41,0.24),(0,1.51,0.24),(0,1.585,0.24)]
FINGERS = {  # per finger: base (on the hand end), knuckle, claw tip (left side; mirrored for right)
 "1": [(0.51,-0.63,0.26),(0.50,-0.67,0.18),(0.49,-0.62,0.10)],
 "2": [(0.56,-0.63,0.25),(0.56,-0.67,0.17),(0.56,-0.60,0.09)],
 "3": [(0.61,-0.61,0.26),(0.62,-0.65,0.18),(0.63,-0.60,0.10)],
}

import bpy, mathutils

def build_armature(name="Larva_Rig"):
    """Creates the deform skeleton (48 bones) in rest pose. Unity side: Generic rig, root = Root."""
    if name in bpy.data.objects:
        bpy.data.objects.remove(bpy.data.objects[name], do_unlink=True)
    arm = bpy.data.armatures.new(name); ob = bpy.data.objects.new(name, arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.view_layer.objects: o.select_set(o == ob)
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.edit_bones
    V = lambda p: mathutils.Vector(p)
    def bone(n, h, t, parent=None, connect=False):
        b = eb.new(n); b.head = V(h); b.tail = V(t)
        if parent: b.parent = eb[parent]; b.use_connect = connect
        return b
    bone("Root", J["root"], (0, -0.30, 0.0))
    bone("Pelvis", J["pelvis"], J["spine1"], "Root")
    chain = [("Spine1", "spine1", "spine2"), ("Spine2", "spine2", "spine3"), ("Spine3", "spine3", "chest"),
             ("Chest", "chest", "neck1"), ("Neck1", "neck1", "neck2"), ("Neck2", "neck2", "head"), ("Head", "head", "head_end")]
    prev = "Pelvis"
    for n, a, b in chain:
        bone(n, J[a], J[b], prev, True); prev = n
    bone("Jaw", J["jaw"], J["jaw_end"], "Head")
    for side, sx in ((".L", 1), (".R", -1)):
        M = lambda p: (p[0] * sx, p[1], p[2])
        bone("Shoulder" + side, M(J["shoulder.L"]), M(J["upperarm.L"]), "Chest")
        bone("UpperArm" + side, M(J["upperarm.L"]), M(J["forearm.L"]), "Shoulder" + side, True)
        bone("Forearm" + side, M(J["forearm.L"]), M(J["hand.L"]), "UpperArm" + side, True)
        bone("Hand" + side, M(J["hand.L"]), M(J["hand_end.L"]), "Forearm" + side, True)
        for f, pts in FINGERS.items():
            bone(f"Finger{f}_1{side}", M(pts[0]), M(pts[1]), "Hand" + side)
            bone(f"Finger{f}_2{side}", M(pts[1]), M(pts[2]), f"Finger{f}_1{side}", True)
        bone("Thigh" + side, M(J["thigh.L"]), M(J["shin.L"]), "Pelvis")
        bone("Shin" + side, M(J["shin.L"]), M(J["foot.L"]), "Thigh" + side, True)
        bone("Foot" + side, M(J["foot.L"]), M(J["toe.L"]), "Shin" + side, True)
        bone("Toe" + side, M(J["toe.L"]), M(J["toe_end.L"]), "Foot" + side, True)
    prev = "Pelvis"
    for i in range(len(TAIL) - 1):
        n = f"Tail{i + 1:02d}"; bone(n, TAIL[i], TAIL[i + 1], prev, i > 0); prev = n
    # rolls: the body and tail face up (local Z up), the limbs face forward
    for b in eb: b.select = False
    for b in eb:
        b.select = b.name.startswith(("Root", "Pelvis", "Spine", "Chest", "Neck", "Head", "Jaw", "Tail"))
    bpy.ops.armature.calculate_roll(type='GLOBAL_POS_Z')
    for b in eb: b.select = not b.select
    bpy.ops.armature.calculate_roll(type='GLOBAL_NEG_Y')
    bpy.ops.object.mode_set(mode='OBJECT')
    ob.show_in_front = True
    return ob

# ---------------------------------------------------------------------------------------------------------------
# skinning: the AI-generated mesh is many loose shells, so Blender's heat weighting fails; weights come from the
# distance to each bone's capsule (bone segment minus its thickness), left/right masked, then smoothed.
RADIUS = {"Pelvis": .30, "Spine": .30, "Chest": .30, "Neck": .15, "Head": .15, "Jaw": .08, "Shoulder": .15,
          "UpperArm": .10, "Forearm": .08, "Hand": .06, "Finger": .02, "Thigh": .14, "Shin": .09, "Foot": .06, "Toe": .04}

def bone_radius(name):
    if name.startswith("Tail"):
        i = int(name[4:6]); return 0.13 - 0.009 * (i - 1)
    for k, r in RADIUS.items():
        if name.startswith(k): return r
    return 0.08

def skin(mesh_ob, rig_ob, falloff=0.05, max_infl=4, smooth_iters=3):
    import numpy as np
    me = mesh_ob.data; n = len(me.vertices)
    co = np.empty(n * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    mw = np.array(mesh_ob.matrix_world, np.float32); co = co @ mw[:3, :3].T + mw[:3, 3]
    bones = [b for b in rig_ob.data.bones if b.name != "Root"]
    D = np.empty((n, len(bones)), np.float32)
    for j, b in enumerate(bones):
        h = np.array(rig_ob.matrix_world @ b.head_local, np.float32); t = np.array(rig_ob.matrix_world @ b.tail_local, np.float32)
        ab = t - h; L2 = max(float(ab @ ab), 1e-8)
        u = np.clip(((co - h) @ ab) / L2, 0, 1)
        d = np.linalg.norm(co - (h + u[:, None] * ab), axis=1) - bone_radius(b.name)
        if b.name.endswith(".L"): d[co[:, 0] < -0.02] = 9.0
        if b.name.endswith(".R"): d[co[:, 0] > 0.02] = 9.0
        D[:, j] = d
    dmin = D.min(1, keepdims=True)
    W = np.exp(-(D - dmin) / falloff); W[D - dmin > 6 * falloff] = 0
    # keep the strongest max_infl
    if W.shape[1] > max_infl:
        idx = np.argsort(-W, axis=1)[:, max_infl:]
        np.put_along_axis(W, idx, 0, axis=1)
    W /= W.sum(1, keepdims=True)
    mesh_ob.vertex_groups.clear()
    groups = [mesh_ob.vertex_groups.new(name=b.name) for b in bones]
    for j, g in enumerate(groups):
        nz = np.nonzero(W[:, j] > 0.001)[0]
        for w in np.unique(np.round(W[nz, j], 3)):
            sel = nz[np.round(W[nz, j], 3) == w]
            g.add(sel.tolist(), float(w), 'REPLACE')
    # smooth + limit + normalise (Blender operators)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    mesh_ob.select_set(True); bpy.context.view_layer.objects.active = mesh_ob
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.5, repeat=smooth_iters)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=max_infl)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    # armature modifier + parent
    for m in list(mesh_ob.modifiers):
        if m.type == 'ARMATURE': mesh_ob.modifiers.remove(m)
    mod = mesh_ob.modifiers.new("Armature", 'ARMATURE'); mod.object = rig_ob
    mesh_ob.parent = rig_ob; mesh_ob.matrix_parent_inverse = rig_ob.matrix_world.inverted()
    return len(bones)

# ---------------------------------------------------------------------------------------------------------------
# deformation test poses (world-axis rotations about each bone's head; parents first)
POSES = {
    "neutral": [],
    "jaw_closed": [("Jaw", "X", -42)],
    "leap_anticipation": [("Root", "T", (0, 0.05, -0.22)), ("Spine2", "X", 8), ("Chest", "X", 10), ("Neck1", "X", 12), ("Head", "X", -18),
                          ("Thigh.L", "X", -35), ("Thigh.R", "X", -35), ("Shin.L", "X", 55), ("Shin.R", "X", 55),
                          ("Foot.L", "X", -30), ("Foot.R", "X", -30),
                          ("UpperArm.L", "X", -25), ("UpperArm.R", "X", -25), ("Forearm.L", "X", 35), ("Forearm.R", "X", 35),
                          ("Tail01", "X", 22), ("Tail03", "X", 15), ("Tail05", "X", 12), ("Tail07", "X", 10)],
    "lunge_stretch": [("Root", "T", (0, -0.25, -0.05)), ("Pelvis", "X", -8), ("Spine2", "X", -10), ("Chest", "X", -8), ("Head", "X", 12),
                      ("UpperArm.L", "X", -75), ("UpperArm.R", "X", -75), ("Forearm.L", "X", -20), ("Forearm.R", "X", -20),
                      ("Thigh.L", "X", 35), ("Thigh.R", "X", 35), ("Shin.L", "X", -20), ("Shin.R", "X", -20),
                      ("Tail01", "X", 15), ("Tail04", "X", 8)],
    "claw_swipe_R": [("Spine3", "Z", -18), ("Chest", "Z", -12), ("Shoulder.R", "Y", -25), ("UpperArm.R", "X", -100), ("UpperArm.R", "Z", -40),
                     ("Forearm.R", "X", -25), ("Head", "Z", -15), ("Jaw", "X", -15)],
    "tail_sweep": [("Spine2", "Z", 10), ("Tail01", "Z", 25), ("Tail03", "Z", 20), ("Tail05", "Z", 20), ("Tail07", "Z", 18), ("Tail09", "Z", 15),
                   ("Tail01", "X", -15)],
}

def apply_pose(rig_ob, name):
    import math
    pb_all = rig_ob.pose.bones
    for pb in pb_all:
        pb.matrix_basis = mathutils.Matrix.Identity(4)
    bpy.context.view_layer.update()
    for bname, axis, val in POSES[name]:
        pb = pb_all[bname]
        if axis == "T":
            m = pb.matrix.copy(); m.translation += mathutils.Vector(val); pb.matrix = m
        else:
            ax = {"X": (1, 0, 0), "Y": (0, 1, 0), "Z": (0, 0, 1)}[axis]
            head = pb.matrix.translation.copy()
            R = mathutils.Matrix.Rotation(math.radians(val), 4, mathutils.Vector(ax))
            pb.matrix = mathutils.Matrix.Translation(head) @ R @ mathutils.Matrix.Translation(-head) @ pb.matrix
        bpy.context.view_layer.update()

# ---------------------------------------------------------------------------------------------------------------
# animator controls (never exported: FBX export uses deform bones only)
def add_controls(rig_ob):
    """IK targets + poles for the four limbs, a body control and a look target. Constraints start at influence 0
    (FK poses keep working); the gait / clip authoring turns them on and bakes the result to the deform bones."""
    bpy.context.view_layer.objects.active = rig_ob
    for o in bpy.context.view_layer.objects: o.select_set(o == rig_ob)
    bpy.ops.object.mode_set(mode='EDIT'); eb = rig_ob.data.edit_bones
    for b in [b for b in eb if b.name.startswith("CTRL_")]: eb.remove(b)
    def ctrl(n, h, t, parent="Root"):
        b = eb.new(n); b.head = mathutils.Vector(h); b.tail = mathutils.Vector(t); b.use_deform = False
        b.parent = eb[parent] if parent else None; return b
    for side, sx in ((".L", 1), (".R", -1)):
        hand = eb["Hand" + side].head.copy(); foot = eb["Foot" + side].head.copy(); toe = eb["Toe" + side].head.copy()
        ctrl("CTRL_HandIK" + side, hand, hand + mathutils.Vector((0, -0.12, 0)))
        ctrl("CTRL_ArmPole" + side, eb["Forearm" + side].head + mathutils.Vector((0.15 * sx, 0.45, 0)), eb["Forearm" + side].head + mathutils.Vector((0.15 * sx, 0.55, 0)))
        ctrl("CTRL_FootIK" + side, foot, foot + mathutils.Vector((0, -0.12, 0)))
        ctrl("CTRL_LegPole" + side, eb["Shin" + side].head + mathutils.Vector((0, -0.5, 0)), eb["Shin" + side].head + mathutils.Vector((0, -0.6, 0)))
    ctrl("CTRL_Look", eb["Head"].tail + mathutils.Vector((0, -1.5, 0)), eb["Head"].tail + mathutils.Vector((0, -1.6, 0)))
    bpy.ops.object.mode_set(mode='POSE'); pb = rig_ob.pose.bones
    for side in (".L", ".R"):
        for bone, tgt, pole, chain in (("Forearm" + side, "CTRL_HandIK" + side, "CTRL_ArmPole" + side, 2),
                                       ("Shin" + side, "CTRL_FootIK" + side, "CTRL_LegPole" + side, 2)):
            for c in list(pb[bone].constraints): pb[bone].constraints.remove(c)
            k = pb[bone].constraints.new('IK'); k.target = rig_ob; k.subtarget = tgt; k.pole_target = rig_ob; k.pole_subtarget = pole
            k.chain_count = chain; k.influence = 0.0; k.name = "IK"
    for c in list(pb["Head"].constraints): pb["Head"].constraints.remove(c)
    d = pb["Head"].constraints.new('DAMPED_TRACK'); d.target = rig_ob; d.subtarget = "CTRL_Look"; d.track_axis = 'TRACK_Y'; d.influence = 0.0; d.name = "Look"
    bpy.ops.object.mode_set(mode='OBJECT')
    return [b.name for b in rig_ob.data.bones if b.name.startswith("CTRL_")]


def make_lods(lod0, targets=(("Larva_LOD1", 18000), ("Larva_LOD2", 7000), ("Larva_LOD3", 2500))):
    out = {}
    for name, tris in targets:
        if name in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[name], do_unlink=True)
        o = lod0.copy(); o.data = lod0.data.copy(); o.name = name; o.data.name = name
        for c in lod0.users_collection: c.objects.link(o)
        d = o.modifiers.new("Dec", "DECIMATE"); d.decimate_type = 'COLLAPSE'; d.ratio = tris / 40000; d.use_collapse_triangulate = True
        for x in bpy.context.view_layer.objects: x.select_set(False)
        o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_move_to_index(modifier="Dec", index=0); bpy.ops.object.modifier_apply(modifier="Dec")
        bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
        bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
        bpy.ops.object.mode_set(mode='OBJECT')
        out[name] = sum(len(p.vertices) - 2 for p in o.data.polygons)
    return out
