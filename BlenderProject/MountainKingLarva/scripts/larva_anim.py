"""Mountain King's Larva - AGENT 05 animation library (Phase 4 core set).

In-place clips (root motion OFF: the brain owns all displacement), 30 fps.
Locomotion comes from a gait generator: each limb's IK target stays fixed on the ground through its stance (moving
backwards at exactly the clip's nominal speed), so feet do not slide when the brain plays the clip at
rate = velocity / nominal speed. Attacks and reactions are key poses; their frames follow shared/combat_contract.json.
All clips key every deform bone plus the IK targets and IK influences, so actions never leak into each other.
"""
import bpy, math, mathutils, json, os
from mathutils import Vector, Matrix

FPS = 30
LIMBS = {"FL": ("CTRL_HandIK.L", "Forearm.L"), "FR": ("CTRL_HandIK.R", "Forearm.R"),
         "HL": ("CTRL_FootIK.L", "Shin.L"), "HR": ("CTRL_FootIK.R", "Shin.R")}
PLANT = {"FL": Vector((0.54, -0.42, 0.38)), "FR": Vector((-0.54, -0.42, 0.38)),   # forelimbs under the shoulders (arm reach)
         "HL": Vector((0.34, 0.28, 0.27)), "HR": Vector((-0.34, 0.28, 0.27))}
STANCE = {"pelvis": (0, 0.02, -0.12), "rot": [("Spine2", "X", 11), ("Chest", "X", 14), ("Neck1", "X", -14), ("Head", "X", -9)]}   # predatory crouch: shoulders at ~1.1 m
EVENTS = {}

# ------------------------------------------------------------------------------------------------- pose machinery
def _reset(rig):
    for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()

def _rot(rig, bone, axis, deg):
    pb = rig.pose.bones[bone]; head = pb.matrix.translation.copy()
    ax = {"X": (1, 0, 0), "Y": (0, 1, 0), "Z": (0, 0, 1)}[axis]
    R = Matrix.Rotation(math.radians(deg), 4, Vector(ax))
    pb.matrix = Matrix.Translation(head) @ R @ Matrix.Translation(-head) @ pb.matrix
    bpy.context.view_layer.update()

def _move(rig, bone, d):
    pb = rig.pose.bones[bone]; m = pb.matrix.copy(); m.translation += Vector(d); pb.matrix = m; bpy.context.view_layer.update()

def _target(rig, ctrl, pos):
    pb = rig.pose.bones[ctrl]; m = pb.matrix.copy(); m.translation = Vector(pos); pb.matrix = m; bpy.context.view_layer.update()

ORDER = ["Pelvis", "Spine1", "Spine2", "Spine3", "Chest", "Neck1", "Neck2", "Head", "Jaw"]
def _sorted_rots(rots):
    def key(r):
        b = r[0]
        if b in ORDER: return (0, ORDER.index(b))
        if b.startswith("Tail"): return (1, int(b[4:6]))
        return (2, ["Shoulder", "UpperArm", "Forearm", "Hand", "Finger", "Thigh", "Shin", "Foot", "Toe"].index(next(p for p in ["Shoulder", "UpperArm", "Forearm", "Hand", "Finger", "Thigh", "Shin", "Foot", "Toe"] if b.startswith(p))))
    return sorted(rots, key=key)

def pose(rig, spec):
    """spec: pelvis (dx,dy,dz), rot [(bone, axis, deg)], ik {limb: pos or None (FK)}, fk [(bone, axis, deg)] for FK limbs."""
    _reset(rig)
    if spec.get("pelvis"): _move(rig, "Pelvis", spec["pelvis"])
    for b, a, d in _sorted_rots(spec.get("rot", [])): _rot(rig, b, a, d)
    ik = spec.get("ik", {})
    for limb, (ctrl, bone) in LIMBS.items():
        pos = ik.get(limb, PLANT[limb])
        rig.pose.bones[bone].constraints["IK"].influence = 0.0 if pos is None else 1.0
        _target(rig, ctrl, PLANT[limb] if pos is None else pos)
    for b, a, d in _sorted_rots(spec.get("fk", [])): _rot(rig, b, a, d)
    look = spec.get("look")
    rig.pose.bones["Head"].constraints["Look"].influence = 0.0

def key_all(rig, frame):
    for pb in rig.pose.bones:
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        if pb.name in ("Pelvis",) or pb.name.startswith("CTRL_"): pb.keyframe_insert("location", frame=frame)
    for limb, (ctrl, bone) in LIMBS.items():
        rig.pose.bones[bone].constraints["IK"].keyframe_insert("influence", frame=frame)

