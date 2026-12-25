"""AGENT 05 - Materials and surface detail (v2: the reference's PBR set + Poly Haven model materials).

Builds the shared PBR material library from shared/material_contract.json:
box-projected Poly Haven CC0 texture sets (no UV dependency), orientation-based
snow accumulation, frost, marble veining, cracks/erosion variation through noise,
and the terrain blend (rock / snow / trampled road / old paving via vertex colour).

Standalone:  blender -b -P scripts/05_materials.py   -> assets/material_library.blend
"""
import bpy, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C

AGENT = "05_materials"


def _tex_path(tset, kind):
    return C.P("textures", tset, f"{tset}_{kind}_2k.jpg")


def _img(path, non_color=False):
    if not os.path.exists(path):
        C.add_blocker(AGENT, f"missing texture {os.path.relpath(path, C.ROOT)}")
        return None
    name = os.path.basename(path)
    im = bpy.data.images.get(name)
    if im is None:
        im = bpy.data.images.load(path, check_existing=True)
    if non_color:
        im.colorspace_settings.name = "Non-Color"
    return im


class NB:
    """Tiny node-building helper."""

    def __init__(self, m):
        self.nt = m.node_tree
        self.nt.nodes.clear()
        self.x = -1400

    def n(self, kind, x=None, y=0, **props):
        node = self.nt.nodes.new(kind)
        node.location = (x if x is not None else self.x, y)
        for k, v in props.items():
            setattr(node, k, v)
        return node

    def link(self, a, b):
        self.nt.links.new(a, b)


def _box_tex(nb, tset, scale, coord_socket, y):
    """Returns (color, rough, normal) sockets of a box-projected texture set (or None)."""
    diff = _img(_tex_path(tset, "diff"))
    arm = _img(_tex_path(tset, "arm"), True)
    nor = _img(_tex_path(tset, "nor_gl"), True)
    if diff is None:
        return None
    mp = nb.n("ShaderNodeMapping", -1150, y)
    mp.inputs["Scale"].default_value = (scale, scale, scale)
    nb.link(coord_socket, mp.inputs["Vector"])
    out = {}
    for i, (im, key) in enumerate(((diff, "col"), (arm, "arm"), (nor, "nor"))):
        if im is None:
            continue
        t = nb.n("ShaderNodeTexImage", -900, y - i * 280, image=im, projection="BOX", projection_blend=0.25)
        nb.link(mp.outputs["Vector"], t.inputs["Vector"])
        out[key] = t.outputs["Color"]
    if "arm" in out:
        sep = nb.n("ShaderNodeSeparateColor", -600, y - 280)
        nb.link(out["arm"], sep.inputs["Color"])
        out["rough"] = sep.outputs["Green"]
        out["ao"] = sep.outputs["Red"]
    if "nor" in out:
        nm = nb.n("ShaderNodeNormalMap", -600, y - 560)
        nm.inputs["Strength"].default_value = 0.9
        nb.link(out["nor"], nm.inputs["Color"])
        out["normal"] = nm.outputs["Normal"]
    return out


def _tint(nb, col_socket, tint, y):
    m = nb.n("ShaderNodeMix", -350, y, data_type="RGBA", blend_type="MULTIPLY")
    m.inputs["Factor"].default_value = 1.0
    nb.link(col_socket, m.inputs[6])
    m.inputs[7].default_value = (*tint, 1.0)
    return m.outputs[2]


