"""Mountain King's Larva - AGENT 03 materials.

The supplied sculpt has no colour (uniform grey). Colour and smoothness are painted procedurally on the 1.5 M high-poly
as colour attributes, from three kinds of evidence:
  * which bone a vertex belongs to (rest-pose capsule distance, same metric as the skinning),
  * where it sits around that bone (dorsal side, outer forearm, tips),
  * surface shape at two scales (Laplacian displacement: ridges = tips/edges, crevices = gaps between plates).
Then everything is baked onto the game mesh's UVs at 2K: albedo, smoothness, tangent normal, ambient occlusion.
"""
import bpy, math, numpy as np, mathutils, os

def srgb_to_lin(c):
    c = np.asarray(c, np.float32)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)

HEX = lambda h: srgb_to_lin([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
PAL = {
    "skin": HEX("#8E8B94"), "skin_dark": HEX("#6C6874"), "skin_light": HEX("#A9A6AD"), "vein": HEX("#55495F"),
    "tissue": HEX("#5C1416"), "tissue_wet": HEX("#82201F"), "chitin": HEX("#1B191D"), "chitin_edge": HEX("#3C373B"),
    "claw": HEX("#221E1F"), "claw_tip": HEX("#5A5048"), "teeth": HEX("#BFB49E"), "teeth_root": HEX("#8C7B66"),
    "mouth": HEX("#3A0D10"), "eye": HEX("#E9E6DD"),
}
EYES = [(0.060, -0.836, 1.474), (-0.060, -0.836, 1.474)]   # measured: nearest socket surface


# ---------------------------------------------------------------------------------------------------- geometry helpers
def mesh_arrays(ob):
    me = ob.data; n = len(me.vertices)
    co = np.empty(n * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    nr = np.empty(n * 3, np.float32); me.vertices.foreach_get("normal", nr); nr = nr.reshape(-1, 3)
    ed = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get("vertices", ed); ed = ed.reshape(-1, 2)
    return co, nr, ed

def neighbour_mean(vals, ed, n):
    """Mean of each vertex's neighbours (bincount: fast on millions of edges)."""
    a, b = ed[:, 0], ed[:, 1]
    cnt = np.bincount(a, minlength=n) + np.bincount(b, minlength=n); cnt = np.maximum(cnt, 1).astype(np.float32)
    if vals.ndim == 1:
        return ((np.bincount(a, vals[b], n) + np.bincount(b, vals[a], n)) / cnt).astype(np.float32)
    out = np.empty_like(vals)
    for k in range(vals.shape[1]):
        out[:, k] = (np.bincount(a, vals[b, k], n) + np.bincount(b, vals[a, k], n)) / cnt
    return out


def shape_scales(co, nr, ed, iters=(3, 25)):
    """Signed distance of each vertex from its Laplacian-smoothed position, along the normal: + ridge/tip, - crevice."""
    n = len(co); out = {}; p = co.copy(); done = 0
    for it in sorted(iters):
        for _ in range(it - done): p = 0.5 * p + 0.5 * neighbour_mean(p, ed, n)
        done = it; out[it] = np.einsum("ij,ij->i", co - p, nr)
    return out

def smooth_scalar(v, ed, n, it=2):
    for _ in range(it): v = 0.5 * v + 0.5 * neighbour_mean(v, ed, n)
    return v

def value_noise(p, scale, seed=0):
    """Trilinear lattice value noise in [0, 1]."""
    q = p * scale; i = np.floor(q).astype(np.int64); f = q - i; f = f * f * (3 - 2 * f)
    def h(x, y, z):
        k = (x * 73856093) ^ (y * 19349663) ^ (z * 83492791) ^ (seed * 2654435761)
        k = (k ^ (k >> 13)) * 1274126177
        return ((k ^ (k >> 16)) & 0xFFFF) / 65535.0
    r = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
                r = r + w * h(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz)
    return r.astype(np.float32)

def fbm(p, scale, oct=4, seed=0):
    t = 0; a = 0.5; s = scale; tot = 0
    for o in range(oct):
        t = t + a * value_noise(p, s, seed + o); tot += a; a *= 0.5; s *= 2.03
    return t / tot


# ---------------------------------------------------------------------------------------------------- bone regions
def bone_regions(co, rig, radius_fn, chunk=60000):
    """Dominant bone per vertex (capsule distance) + the offset from that bone's axis."""
    bones = [b for b in rig.data.bones if b.name != "Root"]
    H = np.array([rig.matrix_world @ b.head_local for b in bones], np.float32)
    T = np.array([rig.matrix_world @ b.tail_local for b in bones], np.float32)
    R = np.array([radius_fn(b.name) for b in bones], np.float32)
    left = np.array([b.name.endswith(".L") for b in bones]); right = np.array([b.name.endswith(".R") for b in bones])
    n = len(co); dom = np.empty(n, np.int32); off = np.empty((n, 3), np.float32); dist = np.empty(n, np.float32)
    AB = T - H; L2 = np.maximum((AB * AB).sum(1), 1e-8)
    for s in range(0, n, chunk):
        c = co[s:s + chunk]
        u = np.clip(np.einsum("nkj,kj->nk", c[:, None, :] - H[None], AB) / L2[None], 0, 1)
        cp = H[None] + u[..., None] * AB[None]
        d = np.linalg.norm(c[:, None, :] - cp, axis=2) - R[None]
        d[:, left] = np.where(c[:, 0:1] < -0.02, 9.0, d[:, left])
        d[:, right] = np.where(c[:, 0:1] > 0.02, 9.0, d[:, right])
        k = d.argmin(1); dom[s:s + chunk] = k; dist[s:s + chunk] = d[np.arange(len(c)), k]
        off[s:s + chunk] = c - cp[np.arange(len(c)), k]
    return [b.name for b in bones], dom, off, dist


# ---------------------------------------------------------------------------------------------------- the paint
def paint(hp, rig, radius_fn):
    co, nr, ed = mesh_arrays(hp); n = len(co)
    names, dom, off, dist = bone_regions(co, rig, radius_fn)
    bname = np.array(names)[dom]
    starts = lambda *p: np.array([any(s.startswith(q) for q in p) for s in names])[dom]
    S = shape_scales(co, nr, ed, (3, 25))
    # normalised by this mesh's own spread (95th percentile), so the thresholds hold at any density
    s3 = S[3] / (np.percentile(np.abs(S[3]), 95) + 1e-9); s25 = S[25] / (np.percentile(np.abs(S[25]), 95) + 1e-9)
    tip = smooth_scalar(np.clip(s3, -1, 1), ed, n, 1)                  # fine ridges (teeth, claw edges, spike rims)
    crev = smooth_scalar(np.clip(-s25, 0, 1), ed, n, 2)                # gaps between plates, folds, sockets
    ridge = smooth_scalar(np.clip(s25, 0, 1), ed, n, 2)                # big ridges: plate edges, spike bodies

    body = starts("Pelvis", "Spine", "Chest", "Neck")
    tail = starts("Tail")
    head = starts("Head", "Jaw")
    arm = starts("Shoulder", "UpperArm", "Forearm", "Hand")
    fing = starts("Finger")
    leg = starts("Thigh", "Shin", "Foot")
    toe = starts("Toe")
    offn = off / np.maximum(np.linalg.norm(off, axis=1, keepdims=True), 1e-6)

    # chitin: dorsal side of the body (plates and spikes), the tail (all but its belly), outer forearm fins,
    # shoulder caps, protrusions far from the bone core
    dorsal = body & (offn[:, 2] > 0.35) & (np.abs(offn[:, 0]) < 0.7) & (nr[:, 2] > -0.1)   # the top of the back, not the shoulder sides
    far = (dist > 0.10) & (body | tail) & ((ridge > 0.3) | (offn[:, 2] > 0.2))      # spikes, not bulky muscle
    tail_ch = tail & (offn[:, 2] > -0.45)
    fins = (starts("Forearm", "Hand")) & (np.abs(offn[:, 0]) > 0.45) & (np.sign(offn[:, 0]) == np.sign(co[:, 0])) & (dist > 0.0)
    shoulder_cap = starts("Shoulder", "UpperArm") & (offn[:, 2] > 0.55)
    chitin = dorsal | far | tail_ch | fins | shoulder_cap
    claws = (fing & (starts("Finger1_2", "Finger2_2", "Finger3_2") | (tip > 0.2))) | (toe & (co[:, 1] < -0.02))
    # mouth: inside the open jaw (front of the head, below the skull) - teeth are its ridges
    mouth_zone = head & (co[:, 1] < -0.66) & (co[:, 2] < 1.47) & (np.abs(co[:, 0]) < 0.16)
    teeth = mouth_zone & (tip > 0.35)
    mc = np.array((0.0, -0.78, 1.25), np.float32)                                   # centre of the open mouth
    inward = np.einsum("ij,ij->i", nr, (mc - co) / np.maximum(np.linalg.norm(mc - co, axis=1, keepdims=True), 1e-6)) > 0.15
    mouth = mouth_zone & ~teeth & (inward | (crev > 0.2))
    eyes = np.zeros(n, bool)
    for e in EYES: eyes |= np.linalg.norm(co - np.array(e, np.float32), axis=1) < 0.030
    # tissue: deep gaps, the chest/belly between ribs, between tail plates
    tissue = (crev > 0.42) | ((body & (offn[:, 1] < -0.35) & (crev > 0.12))) | ((tail | dorsal) & (crev > 0.3))

    # ---- colour
    nz = fbm(co, 6.0, 4, 1); nz2 = fbm(co, 22.0, 3, 7); veinf = fbm(co, 9.0, 4, 3)
    col = np.tile(PAL["skin"], (n, 1))
    col = col * (0.85 + 0.3 * nz[:, None])
    col = np.where((nz2 > 0.62)[:, None], col * 0.9 + PAL["skin_dark"] * 0.1, col)
    vein = np.abs(veinf - 0.5) < 0.018
    col = np.where(vein[:, None], col * 0.4 + PAL["vein"] * 0.6, col)
    col = col * (1 - 0.35 * crev[:, None]) + PAL["skin_light"] * (0.25 * ridge[:, None])
    tis = PAL["tissue"] * (0.8 + 0.4 * nz2[:, None]) * (1 - 0.3 * crev[:, None]) + PAL["tissue_wet"] * 0.15
    col = np.where(tissue[:, None], tis, col)
    ch = PAL["chitin"] * (0.85 + 0.3 * nz2[:, None]) + PAL["chitin_edge"] * np.clip(tip, 0, 1)[:, None] * 0.8
    ch = np.where((crev > 0.5)[:, None], PAL["tissue"] * 0.7 + ch * 0.3, ch)          # red flesh in the plate gaps
    col = np.where((chitin & ~tissue)[:, None] | (chitin & (crev < 0.5))[:, None], ch, col)
    cl = PAL["claw"] + (PAL["claw_tip"] - PAL["claw"]) * np.clip(tip, 0, 1)[:, None] * 0.6
    col = np.where(claws[:, None], cl, col)
    col = np.where(mouth[:, None], PAL["mouth"] * (0.8 + 0.4 * nz2[:, None]), col)
    th = PAL["teeth_root"] + (PAL["teeth"] - PAL["teeth_root"]) * np.clip(tip, 0, 1)[:, None]
    col = np.where(teeth[:, None], th, col)
    col = np.where(eyes[:, None], PAL["eye"], col)

    # ---- smoothness (URP: 1 - roughness)
    sm = np.full(n, 0.34, np.float32) + 0.08 * (nz2 - 0.5)
    sm = np.where(tissue, 0.62, sm)
    sm = np.where(chitin, 0.55 - 0.2 * np.clip(tip, 0, 1), sm)
    sm = np.where(claws, 0.6, sm)
    sm = np.where(mouth, 0.72, sm); sm = np.where(teeth, 0.5, sm); sm = np.where(eyes, 0.88, sm)

    def put(name, data, dims):
        a = hp.data.color_attributes.get(name)
        if a: hp.data.color_attributes.remove(a)
        a = hp.data.color_attributes.new(name, 'FLOAT_COLOR', 'POINT')
        rgba = np.ones((n, 4), np.float32); rgba[:, :3] = data if dims == 3 else data[:, None]
        a.data.foreach_set("color", rgba.ravel())
    put("LarvaCol", np.clip(col, 0, 1), 3); put("LarvaSmooth", np.clip(sm, 0, 1), 1)
    hp.data.update()
    frac = lambda m: round(float(m.mean()), 3)
    return {"verts": n, "chitin": frac(chitin), "tissue": frac(tissue), "claws": frac(claws), "teeth": frac(teeth),
            "mouth": frac(mouth), "eyes": int(eyes.sum())}


# ---------------------------------------------------------------------------------------------------- baking
def _emit_material(name, attr):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    a = nt.nodes.new("ShaderNodeAttribute"); a.attribute_name = attr
    e = nt.nodes.new("ShaderNodeEmission"); o = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(a.outputs["Color"], e.inputs["Color"]); nt.links.new(e.outputs[0], o.inputs[0])
    return m

def _target_material(lo, img):
    m = bpy.data.materials.get("M_Larva_Bake") or bpy.data.materials.new("M_Larva_Bake")
    m.use_nodes = True; nt = m.node_tree
    for nd in list(nt.nodes):
        if nd.type == 'TEX_IMAGE' and nd.name == "BakeTarget": nt.nodes.remove(nd)
    t = nt.nodes.new("ShaderNodeTexImage"); t.name = "BakeTarget"; t.image = img
    nt.nodes.active = t
    lo.data.materials.clear(); lo.data.materials.append(m)
    return m

def bake(hp, lo, out_dir, size=2048, ao_samples=12):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'
    sc.render.bake.margin = 6; sc.render.bake.use_selected_to_active = True
    sc.render.bake.cage_extrusion = 0.012; sc.render.bake.max_ray_distance = 0.06
    for o in bpy.context.view_layer.objects: o.select_set(False)
    hp.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active = lo
    arm_mods = [m for m in lo.modifiers if m.type == 'ARMATURE']
    for m in arm_mods: m.show_render = False; m.show_viewport = False
    res = {}
    def img(name, non_color):
        im = bpy.data.images.get(name)
        if im: bpy.data.images.remove(im)
        im = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False)
        im.colorspace_settings.name = 'Non-Color' if non_color else 'sRGB'
        return im
    def save(im, fname):
        im.filepath_raw = os.path.join(out_dir, fname); im.file_format = 'PNG'; im.save(); res[fname] = im.size[:]
    import time
    # albedo + smoothness: emission from the high-poly colour attributes
    for attr, name, nc in (("LarvaCol", "Larva_BaseColor", False), ("LarvaSmooth", "Larva_Smoothness", True)):
        t = time.time(); hp.data.materials.clear(); hp.data.materials.append(_emit_material("M_Emit_" + attr, attr))
        im = img(name, nc); _target_material(lo, im); sc.cycles.samples = 1
        bpy.ops.object.bake(type='EMIT'); save(im, name + ".png"); res[name + "_s"] = round(time.time() - t, 1)
    # tangent-space normal
    t = time.time(); im = img("Larva_Normal", True); _target_material(lo, im)
    bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT'); save(im, "Larva_Normal.png"); res["normal_s"] = round(time.time() - t, 1)
    # ambient occlusion from the high-poly
    t = time.time(); im = img("Larva_AO", True); _target_material(lo, im); sc.cycles.samples = ao_samples
    bpy.ops.object.bake(type='AO'); save(im, "Larva_AO.png"); res["ao_s"] = round(time.time() - t, 1)
    for m in arm_mods: m.show_render = True; m.show_viewport = True
    return res