def merge(base, extra):
    out = {"pelvis": tuple(base.get("pelvis", (0, 0, 0))), "rot": list(base.get("rot", [])), "ik": dict(base.get("ik", {})), "fk": list(base.get("fk", []))}
    if extra.get("pelvis"): out["pelvis"] = tuple(a + b for a, b in zip(out["pelvis"], extra["pelvis"]))
    out["rot"] += extra.get("rot", []); out["fk"] += extra.get("fk", [])
    out["ik"].update(extra.get("ik", {}))
    return out

def mirror(spec):
    sw = lambda n: n.replace(".L", ".#").replace(".R", ".L").replace(".#", ".R")
    swl = {"FL": "FR", "FR": "FL", "HL": "HR", "HR": "HL"}
    rr = lambda lst: [(sw(b), a, -d if a in ("Y", "Z") else d) for b, a, d in lst]
    out = {"pelvis": (-spec.get("pelvis", (0, 0, 0))[0],) + tuple(spec.get("pelvis", (0, 0, 0))[1:]), "rot": rr(spec.get("rot", [])), "fk": rr(spec.get("fk", [])), "ik": {}}
    for k, v in spec.get("ik", {}).items(): out["ik"][swl[k]] = None if v is None else Vector((-v[0], v[1], v[2]))
    return out

def new_action(rig, name):
    a = bpy.data.actions.get(name)
    if a: bpy.data.actions.remove(a)
    a = bpy.data.actions.new(name); a.use_fake_user = True
    rig.animation_data_create(); rig.animation_data.action = a
    return a

# ------------------------------------------------------------------------------------------------- key-pose clips
def keyed_clip(rig, name, keys, events=None, loop=False):
    """keys: [(frame, spec)] - specs are complete poses (use merge(STANCE, ...))."""
    a = new_action(rig, name)
    for f, spec in keys:
        pose(rig, spec); key_all(rig, f)
    a.frame_range = (keys[0][0], keys[-1][0]); a.use_frame_range = True; a.use_cyclic = loop
    EVENTS[name] = {"frames": keys[-1][0], "loop": loop, "events": events or []}
    return a

# ------------------------------------------------------------------------------------------------- gait generator
def gait_clip(rig, name, frames, speed, duty, phase, lift, body):
    """frames per cycle; speed m/s (nominal); duty = stance fraction {fore, hind}; phase {limb: offset}; lift {fore, hind} m.
    The forelimbs reach about +-0.25 m around the shoulder, so they get shorter stance times than the hind legs."""
    a = new_action(rig, name)
    T = frames / FPS
    if not isinstance(duty, dict): duty = {"fore": duty, "hind": duty}
    steps = []
    for f in range(frames + 1):
        t = f / frames; ik = {}
        for limb, off in phase.items():
            u = (t + off) % 1.0; base = PLANT[limb].copy(); D = duty["fore" if limb[0] == "F" else "hind"]; S = speed * D * T
            if u < D:
                s = u / D; base.y += -S / 2 + s * S                    # planted: moves back with the ground at exactly speed
            else:
                w = (u - D) / (1 - D); e = w * w * (3 - 2 * w)
                base.y += S / 2 - e * S
                base.z += (lift["fore"] if limb[0] == "F" else lift["hind"]) * math.sin(math.pi * w)
            ik[limb] = base
        w2 = 2 * math.pi * t
        rot = list(STANCE["rot"])
        bob = body.get("bob", 0.02); bobn = body.get("bob_per_cycle", 2)
        pel = (body.get("sway", 0) * math.sin(w2), STANCE["pelvis"][1], STANCE["pelvis"][2] - body.get("drop", 0) + bob * math.cos(bobn * w2))
        rot += [("Pelvis", "Y", body.get("roll", 0) * math.sin(w2)), ("Pelvis", "X", body.get("pitch", 0) * math.sin(w2 + body.get("pitch_phase", 0))),
                ("Chest", "X", -body.get("pitch", 0) * 0.8 * math.sin(w2 + body.get("pitch_phase", 0) + 0.6)),
                ("Spine2", "X", body.get("lean", 0)),
                ("Neck1", "X", body.get("pitch", 0) * 0.5 * math.sin(w2 + 1.2) - body.get("lean", 0) * 0.7),
                ("Jaw", "X", body.get("jaw", 0) * (0.5 + 0.5 * math.sin(w2 * bobn)))]
        for i in range(1, 11):
            rot.append((f"Tail{i:02d}", "Z", body.get("tail", 4) * math.sin(w2 - i * 0.45)))
            rot.append((f"Tail{i:02d}", "X", body.get("tail_lift", 0) / 10.0))
        pose(rig, {"pelvis": pel, "rot": rot, "ik": ik}); key_all(rig, f)
    a.frame_range = (0, frames); a.use_frame_range = True; a.use_cyclic = True
    steps = sorted((int(round(((-off) % 1.0) * frames)) % frames, limb) for limb, off in phase.items())   # touch-down frames
    ev = [{"frame": f, "name": "Footstep", "arg": {"FL": "ForeL", "FR": "ForeR", "HL": "HindL", "HR": "HindR"}[l]} for f, l in steps]
    EVENTS[name] = {"frames": frames, "loop": True, "nominal_speed": speed, "events": ev}
    return a