def _snow_mask(nb, amount, y, extra_fac=None, scale=0.35):
    """Upward-facing mask * breakup noise * amount (+ optional extra factor socket)."""
    geo = nb.n("ShaderNodeNewGeometry", -1150, y)
    sep = nb.n("ShaderNodeSeparateXYZ", -950, y)
    nb.link(geo.outputs["Normal"], sep.inputs["Vector"])
    lo = 0.93 - amount * 0.38
    mr = nb.n("ShaderNodeMapRange", -750, y)
    mr.inputs["From Min"].default_value = lo
    mr.inputs["From Max"].default_value = lo + 0.12
    nb.link(sep.outputs["Z"], mr.inputs["Value"])
    tc = nb.n("ShaderNodeTexCoord", -1150, y - 200)
    nz = nb.n("ShaderNodeTexNoise", -950, y - 200)
    nz.inputs["Scale"].default_value = scale
    nz.inputs["Detail"].default_value = 4.0
    nb.link(tc.outputs["Object"], nz.inputs["Vector"])
    nr = nb.n("ShaderNodeMapRange", -750, y - 200)
    nr.inputs["From Min"].default_value = 0.42
    nr.inputs["From Max"].default_value = 0.58
    nb.link(nz.outputs["Fac"], nr.inputs["Value"])
    mul = nb.n("ShaderNodeMath", -550, y, operation="MULTIPLY")
    nb.link(mr.outputs["Result"], mul.inputs[0])
    nb.link(nr.outputs["Result"], mul.inputs[1])
    mul2 = nb.n("ShaderNodeMath", -400, y, operation="MULTIPLY", use_clamp=True)
    nb.link(mul.outputs[0], mul2.inputs[0])
    mul2.inputs[1].default_value = min(1.0, 0.4 + amount)
    out = mul2.outputs[0]
    if extra_fac is not None:
        m3 = nb.n("ShaderNodeMath", -300, y, operation="MULTIPLY", use_clamp=True)
        nb.link(out, m3.inputs[0])
        nb.link(extra_fac, m3.inputs[1])
        out = m3.outputs[0]
    return out


def _mix_col(nb, fac, a, b, y, x=-150):
    m = nb.n("ShaderNodeMix", x, y, data_type="RGBA")
    nb.link(fac, m.inputs["Factor"])
    if hasattr(a, "is_linked") or hasattr(a, "node"):
        nb.link(a, m.inputs[6])
    else:
        m.inputs[6].default_value = a
    if hasattr(b, "node"):
        nb.link(b, m.inputs[7])
    else:
        m.inputs[7].default_value = b
    return m.outputs[2]


def _mix_float(nb, fac, a, b, y, x=-150):
    m = nb.n("ShaderNodeMix", x, y, data_type="FLOAT")
    nb.link(fac, m.inputs["Factor"])
    if hasattr(a, "node"):
        nb.link(a, m.inputs[2])
    else:
        m.inputs[2].default_value = a
    if hasattr(b, "node"):
        nb.link(b, m.inputs[3])
    else:
        m.inputs[3].default_value = b
    return m.outputs[0]