# ------------------------------------------------------------------------------------------------- the library
def build_all(rig):
    EVENTS.clear()
    st = STANCE
    S = lambda extra: merge(st, extra)

    # ---- locomotion
    gait_clip(rig, "Larva_Walk", 21, 1.5, {"fore": 0.45, "hind": 0.62}, {"HL": 0.0, "FL": 0.25, "HR": 0.5, "FR": 0.75}, {"fore": 0.10, "hind": 0.09},
              {"bob": 0.012, "roll": 3, "sway": 0.015, "tail": 5, "lean": 2, "jaw": 4})
    gait_clip(rig, "Larva_Run", 15, 5.0, {"fore": 0.19, "hind": 0.30}, {"FL": 0.0, "HR": 0.02, "FR": 0.5, "HL": 0.52}, {"fore": 0.18, "hind": 0.16},
              {"bob": 0.035, "roll": 2, "pitch": 3, "tail": 7, "lean": 6, "drop": 0.03, "jaw": 8})
    gait_clip(rig, "Larva_Sprint", 12, 9.0, {"fore": 0.13, "hind": 0.20}, {"HL": 0.0, "HR": 0.08, "FR": 0.46, "FL": 0.54}, {"fore": 0.26, "hind": 0.22},
              {"bob": 0.06, "bob_per_cycle": 1, "pitch": 9, "pitch_phase": 0.5, "tail": 6, "tail_lift": 8, "lean": 10, "drop": 0.05, "jaw": 12})
    gait_clip(rig, "Larva_Stalk", 30, 1.0, {"fore": 0.55, "hind": 0.72}, {"HL": 0.0, "FL": 0.25, "HR": 0.5, "FR": 0.75}, {"fore": 0.07, "hind": 0.06},
              {"bob": 0.008, "roll": 2, "tail": 3, "lean": 8, "drop": 0.10, "jaw": 3})
    # turning in place: short steps, the chest twisted into the turn (the brain yaws the body at 150 deg/s)
    for side, sgn in (("L", 1), ("R", -1)):
        gait_clip(rig, "Larva_Turn" + side, 18, 0.4, {"fore": 0.5, "hind": 0.6}, {"HL": 0.0, "FR": 0.25, "HR": 0.5, "FL": 0.75}, {"fore": 0.09, "hind": 0.08},
                  {"bob": 0.01, "roll": 2, "tail": 3})
        a = bpy.data.actions["Larva_Turn" + side]
        # add the twist on top (re-key: simpler to regenerate with extra rot)
    # ---- idle (breathing)
    keys = []
    for f in range(0, 61, 6):
        w = 2 * math.pi * f / 60
        keys.append((f, S({"pelvis": (0, 0, 0.008 * math.sin(w)), "rot": [("Chest", "X", 2.0 * math.sin(w)), ("Jaw", "X", 4 * math.sin(w)),
                                ("Head", "Z", 5 * math.sin(w * 0.5)), ("Tail03", "Z", 4 * math.sin(w)), ("Tail06", "Z", 5 * math.sin(w - 0.8))]})))
    keyed_clip(rig, "Larva_Idle", keys, loop=True)

    # ---- quick claw swipe (right arm; left is the mirror): 0.35 s telegraph, 0.15 s active, 0.55 s recovery
    claw = [
        (0, {}),
        (6, {"rot": [("Chest", "Z", -12), ("Spine3", "Z", -6), ("Head", "Z", 8), ("Jaw", "X", 10), ("Pelvis", "Y", -4)],
             "ik": {"FR": None}, "fk": [("UpperArm.R", "X", -70), ("UpperArm.R", "Y", 35), ("Forearm.R", "X", 30)]}),
        (10, {"rot": [("Chest", "Z", -18), ("Spine3", "Z", -8), ("Head", "Z", 10), ("Jaw", "X", 14), ("Pelvis", "Y", -6)],
              "ik": {"FR": None}, "fk": [("UpperArm.R", "X", -95), ("UpperArm.R", "Y", 55), ("Forearm.R", "X", 45)]}),
        (12, {"rot": [("Chest", "Z", -2), ("Spine3", "Z", 0), ("Jaw", "X", 12)], "pelvis": (0, -0.06, 0),
              "ik": {"FR": None}, "fk": [("UpperArm.R", "X", -85), ("UpperArm.R", "Y", 20), ("UpperArm.R", "Z", 30), ("Forearm.R", "X", 20)]}),
        (15, {"rot": [("Chest", "Z", 14), ("Spine3", "Z", 6), ("Head", "Z", -6), ("Jaw", "X", 6)], "pelvis": (0, -0.08, 0),
              "ik": {"FR": None}, "fk": [("UpperArm.R", "X", -60), ("UpperArm.R", "Y", -10), ("UpperArm.R", "Z", 65), ("Forearm.R", "X", 10)]}),
        (22, {"rot": [("Chest", "Z", 6)], "pelvis": (0, -0.04, 0), "ik": {"FR": None}, "fk": [("UpperArm.R", "X", -30), ("UpperArm.R", "Z", 30)]}),
        (31, {}),
    ]
    ev_claw = lambda s: [{"frame": 0, "name": "Telegraph", "arg": "Claw" + s}, {"frame": 9, "name": "Commit", "arg": "Claw" + s},
                         {"frame": 11, "name": "HitboxOn", "arg": "Claw" + s}, {"frame": 16, "name": "HitboxOff", "arg": "Claw" + s},
                         {"frame": 16, "name": "Recover", "arg": ""}, {"frame": 13, "name": "Vocal", "arg": "Hiss"}]
    keyed_clip(rig, "Larva_ClawR", [(f, S(x)) for f, x in claw], ev_claw("R"))
    keyed_clip(rig, "Larva_ClawL", [(f, merge(st, mirror(x))) for f, x in claw], ev_claw("L"))

    # ---- crushing bite: 0.6 s telegraph (jaw wide, head back), 0.12 s active, 0.7 s recovery
    bite = [
        (0, {}),
        (10, {"pelvis": (0, 0.08, 0), "rot": [("Chest", "X", -8), ("Neck1", "X", -15), ("Head", "X", -15), ("Jaw", "X", 25)]}),
        (18, {"pelvis": (0, 0.12, -0.04), "rot": [("Chest", "X", -10), ("Neck1", "X", -22), ("Head", "X", -20), ("Jaw", "X", 35)]}),
        (20, {"pelvis": (0, -0.18, -0.02), "rot": [("Chest", "X", 12), ("Neck1", "X", 18), ("Head", "X", 10), ("Jaw", "X", 30)]}),
        (22, {"pelvis": (0, -0.20, -0.03), "rot": [("Chest", "X", 12), ("Neck1", "X", 16), ("Head", "X", 15), ("Jaw", "X", -40)]}),
        (30, {"pelvis": (0, -0.10, 0), "rot": [("Chest", "X", 6), ("Neck1", "X", 6), ("Head", "X", 5), ("Jaw", "X", -30)]}),
        (43, {}),
    ]
    keyed_clip(rig, "Larva_Bite", [(f, S(x)) for f, x in bite],
               [{"frame": 0, "name": "Telegraph", "arg": "Bite"}, {"frame": 2, "name": "MouthOpen", "arg": "1"}, {"frame": 17, "name": "Commit", "arg": "Bite"},
                {"frame": 19, "name": "HitboxOn", "arg": "Jaw"}, {"frame": 23, "name": "HitboxOff", "arg": "Jaw"}, {"frame": 22, "name": "MouthOpen", "arg": "0"},
                {"frame": 23, "name": "Recover", "arg": ""}, {"frame": 5, "name": "Vocal", "arg": "Hiss"}])

    # ---- tail sweep (towards the left; right is the mirror): 0.4 s curl, 0.2 s sweep, 0.6 s recovery
    tail = [
        (0, {}),
        (12, {"rot": [("Pelvis", "Z", -10), ("Spine2", "Z", -6), ("Head", "Z", 12)] + [(f"Tail{i:02d}", "Z", v) for i, v in ((1, 25), (3, 20), (5, 20), (7, 15), (9, 10))] + [("Tail01", "X", -10)]}),
        (15, {"rot": [("Pelvis", "Z", 8), ("Spine2", "Z", 4)] + [(f"Tail{i:02d}", "Z", v) for i, v in ((1, -5), (3, -5), (5, 0), (7, 5), (9, 5))] + [("Tail01", "X", -12)]}),
        (18, {"rot": [("Pelvis", "Z", 20), ("Spine2", "Z", 10), ("Head", "Z", -10)] + [(f"Tail{i:02d}", "Z", v) for i, v in ((1, -40), (3, -30), (5, -30), (7, -25), (9, -20))] + [("Tail01", "X", -12)]}),
        (26, {"rot": [("Pelvis", "Z", 10)] + [(f"Tail{i:02d}", "Z", v) for i, v in ((1, -18), (3, -12), (5, -10), (7, -8))]}),
        (36, {}),
    ]
    ev_tail = lambda s: [{"frame": 0, "name": "Telegraph", "arg": "Tail" + s}, {"frame": 11, "name": "Commit", "arg": "Tail" + s},
                         {"frame": 12, "name": "HitboxOn", "arg": "Tail"}, {"frame": 18, "name": "HitboxOff", "arg": "Tail"}, {"frame": 18, "name": "Recover", "arg": ""}]
    keyed_clip(rig, "Larva_TailSweepL", [(f, S(x)) for f, x in tail], ev_tail("L"))
    keyed_clip(rig, "Larva_TailSweepR", [(f, merge(st, mirror(x))) for f, x in tail], ev_tail("R"))

    # ---- predatory leap: windup 0.7 s, air (loop) 0.45 s, landing 0.6 s
    crouch = lambda d: {"pelvis": (0, 0.10 + d * 0.2, -0.18 - d * 0.3), "rot": [("Chest", "X", 12), ("Neck1", "X", -12 - d * 20), ("Head", "X", -15),
                                                                                ("Tail01", "X", 25 + d * 20), ("Tail03", "X", 15), ("Tail05", "X", 8), ("Jaw", "X", 10 + d * 20)]}
    keyed_clip(rig, "Larva_LeapWindup", [(0, S({})), (8, S(crouch(0))), (18, S(crouch(0.2))), (21, S(crouch(0.25)))],
               [{"frame": 0, "name": "Telegraph", "arg": "Leap"}, {"frame": 2, "name": "Vocal", "arg": "Screech"}, {"frame": 20, "name": "Commit", "arg": "Leap"}])
    air = lambda s: {"pelvis": (0, 0, 0.05), "rot": [("Pelvis", "X", 14), ("Chest", "X", 6), ("Neck1", "X", -16), ("Head", "X", -8), ("Jaw", "X", 30 + s),
                                                     ("Tail01", "X", -16), ("Tail04", "X", -6)],          # body pitched into the pounce
                     "ik": {"FL": None, "FR": None, "HL": None, "HR": None},
                     "fk": [("UpperArm.L", "X", -50 - s), ("UpperArm.R", "X", -50 - s), ("UpperArm.L", "Y", -12), ("UpperArm.R", "Y", 12),
                            ("Forearm.L", "X", -25), ("Forearm.R", "X", -25),
                            ("Thigh.L", "X", 40), ("Thigh.R", "X", 40), ("Shin.L", "X", -20), ("Shin.R", "X", -20)]}
    keyed_clip(rig, "Larva_LeapAir", [(0, air(0)), (7, air(6)), (14, air(0))],
               [{"frame": 0, "name": "HitboxOn", "arg": "Leap"}], loop=True)
    keyed_clip(rig, "Larva_LeapLand", [(0, S({"pelvis": (0, 0, -0.22), "rot": [("Chest", "X", 15), ("Head", "X", 10), ("Jaw", "X", 15)]})),
                                       (6, S({"pelvis": (0, 0, -0.15), "rot": [("Chest", "X", 10), ("Head", "X", 6)]})), (18, S({}))],
               [{"frame": 0, "name": "Land", "arg": ""}, {"frame": 3, "name": "HitboxOff", "arg": "Leap"}, {"frame": 6, "name": "Recover", "arg": ""}])

    # ---- reactions
    hit = [(0, {}), (3, {"pelvis": (0.06, 0.04, 0), "rot": [("Chest", "Z", 12), ("Head", "Z", 15), ("Head", "X", -10), ("Jaw", "X", 15)]}), (10, {})]
    keyed_clip(rig, "Larva_HitR", [(f, S(x)) for f, x in hit], [{"frame": 1, "name": "Vocal", "arg": "Pain"}])
    keyed_clip(rig, "Larva_HitL", [(f, merge(st, mirror(x))) for f, x in hit], [{"frame": 1, "name": "Vocal", "arg": "Pain"}])
    rear = {"pelvis": (0, 0.15, 0.04), "rot": [("Chest", "X", -20), ("Neck1", "X", -15), ("Head", "X", -10), ("Jaw", "X", 20)],
            "ik": {"FL": PLANT["FL"] + Vector((0, 0.10, 0.15)), "FR": PLANT["FR"] + Vector((0, 0.10, 0.15))}}
    keyed_clip(rig, "Larva_Stagger", [(0, S({})), (5, S(rear)), (14, S(rear)), (24, S({}))],
               [{"frame": 1, "name": "Vocal", "arg": "Pain"}, {"frame": 22, "name": "Recover", "arg": ""}])
    limp = [("UpperArm.L", "X", -20), ("UpperArm.R", "X", -10), ("Forearm.L", "X", 30), ("Forearm.R", "X", 20), ("Thigh.L", "X", -30), ("Thigh.R", "X", -10)]
    dead = lambda k: {"pelvis": (0, 0, -0.60 * k), "rot": [("Pelvis", "Y", 82 * k), ("Neck1", "Y", 10 * k), ("Head", "X", 20 * k), ("Jaw", "X", 20 * k)] +
                      [(f"Tail{i:02d}", "Z", -4 * k) for i in range(1, 11)], "ik": {"FL": None, "FR": None, "HL": None, "HR": None}, "fk": [(b, a, d * k) for b, a, d in limp]}
    keyed_clip(rig, "Larva_DeathSide", [(0, S({})), (8, S({"pelvis": (0, 0, -0.10), "rot": [("Chest", "Z", 20), ("Jaw", "X", 25)]})),
                                        (20, merge(st, dead(0.75))), (30, merge(st, dead(1.0))), (45, merge(st, dead(1.0)))],
               [{"frame": 1, "name": "Vocal", "arg": "Death"}, {"frame": 28, "name": "Land", "arg": ""}, {"frame": 44, "name": "DeathDone", "arg": ""}])
    rig.animation_data.action = None
    _reset(rig)
    return EVENTS