def build_material(name):
    spec = C.MATC["materials"].get(name)
    if spec is None:
        C.add_blocker(AGENT, f"unknown material {name}, placeholder grey used")
        spec = {"tint": [0.5, 0.5, 0.5]}
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nb = NB(m)
    out = nb.n("ShaderNodeOutputMaterial", 600, 0)
    bsdf = nb.n("ShaderNodeBsdfPrincipled", 300, 0)
    nb.link(bsdf.outputs["BSDF"], out.inputs["Surface"])
    tint = spec.get("tint", [0.5, 0.5, 0.5])
    m.diffuse_color = (*tint, 1.0)
    bsdf.inputs["Roughness"].default_value = spec.get("rough", 0.8)
    bsdf.inputs["Metallic"].default_value = spec.get("metal", 0.0)
    bsdf.inputs["Base Color"].default_value = (*tint, 1.0)

    if name in ("M_Collision", "M_Greybox"):
        m["fn_contract"] = True
        return m

    tc = nb.n("ShaderNodeTexCoord", -1400, 0)
    coord = tc.outputs["Object"]
    col = None
    rough = None
    normal = None
    if spec.get("set"):
        tx = _box_tex(nb, spec["set"], spec.get("scale", 0.25), coord, 300)
        if tx:
            col = _tint(nb, tx["col"], tint, 300)
            rough = tx.get("rough")
            normal = tx.get("normal")
    if col is None:
        # procedural variation: cracks/erosion noise on a flat tint
        nz = nb.n("ShaderNodeTexNoise", -900, 300)
        nz.inputs["Scale"].default_value = 3.0
        nz.inputs["Detail"].default_value = 8.0
        nb.link(coord, nz.inputs["Vector"])
        ramp = nb.n("ShaderNodeValToRGB", -650, 300)
        ramp.color_ramp.elements[0].color = (tint[0] * 0.7, tint[1] * 0.7, tint[2] * 0.7, 1)
        ramp.color_ramp.elements[1].color = (min(1, tint[0] * 1.25), min(1, tint[1] * 1.25), min(1, tint[2] * 1.25), 1)
        nb.link(nz.outputs["Fac"], ramp.inputs["Fac"])
        col = ramp.outputs["Color"]
        bump = nb.n("ShaderNodeBump", -350, -300)
        bump.inputs["Strength"].default_value = 0.15
        nb.link(nz.outputs["Fac"], bump.inputs["Height"])
        normal = bump.outputs["Normal"]

    if spec.get("veins"):
        wv = nb.n("ShaderNodeTexWave", -900, 700)
        wv.inputs["Scale"].default_value = 1.4
        wv.inputs["Distortion"].default_value = 7.0
        wv.inputs["Detail"].default_value = 6.0
        nb.link(coord, wv.inputs["Vector"])
        vr = nb.n("ShaderNodeMapRange", -650, 700)
        vr.inputs["From Min"].default_value = 0.96
        vr.inputs["From Max"].default_value = 1.0
        nb.link(wv.outputs["Fac"], vr.inputs["Value"])
        vm = nb.n("ShaderNodeMath", -450, 700, operation="MULTIPLY")
        nb.link(vr.outputs["Result"], vm.inputs[0])
        vm.inputs[1].default_value = 0.22
        col = _mix_col(nb, vm.outputs[0], col, (0.11, 0.11, 0.12, 1), 650, -250)
        if spec.get("set") is None:
            rough = None

    if name == "M_Terrain":
        attr = nb.n("ShaderNodeAttribute", -1150, -900, attribute_name="FN_Mask")
        sepm = nb.n("ShaderNodeSeparateColor", -950, -900)
        nb.link(attr.outputs["Color"], sepm.inputs["Color"])
        path = _box_tex(nb, "cobblestone_large_01", 0.3, coord, -1200)
        if path:
            pcol = _tint(nb, path["col"], (0.55, 0.55, 0.6), -1200)
            col = _mix_col(nb, sepm.outputs["Red"], col, pcol, -900, -250)
            camp = nb.n("ShaderNodeMath", -500, -1300, operation="MULTIPLY")
            nb.link(sepm.outputs["Green"], camp.inputs[0]); camp.inputs[1].default_value = 0.55
            col = _mix_col(nb, camp.outputs[0], col, pcol, -1000, -220)
        mx = nb.n("ShaderNodeMath", -850, -1500, operation="MAXIMUM")
        nb.link(sepm.outputs["Red"], mx.inputs[0]); nb.link(sepm.outputs["Green"], mx.inputs[1])
        hm = nb.n("ShaderNodeMath", -780, -1600, operation="MULTIPLY")
        nb.link(mx.outputs[0], hm.inputs[0]); hm.inputs[1].default_value = 0.6
        inv = nb.n("ShaderNodeMath", -700, -1500, operation="SUBTRACT", use_clamp=True)
        inv.inputs[0].default_value = 1.0
        nb.link(hm.outputs[0], inv.inputs[1])
        snow_extra = inv.outputs[0]
    else:
        snow_extra = None

    snow_amt = spec.get("snow", 0.0)
    if snow_amt > 0:
        smask = _snow_mask(nb, snow_amt, -400, snow_extra, scale=0.06 if name in ("M_Terrain", "M_Distant") else 0.35)
        stex = _box_tex(nb, "snow_02", 0.25, coord, -2600)
        scol = _tint(nb, stex["col"], (0.74, 0.76, 0.80), -2600) if stex else (0.7, 0.72, 0.76, 1)
        col = _mix_col(nb, smask, col, scol, -100, -60)
        rough = _mix_float(nb, smask, rough if rough is not None else spec.get("rough", 0.8), 0.72, -500, -60)

    if spec.get("frost"):
        fm = _snow_mask(nb, spec["frost"], -3200)
        col = _mix_col(nb, fm, col, (0.42, 0.45, 0.5, 1), -200, 60)

    nb.link(col, bsdf.inputs["Base Color"])
    if rough is not None and hasattr(rough, "node"):
        nb.link(rough, bsdf.inputs["Roughness"])
    if normal is not None:
        nb.link(normal, bsdf.inputs["Normal"])

    if spec.get("transmission"):
        bsdf.inputs["Transmission Weight"].default_value = spec["transmission"]
        bsdf.inputs["IOR"].default_value = 1.31
    if spec.get("emission"):
        bsdf.inputs["Emission Color"].default_value = (*spec["emission"], 1)
        bsdf.inputs["Emission Strength"].default_value = spec.get("emission_strength", 3.0)
    if spec.get("alpha"):
        bsdf.inputs["Alpha"].default_value = spec["alpha"]
        try:
            m.surface_render_method = "DITHERED"
        except Exception:
            pass
    m["fn_contract"] = True
    return m