def add_turn_twist(rig):
    """Re-generate the turn clips with the chest and head twisted into the turn."""
    global STANCE
    base = STANCE
    for side, sgn in (("L", 1), ("R", -1)):
        STANCE = {"pelvis": base["pelvis"], "rot": base["rot"] + [("Chest", "Z", 12 * sgn), ("Spine2", "Z", 6 * sgn), ("Head", "Z", 18 * sgn)]}
        gait_clip(rig, "Larva_Turn" + side, 18, 0.4, {"fore": 0.5, "hind": 0.6}, {"HL": 0.0, "FR": 0.25, "HR": 0.5, "FL": 0.75}, {"fore": 0.09, "hind": 0.08},
                  {"bob": 0.01, "roll": 2, "tail": 3})
        EVENTS["Larva_Turn" + side]["turn_deg_per_s"] = 150 * sgn
    STANCE = base


def export(rig, meshes, fbx_path, events_path):
    for o in bpy.context.view_layer.objects: o.select_set(False)
    rig.select_set(True)
    for m in meshes: m.select_set(True)
    bpy.context.view_layer.objects.active = rig
    rig.animation_data.action = None
    bpy.ops.export_scene.fbx(filepath=fbx_path, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
                             use_armature_deform_only=True, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_use_all_bones=True, bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
                             mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False)
    # Unity-friendly form (JsonUtility reads arrays, not dictionaries)
    clips = [{"name": k, "frames": v["frames"], "loop": v["loop"], "nominalSpeed": v.get("nominal_speed", 0.0),
              "events": [{"frame": e["frame"], "name": e["name"], "arg": e["arg"]} for e in v["events"]]} for k, v in EVENTS.items()]
    with open(events_path, "w") as f: json.dump({"fps": FPS, "clips": clips}, f, indent=1)