def model_tex(mid, kind):
    base = os.path.normpath(os.path.join(C.ROOT, "..", "..", "Assets", "_Dormant", "Environment", "PolyHaven", "Models", mid, "textures"))
    for res in ("1k", "2k"):
        p = os.path.join(base, f"{mid}_{kind}_{res}.jpg")
        if os.path.exists(p):
            return p
    return None


def model_material(mid, snow=0.5, tint=(1, 1, 1)):
    """UV-mapped material from a Poly Haven model's own textures, with snow on upward faces."""
    name = "MM_" + mid + ("" if tuple(tint) == (1, 1, 1) else "_tint")
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nb = NB(m)
    out = nb.n("ShaderNodeOutputMaterial", 600, 0)
    bsdf = nb.n("ShaderNodeBsdfPrincipled", 300, 0)
    nb.link(bsdf.outputs["BSDF"], out.inputs["Surface"])
    d = model_tex(mid, "diff")
    if d:
        t = nb.n("ShaderNodeTexImage", -900, 300, image=_img(d))
        col = _tint(nb, t.outputs["Color"], tint, 300)
        a = model_tex(mid, "arm")
        if a:
            ta = nb.n("ShaderNodeTexImage", -900, 0, image=_img(a, True))
            sp = nb.n("ShaderNodeSeparateColor", -600, 0)
            nb.link(ta.outputs["Color"], sp.inputs["Color"])
            nb.link(sp.outputs["Green"], bsdf.inputs["Roughness"])
        nmap = model_tex(mid, "nor_gl")
        if nmap:
            tn = nb.n("ShaderNodeTexImage", -900, -300, image=_img(nmap, True))
            nm = nb.n("ShaderNodeNormalMap", -600, -300)
            nb.link(tn.outputs["Color"], nm.inputs["Color"])
            nb.link(nm.outputs["Normal"], bsdf.inputs["Normal"])
        if snow > 0:
            sm = _snow_mask(nb, snow, -600, None, 0.35)
            stex = _box_tex(nb, "snow_02", 0.25, nb.n("ShaderNodeTexCoord", -1400, -900).outputs["Object"], -1200)
            scol = _tint(nb, stex["col"], (0.8, 0.84, 0.92), -1200) if stex else (0.8, 0.84, 0.92, 1)
            col = _mix_col(nb, sm, col, scol, -100, -60)
        nb.link(col, bsdf.inputs["Base Color"])
    m["fn_model"] = mid
    return m


def build_all():
    made = []
    for name in C.MATC["materials"]:
        old = bpy.data.materials.get(name)
        if old:
            bpy.data.materials.remove(old)
        build_material(name)
        made.append(name)
    return made


def write_manifest(made):
    data = {"materials": {}}
    for n in made:
        sp = C.MATC["materials"][n]
        data["materials"][n] = {
            "texture_set": sp.get("set"),
            "files": [os.path.relpath(_tex_path(sp["set"], k), C.ROOT).replace("\\", "/") for k in ("diff", "nor_gl", "arm")] if sp.get("set") else [],
            "tint": sp.get("tint"), "snow": sp.get("snow", 0), "roughness": sp.get("rough"),
            "texel_density_px_per_m": round(2048 * sp.get("scale", 0), 1) if sp.get("set") else None,
        }
    C.save_json("manifests/materials.json", data)


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
    made = build_all()
    write_manifest(made)
    if standalone:
        # preview spheres
        import bmesh
        col = C.coll("00_References")
        for i, n in enumerate(made):
            bm = bmesh.new()
            bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=0.9)
            me = C.mesh_from_bm(bm, "PRV_" + n)
            C.set_mats(me, [bpy.data.materials[n]])
            for p in me.polygons:
                p.use_smooth = True
            C.obj_from_mesh("PRV_" + n, me, col, loc=((i % 6) * 2.2, (i // 6) * 2.2, 1))
        C.save_blend_copy("assets/material_library.blend")
    C.update_task(AGENT, "built", {"materials": len(made)})
    C.log(AGENT, f"{len(made)} materials")
    return made


if __name__ == "__main__":
    main(standalone=True)
