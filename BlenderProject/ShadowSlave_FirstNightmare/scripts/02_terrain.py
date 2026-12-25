"""AGENT 02 - Terrain and level design.

Black Mountain heightfield (numpy, deterministic), carved routes with rock wall /
abyss sides, caravan platform, collapsed road, icy switchback ascent, alcove and
hidden cave shells, pilgrim path remnants, summit plateau with rim crags,
intermediate terrace pad, staircase ramp bed, distant range and abyss floor.

Owns: 01_Black_Mountain 02_Ancient_Road 05_Destroyed_Road 06_Frozen_Ascent 07_Pilgrim_Path 18_Distant_Mountains
Writes: cache/terrain_heights.npy, cache/terrain_mask.npy, manifests/terrain_anchors.json,
        exports/unity/FN_Height.raw (+ FN_Mask.raw, FN_Terrain.json)
Standalone: blender -b -P scripts/02_terrain.py  -> assets/terrain.blend
"""
import bpy, bmesh, os, sys, math, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fn_common as C
from mathutils import Vector, Euler

AGENT = "02_terrain"
OWN = ["01_Black_Mountain", "02_Ancient_Road", "05_Destroyed_Road", "06_Frozen_Ascent", "07_Pilgrim_Path", "18_Distant_Mountains"]


# ----------------------------------------------------------- numpy value noise
def _hash(ix, iy, seed):
    v = np.sin(ix * 127.1 + iy * 311.7 + seed * 74.7) * 43758.5453
    return v - np.floor(v)


def vnoise(x, y, seed):
    x0 = np.floor(x); y0 = np.floor(y)
    fx = x - x0; fy = y - y0
    ux = fx * fx * (3 - 2 * fx); uy = fy * fy * (3 - 2 * fy)
    a = _hash(x0, y0, seed); b = _hash(x0 + 1, y0, seed)
    c = _hash(x0, y0 + 1, seed); d = _hash(x0 + 1, y0 + 1, seed)
    return (a * (1 - ux) + b * ux) * (1 - uy) + (c * (1 - ux) + d * ux) * uy


def fbm(x, y, freq, octaves, seed, gain=0.5):
    s = np.zeros_like(x, dtype=np.float64); amp = 1.0; norm = 0.0; f = freq
    for o in range(octaves):
        s += amp * vnoise(x * f, y * f, seed + o * 17)
        norm += amp; amp *= gain; f *= 2.03
    return s / norm


def ridged(x, y, freq, octaves, seed):
    s = np.zeros_like(x, dtype=np.float64); amp = 1.0; norm = 0.0; f = freq
    for o in range(octaves):
        n = 1.0 - np.abs(2.0 * vnoise(x * f, y * f, seed + o * 31) - 1.0)
        s += amp * n * n
        norm += amp; amp *= 0.5; f *= 2.1
    return s / norm


# ----------------------------------------------------------- heights
def _grid():
    T = C.LAYOUT["terrain"]
    half, cell = T["half_size"], T["cell"]
    n = int(round(2 * half / cell)) + 1
    xs = np.linspace(-half, half, n)
    X, Y = np.meshgrid(xs, xs)  # rows = y
    return X, Y, half, cell, n


def _profile_np(R):
    return np.vectorize(C.profile)(R)


class Carver:
    def __init__(self, X, Y, H):
        self.X, self.Y, self.H = X, Y, H
        self.locked = np.zeros(H.shape, bool)
        self.maskR = np.zeros(H.shape, np.float32)
        self.maskG = np.zeros(H.shape, np.float32)
        self.cell = X[0, 1] - X[0, 0]
        self.half = -X[0, 0]

    def _bbox(self, xmin, xmax, ymin, ymax):
        n = self.H.shape[0]
        i0 = max(0, int((xmin + self.half) / self.cell)); i1 = min(n, int((xmax + self.half) / self.cell) + 2)
        j0 = max(0, int((ymin + self.half) / self.cell)); j1 = min(n, int((ymax + self.half) / self.cell) + 2)
        return slice(j0, j1), slice(i0, i1)

    def nearest(self, pts, margin):
        """For a polyline of (x,y,z,...) return per-cell best (d, z, side, endcap, idx) on full grid (nan outside)."""
        shp = self.H.shape
        D = np.full(shp, np.inf); Z = np.zeros(shp); S = np.zeros(shp); E = np.zeros(shp, bool); I = np.zeros(shp, np.int32)
        m = len(pts) - 1
        for k in range(m):
            ax, ay, az = pts[k][:3]; bx, by, bz = pts[k + 1][:3]
            sl = self._bbox(min(ax, bx) - margin, max(ax, bx) + margin, min(ay, by) - margin, max(ay, by) + margin)
            px = self.X[sl]; py = self.Y[sl]
            vx, vy = bx - ax, by - ay
            L2 = vx * vx + vy * vy + 1e-9
            t = ((px - ax) * vx + (py - ay) * vy) / L2
            tc = np.clip(t, 0, 1)
            qx = ax + tc * vx; qy = ay + tc * vy
            d = np.hypot(px - qx, py - qy)
            z = az + tc * (bz - az)
            side = np.hypot(px, py) - np.hypot(qx, qy)
            end = ((k == 0) & (t < 0)) | ((k == m - 1) & (t > 1))
            better = d < D[sl]
            D[sl] = np.where(better, d, D[sl]); Z[sl] = np.where(better, z, Z[sl])
            S[sl] = np.where(better, side, S[sl]); E[sl] = np.where(better, end, E[sl])
            I[sl] = np.where(better, k, I[sl])
        return D, Z, S, E, I

    def corridor(self, pts, width, rough=0.0, mask="R", mask_v=1.0, wall=1.8, wall_d=7.0, drop=1.6, drop_d=12.0,
                 seed=0, sides=True, fill_only_sides=False):
        half = width / 2
        D, Z, S, E, I = self.nearest(pts, half + max(wall_d, drop_d) + 2)
        H = self.H
        surf = D <= half
        if rough > 0:
            Z = Z + (fbm(self.X, self.Y, 0.35, 3, seed) - 0.5) * 2 * rough * np.clip(D / max(half, 1e-3), 0.3, 1.0)
        H[surf] = Z[surf]
        self.locked |= surf
        if mask:
            mk = self.maskR if mask == "R" else self.maskG
            fade = np.clip(1.0 - (D - half) / 1.5, 0, 1) * mask_v
            mk[:] = np.maximum(mk, np.where(D <= half + 1.5, fade, 0))
        if not sides:
            return D, Z, I
        free = ~self.locked & ~E
        dd = D - half
        if fill_only_sides:
            # embankment where natural is lower; cuts limited to ~58 deg walls (no grid sawtooth)
            band = free & (dd > 0) & (dd <= wall_d) & (H < Z)
            H[band] = np.maximum(H[band], Z[band] - dd[band] * drop)
            cut = free & (dd > 0) & (dd <= 25) & (H > Z)
            H[cut] = np.minimum(H[cut], Z[cut] + 1.0 + dd[cut] * 1.6)
            return D, Z, I
        # inner side: only a low kerb of rock (natural slope provides the wall; no artificial fins)
        inner = free & (S < 0) & (dd > 0) & (dd <= 1.5)
        H[inner] = np.maximum(H[inner], Z[inner] + dd[inner] * wall)
        # limit the cut wall to ~60 deg so the 2.5 m grid does not saw-tooth
        cutw = free & (dd > 0) & (dd <= 25)
        H[cutw] = np.minimum(H[cutw], Z[cutw] + 1.6 + dd[cutw] * 1.75)
        outer = free & (S >= 0) & (dd > 0) & (dd <= drop_d)
        H[outer] = np.minimum(H[outer], Z[outer] - 0.35 - dd[outer] * drop)
        return D, Z, I

    def disc(self, cx, cy, radius, z, mask="R", mask_v=1.0, wall=1.8, wall_d=8, drop=1.7, drop_d=14, rough=0.0, seed=0):
        sl = self._bbox(cx - radius - drop_d, cx + radius + drop_d, cy - radius - drop_d, cy + radius + drop_d)
        px, py = self.X[sl], self.Y[sl]
        d = np.hypot(px - cx, py - cy)
        H = self.H[sl]; L = self.locked[sl]
        surf = d <= radius
        zz = z + ((fbm(px, py, 0.4, 2, seed) - 0.5) * 2 * rough if rough else 0)
        H[surf] = np.broadcast_to(zz, H.shape)[surf]
        L |= surf
        side = np.hypot(px, py) - math.hypot(cx, cy)
        dd = d - radius
        free = ~L
        inner = free & (side < 0) & (dd > 0) & (dd <= 1.5)
        H[inner] = np.maximum(H[inner], z + dd[inner] * wall)
        outer = free & (side >= 0) & (dd > 0) & (dd <= drop_d)
        H[outer] = np.minimum(H[outer], z - 0.4 - dd[outer] * drop)
        if mask:
            mk = (self.maskR if mask == "R" else self.maskG)[sl]
            mk[:] = np.maximum(mk, np.where(d <= radius + 1.2, np.clip(1 - dd / 1.2, 0, 1) * mask_v, 0))


def compute_heights(save=True):
    D = C.derived()
    T = C.LAYOUT["terrain"]; NZ = T["noise"]; PR = T["profile"]
    X, Y, half, cell, n = _grid()
    R = np.hypot(X, Y)
    TH = np.arctan2(Y, X)

    # jagged rim: perturb radius used by the profile near the summit
    rim_n = fbm(np.cos(TH) * 3.0 + 10, np.sin(TH) * 3.0 + 10, 1.0, 4, C.SEED + 3) - 0.5
    rim_w = np.clip(1.0 - np.abs(R - PR["cliff_r"]) / 30.0, 0, 1)
    Reff = R + rim_n * 2 * NZ["rim_jag_amp"] * rim_w
    H = _profile_np(Reff)

    # big aretes (sharp radial ridges) + broad and fine rock noise on the face
    face_w = np.clip((R - PR["cliff_r"]) / 30.0, 0, 1) * np.clip((PR["abyss_r1"] - R) / 60.0, 0, 1)
    ar = C.rng("aretes")
    ridges = np.zeros_like(R)
    cnt = NZ["arete_count"]
    for i in range(cnt):
        th0 = 2 * math.pi * i / cnt + ar.uniform(-0.25, 0.25)
        amp = ar.uniform(*NZ["arete_amp"])
        wid = ar.uniform(*NZ["arete_width"])
        dth = np.abs((TH - th0 + np.pi) % (2 * np.pi) - np.pi)
        arc = R * dth
        # crest wanders a little with radius
        arc = np.abs(arc + (fbm(R * 0.02 + i * 7, R * 0.0 + i, 1.0, 2, C.SEED + 40 + i) - 0.5) * wid * 1.2)
        shape = np.clip(1 - arc / wid, 0, 1) ** 1.6
        along = np.clip((R - PR["cliff_r"] + 6) / 30.0, 0, 1) * np.clip((PR["abyss_r1"] - R) / 160.0, 0, 1) ** 0.7
        ridges = np.maximum(ridges, amp * shape * along)
    broad = fbm(X, Y, 1 / 45.0, 4, C.SEED + 7) - 0.5
    rock = ridged(X, Y, 1 / 13.0, 3, C.SEED + 8) - 0.4
    H += ridges + (broad * 2 * NZ["face_broad_amp"] + rock * 2 * NZ["face_detail_amp"]) * face_w
    # cliff band roughness
    cliff_w = np.clip(1 - np.abs(R - (PR["plateau_r"] + PR["cliff_r"]) / 2) / 10.0, 0, 1)
    H += (fbm(X, Y, 1 / 6.0, 3, C.SEED + 9) - 0.5) * 3.0 * cliff_w
    # plateau: gentle undulation, very jagged rim crags
    plat_w = np.clip((PR["plateau_r"] - R) / 8.0, 0, 1)
    H += (fbm(X, Y, 1 / 22.0, 3, C.SEED + 11) - 0.35) * 2 * NZ["plateau_rough_amp"] * plat_w
    cr = C.rng("crag_shape")
    for (cx, cy, rad, hgt) in D["crags"]:
        tang = np.array([-cy, cx]) / max(1e-6, math.hypot(cx, cy))
        for sub in range(3):
            off = (sub - 1) * rad * 0.7 + cr.uniform(-2, 2)
            sx, sy = cx + tang[0] * off, cy + tang[1] * off
            sr = rad * cr.uniform(0.75, 1.05)
            sh = hgt * (1.0 if sub == 1 else cr.uniform(0.45, 0.75))
            d = np.hypot(X - sx, Y - sy)
            k = np.clip(1 - d / sr, 0, 1) ** 0.55
            jag = 0.8 + 0.3 * ridged(X, Y, 1 / 6.0, 3, C.SEED + int(sx * 3)) + 0.15 * (fbm(X, Y, 1 / 2.5, 2, C.SEED + 77) - 0.5)
            H = np.where(k > 0, np.maximum(H, PR["plateau_z"] - 8 + k * (sh + 8) * jag), H)

    cv = Carver(X, Y, H)

    # summit: courtyard + temple pad exactly flat
    cz = PR["plateau_z"]
    cc = D["courtyard"]["c"]
    sl = cv._bbox(cc.x - 40, cc.x + 40, cc.y - 40, cc.y + 40)
    dc = np.hypot(X[sl] - cc.x, Y[sl] - cc.y)
    Hs = H[sl]
    Hs[dc <= D["courtyard"]["radius"] + 3] = cz
    cv.maskG[sl] = np.maximum(cv.maskG[sl], (dc <= D["courtyard"]["radius"] + 1).astype(np.float32) * 0.0)
    tf = D["temple"]
    rel_x = X - tf["front"].x; rel_y = Y - tf["front"].y
    uu = rel_x * tf["axis"].x + rel_y * tf["axis"].y
    vv = rel_x * tf["side"].x + rel_y * tf["side"].y
    pad = (uu >= -6) & (uu <= tf["length"] + 4) & (np.abs(vv) <= tf["width"] / 2 + 4)
    H[pad] = cz
    cv.locked |= pad
    st = D["stair"]

    # routes
    roads = D["routes"]
    road = roads["ancient_road"]
    cv.corridor(road["pts"], road["width"], rough=road["rough"], mask="R", mask_v=0.85, wall=0.9, seed=C.SEED + 21)
    # caravan platform
    pf = D["platform"]
    cv.disc(pf["c"].x, pf["c"].y, pf["radius"], pf["c"].z, mask="R", mask_v=0.7, rough=0.1, seed=C.SEED + 23)

    # ascent: uniform grade from the road (computed in fn_common.derived)
    asc = roads["frozen_ascent"]
    cv.corridor(asc["pts"], asc["width"], rough=asc["rough"], mask="R", mask_v=0.55, wall=1.6, drop=1.3, seed=C.SEED + 25)

    pil = roads["pilgrim_path"]
    q0 = pil["pts"][0]
    az = min(asc["pts"], key=lambda q: (q[0] - q0[0]) ** 2 + (q[1] - q0[1]) ** 2)[2]
    offp = az - q0[2]
    pil["pts"] = [(q[0], q[1], q[2] + offp * max(0.0, 1 - i / 8.0), q[3]) for i, q in enumerate(pil["pts"])]
    cv.corridor(pil["pts"], pil["width"], rough=pil["rough"], mask="G", mask_v=0.75, wall=1.4, drop=1.2, seed=C.SEED + 27)

    # spur to the hidden cave (ch.12), flat
    cave = D["cave"]
    near = min(pil["pts"], key=lambda q: (q[0] - cave.x) ** 2 + (q[1] - cave.y) ** 2)
    spur = [(near[0], near[1], near[2], 0), (cave.x, cave.y, near[2] + 0.4, 0)]
    cv.corridor(spur, 3.6, rough=0.15, mask="R", mask_v=0.3, wall=2.2, drop=1.2, seed=C.SEED + 29)
    cv.disc(cave.x, cave.y, 4.5, near[2] + 0.4, mask=None, wall=3.0)
    D["cave_floor_z"] = near[2] + 0.4

    # alcove floor on the ascent corner
    al = D["alcove"]
    an = min(asc["pts"], key=lambda q: (q[0] - al.x) ** 2 + (q[1] - al.y) ** 2)
    alc = [(an[0], an[1], an[2], 0), (al.x, al.y, an[2] + 0.2, 0)]
    cv.corridor(alc, 3.0, rough=0.1, mask="R", mask_v=0.3, wall=2.4, drop=1.0, seed=C.SEED + 31)
    cv.disc(al.x, al.y, 3.8, an[2] + 0.2, mask=None, wall=3.0)
    D["alcove_floor_z"] = an[2] + 0.2

    # terrace pad + stair ramp
    tr = D["terrace"]
    cv.disc(tr["c"].x, tr["c"].y, tr["radius"] + 0.5, tr["c"].z, mask="G", mask_v=0.9, drop=1.9)
    a, b, d = st["a"], st["b"], st["dir"]
    ext_a = a - Vector((d.x, d.y, 0)) * 2.0
    ext_b = b + Vector((d.x, d.y, 0)) * 4.0
    ramp = [(ext_a.x, ext_a.y, a.z, 0), (a.x, a.y, a.z, 0), (b.x, b.y, b.z, 0), (ext_b.x, ext_b.y, b.z, 0)]
    cv.corridor(ramp, st["width"] + 2.0, mask=None, wall_d=12, drop=1.4, fill_only_sides=True)

    # collapsed road: drop the surface inside the collapsed theta range (unlock it)
    lo, hi = sorted(road["collapsed"])
    cpts = [q for q in road["pts"] if lo <= q[3] <= hi]
    if len(cpts) > 1:
        Dd, Zz, _, _, _ = cv.nearest(cpts, road["width"] / 2 + 8)
        hole = Dd <= road["width"] / 2 + 3.0
        depth = 9.0 + 6.0 * fbm(X, Y, 1 / 7.0, 3, C.SEED + 33)
        H[hole] = np.minimum(H[hole], Zz[hole] - depth[hole] * np.clip(1 - (Dd[hole] - road["width"] / 2) / 3.5, 0.35, 1))
        cv.locked[hole] = False
        cv.maskR[hole] = 0
    D["collapse_pts"] = cpts

    # light smoothing of everything that is not a walkable surface (removes single-vertex spikes)
    for _ in range(2):
        Hp = np.pad(H, 1, mode="edge")
        blur = (Hp[:-2, :-2] + Hp[:-2, 1:-1] + Hp[:-2, 2:] + Hp[1:-1, :-2] + Hp[1:-1, 1:-1] + Hp[1:-1, 2:] + Hp[2:, :-2] + Hp[2:, 1:-1] + Hp[2:, 2:]) / 9.0
        H = np.where(cv.locked, H, 0.55 * H + 0.45 * blur)
    # outer world edge: invisible to the player, but keep the map closed (clamp at abyss)
    H = np.maximum(H, PR["abyss_z"])

    if save:
        os.makedirs(C.P("cache"), exist_ok=True)
        np.save(C.P("cache", "terrain_heights.npy"), H.astype(np.float32))
        np.save(C.P("cache", "terrain_mask.npy"), np.stack([cv.maskR, cv.maskG], -1).astype(np.float32))
        C.invalidate_height_cache()
    return H, np.stack([cv.maskR, cv.maskG], -1)


# ----------------------------------------------------------- terrain mesh
def build_terrain_mesh(H, M, chunks=6):
    col = C.coll("01_Black_Mountain")
    X, Y, half, cell, n = _grid()
    step = (n - 1) // chunks
    mat = C.mat("M_Terrain")
    objs = []
    for cj in range(chunks):
        for ci in range(chunks):
            i0, i1 = ci * step, (ci + 1) * step if ci < chunks - 1 else n - 1
            j0, j1 = cj * step, (cj + 1) * step if cj < chunks - 1 else n - 1
            sx = X[j0:j1 + 1, i0:i1 + 1]; sy = Y[j0:j1 + 1, i0:i1 + 1]; sz = H[j0:j1 + 1, i0:i1 + 1]
            if sz.max() < C.LAYOUT["terrain"]["profile"]["abyss_z"] + 0.5:
                continue  # pure abyss floor chunk: covered by the abyss plane
            rows, cols = sz.shape
            verts = np.stack([sx.ravel(), sy.ravel(), sz.ravel()], -1)
            idx = np.arange(rows * cols).reshape(rows, cols)
            q = np.stack([idx[:-1, :-1].ravel(), idx[:-1, 1:].ravel(), idx[1:, 1:].ravel(), idx[1:, :-1].ravel()], -1)
            name = f"TER_Chunk_{cj}{ci}"
            me = bpy.data.meshes.get(name) or bpy.data.meshes.new(name)
            me.clear_geometry()
            me.vertices.add(len(verts))
            me.vertices.foreach_set("co", verts.astype(np.float32).ravel())
            me.loops.add(q.size)
            me.loops.foreach_set("vertex_index", q.astype(np.int32).ravel())
            me.polygons.add(len(q))
            me.polygons.foreach_set("loop_start", (np.arange(len(q)) * 4).astype(np.int32))
            me.update(calc_edges=True)
            me.validate()
            # vertex colour mask
            ca = me.color_attributes.new("FN_Mask", "FLOAT_COLOR", "POINT")
            mm = M[j0:j1 + 1, i0:i1 + 1].reshape(-1, 2)
            colr = np.zeros((len(verts), 4), np.float32)
            colr[:, 0] = mm[:, 0]; colr[:, 1] = mm[:, 1]; colr[:, 3] = 1
            ca.data.foreach_set("color", colr.ravel())
            # planar UVs (1 tile / 8 m)
            uv = me.uv_layers.new(name="UVMap")
            lv = q.ravel()
            uvs = np.stack([verts[lv, 0] / 8.0, verts[lv, 1] / 8.0], -1).astype(np.float32)
            uv.data.foreach_set("uv", uvs.ravel())
            me.materials.append(mat)
            me.polygons.foreach_set("use_smooth", np.ones(len(q), bool))
            o = C.obj_from_mesh(name, me, col)
            objs.append(o)
    # abyss floor beyond the map
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, radius=2600, segments=48)
    C.bm_transform(bm, __import__("mathutils").Matrix.Translation((0, 0, C.LAYOUT["terrain"]["profile"]["abyss_z"] - 2)))
    me = C.mesh_from_bm(bm, "TER_AbyssFloor")
    C.set_mats(me, [C.mat("M_Distant_Rock")])
    af = C.obj_from_mesh("TER_AbyssFloor", me, col)
    af.hide_render = True  # the abyss reads as a black void through the fog
    return objs


# ----------------------------------------------------------- dressing helpers
def _slab_protos():
    out = []
    for k, (sx, sy) in enumerate(((1.1, 0.8), (0.9, 0.7), (1.3, 0.9), (0.8, 0.6))):
        def b(name, sx=sx, sy=sy, k=k):
            bm = bmesh.new()
            C.bm_box(bm, 0, 0, -0.22, sx, sy, 0.3)
            # chip corners
            for v in bm.verts:
                v.co.x *= 1 - 0.08 * C.rng(f"slab{k}{v.index}").random()
                v.co.y *= 1 - 0.08 * C.rng(f"slabY{k}{v.index}").random()
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.04, segments=1, affect="EDGES")
            me = C.mesh_from_bm(bm, name)
            C.set_mats(me, [C.mat("M_Stone_Paving")])
            return me
        out.append(C.proto(f"MSH_ROAD_Slab{k}", b))
    return out


def _rock_protos(prefix, count=6, base_r=1.0):
    out = []
    for k in range(count):
        def b(name, k=k):
            me = C.rock_mesh(name, radius=base_r, seed=k * 3 + 1, flat=0.6 + 0.08 * (k % 3), detail=2, jag=0.38)
            C.set_mats(me, [C.mat("M_Rock_Black")])
            return me
        out.append(C.proto(f"MSH_{prefix}_Rock{k}", b))
    return out


def _snow_drift_proto():
    def b(name):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=7, radius=1.0)
        for v in bm.verts:
            v.co.x *= 2.2; v.co.y *= 1.0
            v.co.z = max(v.co.z, -0.05) * 0.45
        me = C.mesh_from_bm(bm, name)
        C.set_mats(me, [C.mat("M_Snow_Dirty")])
        for p in me.polygons:
            p.use_smooth = True
        return me
    return C.proto("MSH_ROAD_SnowDrift", b)


def _ice_proto():
    def b(name):
        bm = bmesh.new()
        bmesh.ops.create_circle(bm, cap_ends=True, radius=1.0, segments=10)
        for v in bm.verts:
            if v.co.length > 0.01:
                v.co *= 0.75 + 0.4 * C.rng(f"ice{v.index}").random()
        bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=0.06)
        me = C.mesh_from_bm(bm, name)
        C.set_mats(me, [C.mat("M_Ice")])
        return me
    return C.proto("MSH_ASC_IcePatch", b)


def _place_on_ground(o, sink=0.0, align=False):
    x, y = o.location.x, o.location.y
    o.location.z = C.ground(x, y) - sink
    if align:
        n = C.ground_normal(x, y, 1.2)
        o.rotation_euler.x += math.atan2(n.y, n.z) * -1 * 0.8
        o.rotation_euler.y += math.atan2(n.x, n.z) * 0.8


def _route_frame(pts, i):
    a = pts[max(0, i - 1)]; b = pts[min(len(pts) - 1, i + 1)]
    t = Vector((b[0] - a[0], b[1] - a[1], 0)).normalized()
    nrm = Vector((-t.y, t.x, 0))
    # nrm points to the left of travel; make it point outward (away from mountain axis)
    if nrm.dot(Vector((pts[i][0], pts[i][1], 0))) < 0:
        nrm = -nrm
    return t, nrm


def dress_road(D):
    col = C.coll("02_Ancient_Road")
    r = C.rng("road")
    slabs = _slab_protos()
    rocks = _rock_protos("ROAD", 6, 0.6)
    drift = _snow_drift_proto()
    road = D["routes"]["ancient_road"]
    pts = road["pts"]
    lo, hi = sorted(road["collapsed"])
    w = road["width"]
    cnt = 0
    for i in range(0, len(pts), 1):
        th = pts[i][3]
        if lo - 2 <= th <= hi + 2:
            continue
        t, nrm = _route_frame(pts, i)
        yaw = math.atan2(t.y, t.x)
        # rows of partly buried paving (old & crumbling: ~45% present)
        for k in range(-3, 4):
            if r.random() > 0.45:
                continue
            off = k * 1.15 + r.uniform(-0.15, 0.15)
            p = Vector((pts[i][0], pts[i][1], 0)) + nrm * off + t * r.uniform(-0.3, 0.3)
            o = C.inst(f"ROAD_Slab_{cnt:04d}", slabs[r.randrange(4)], col, (p.x, p.y, 0), (r.uniform(-0.05, 0.05), r.uniform(-0.05, 0.05), yaw + r.uniform(-0.12, 0.12)))
            _place_on_ground(o, sink=r.uniform(0.0, 0.12))
            cnt += 1
        # damaged outer edge kerb stones, with gaps
        if i % 1 == 0 and r.random() < 0.55:
            p = Vector((pts[i][0], pts[i][1], 0)) + nrm * (w / 2 - 0.35)
            o = C.inst(f"ROAD_Kerb_{cnt:04d}", slabs[r.randrange(4)], col, (p.x, p.y, 0),
                       (r.uniform(-0.25, 0.25), r.uniform(-0.35, 0.1), yaw + r.uniform(-0.2, 0.2)), (1.0, 0.7, 1.6))
            _place_on_ground(o, sink=-0.05)
            cnt += 1
        # loose rocks / snow drifts at the foot of the rock wall
        if r.random() < 0.18:
            p = Vector((pts[i][0], pts[i][1], 0)) - nrm * (w / 2 - r.uniform(0.8, 1.6))
            o = C.inst(f"ROAD_Rock_{cnt:04d}", rocks[r.randrange(6)], col, (p.x, p.y, 0), (r.uniform(0, 6.28), r.uniform(-0.3, 0.3), r.uniform(0, 6.28)), r.uniform(0.4, 1.3))
            _place_on_ground(o, sink=0.15)
            cnt += 1
        if r.random() < 0.12:
            p = Vector((pts[i][0], pts[i][1], 0)) - nrm * (w / 2 - 1.3)
            o = C.inst(f"ROAD_Drift_{cnt:04d}", drift, col, (p.x, p.y, 0), (0, 0, yaw), (r.uniform(0.8, 1.8), r.uniform(0.7, 1.2), r.uniform(0.6, 1.2)))
            _place_on_ground(o, sink=0.1)
            cnt += 1
    C.log(AGENT, f"road dressing {cnt}")


def dress_destroyed(D):
    col = C.coll("05_Destroyed_Road")
    r = C.rng("collapse")
    rocks = _rock_protos("DST", 6, 1.0)
    slabs = _slab_protos()
    cpts = D["collapse_pts"]
    cnt = 0
    for i, q in enumerate(cpts):
        if i % 2:
            continue
        t, nrm = _route_frame(cpts, i)
        for k in range(r.randint(1, 3)):
            p = Vector((q[0], q[1], 0)) + nrm * r.uniform(-4, 5) + t * r.uniform(-1, 1)
            o = C.inst(f"DST_Rubble_{cnt:03d}", rocks[r.randrange(6)], col, (p.x, p.y, 0),
                       (r.uniform(0, 6.28), r.uniform(0, 6.28), r.uniform(0, 6.28)), r.uniform(0.6, 2.6))
            _place_on_ground(o, sink=0.4)
            cnt += 1
    # broken slab lips at both ends of the gap, tilted into the void
    road = D["routes"]["ancient_road"]["pts"]
    lo, hi = sorted(D["routes"]["ancient_road"]["collapsed"])
    for edge_th, sgn in ((hi + 1.5, 1), (lo - 1.5, -1)):
        q = min(road, key=lambda p: abs(p[3] - edge_th))
        i = road.index(q)
        t, nrm = _route_frame(road, i)
        for k in range(-3, 4):
            p = Vector((q[0], q[1], 0)) + nrm * (k * 1.2)
            yaw = math.atan2(t.y, t.x)
            o = C.inst(f"DST_Lip_{cnt:03d}", slabs[r.randrange(4)], col, (p.x, p.y, 0),
                       (r.uniform(-0.4, 0.4), sgn * r.uniform(0.15, 0.6), yaw), 1.2)
            _place_on_ground(o, sink=0.25)
            cnt += 1
    # a few large boulders that came down the face (the rockfall)
    mid = cpts[len(cpts) // 2]
    for k in range(5):
        p = Vector((mid[0], mid[1], 0)) * (1 - r.uniform(-0.02, 0.05)) + Vector((r.uniform(-12, 12), r.uniform(-12, 12), 0))
        o = C.inst(f"DST_Boulder_{k:02d}", rocks[k % 6], col, (p.x, p.y, 0), (r.uniform(0, 6.28), 0, r.uniform(0, 6.28)), r.uniform(3.0, 5.5))
        _place_on_ground(o, sink=1.0)
    C.log(AGENT, f"destroyed road pieces {cnt}")


def _shell_mesh(name, rx, ry, rz, open_deg=55, seed=0, thick=2.2):
    """Hollow rock dome open towards -Y (local). Origin at floor centre."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=14, radius=1.0)
    kill = [v for v in bm.verts if v.co.z < -0.02 or (v.co.y < 0 and math.degrees(math.acos(max(-1, min(1, -v.co.y / max(1e-6, v.co.length))))) < open_deg)]
    bmesh.ops.delete(bm, geom=kill, context="VERTS")
    from mathutils import noise
    off = Vector((seed * 5.1, seed * 2.3, 1.7))
    for v in bm.verts:
        k = 1 + 0.16 * noise.noise(v.co * 2.2 + off) + 0.06 * noise.noise(v.co * 6 + off)
        v.co = Vector((v.co.x * rx * k, v.co.y * ry * k, v.co.z * rz * k))
    bmesh.ops.reverse_faces(bm, faces=bm.faces)  # inside faces outward
    me = C.mesh_from_bm(bm, name)
    for p in me.polygons:
        p.use_smooth = False
    C.set_mats(me, [C.mat("M_Rock_Black")])
    return me


def _shell_obj(name, me, col, loc, yaw, thick):
    o = C.obj_from_mesh(name, me, col, loc=loc, rot=(0, 0, yaw))
    mod = o.modifiers.new("Solidify", "SOLIDIFY")
    mod.thickness = thick
    mod.offset = -1.0  # grow outward (faces were flipped)
    mod.use_even_offset = True
    return o


def dress_ascent(D):
    col = C.coll("06_Frozen_Ascent")
    r = C.rng("ascent")
    rocks = _rock_protos("ASC", 6, 1.0)
    ice = _ice_proto()
    drift = _snow_drift_proto()
    asc = D["routes"]["frozen_ascent"]["pts"]
    w = D["routes"]["frozen_ascent"]["width"]
    cnt = 0
    for i in range(0, len(asc), 3):
        t, nrm = _route_frame(asc, i)
        q = asc[i]
        # boulders on the outer lip and against the wall -> narrow passages
        if r.random() < 0.35:
            side = r.choice((-1, 1))
            p = Vector((q[0], q[1], 0)) + nrm * side * (w / 2 + r.uniform(0.6, 2.5))
            o = C.inst(f"ASC_Boulder_{cnt:03d}", rocks[r.randrange(6)], col, (p.x, p.y, 0), (r.uniform(0, 6.28), r.uniform(-0.3, 0.3), r.uniform(0, 6.28)), r.uniform(1.2, 2.8))
            _place_on_ground(o, sink=0.6)
            cnt += 1
        if r.random() < 0.45:
            p = Vector((q[0], q[1], 0)) + nrm * r.uniform(-w / 2.5, w / 2.5)
            o = C.inst(f"ASC_Stone_{cnt:03d}", rocks[r.randrange(6)], col, (p.x, p.y, 0), (r.uniform(0, 6.28), r.uniform(0, 6.28), r.uniform(0, 6.28)), r.uniform(0.15, 0.45))
            _place_on_ground(o, sink=0.05)
            cnt += 1
        if r.random() < 0.22:
            p = Vector((q[0], q[1], 0)) + nrm * r.uniform(-w / 3, w / 3)
            o = C.inst(f"ASC_Ice_{cnt:03d}", ice, col, (p.x, p.y, 0), (0, 0, r.uniform(0, 6.28)), (r.uniform(0.8, 2.0), r.uniform(0.6, 1.3), 1))
            _place_on_ground(o, sink=-0.02, align=True)
            cnt += 1
        if r.random() < 0.25:
            p = Vector((q[0], q[1], 0)) - nrm * (w / 2 - 1.0)
            o = C.inst(f"ASC_Ledge_{cnt:03d}", drift, col, (p.x, p.y, 0), (0, 0, math.atan2(t.y, t.x)), (r.uniform(1, 1.8), 0.9, r.uniform(0.6, 1.1)))
            _place_on_ground(o, sink=0.15)
            cnt += 1
    # ch.10 alcove behind a narrow ledge: shallow rock overhang facing the path
    al = D["alcove"]
    an = min(asc, key=lambda q: (q[0] - al.x) ** 2 + (q[1] - al.y) ** 2)
    yaw = math.atan2(an[1] - al.y, an[0] - al.x) + math.pi / 2  # local -Y faces the path
    me = _shell_mesh("MSH_ASC_AlcoveShell", 4.2, 3.6, 3.4, open_deg=62, seed=2)
    _shell_obj("ASC_AlcoveShelter", me, col, (al.x, al.y, D["alcove_floor_z"] - 0.2), yaw, 2.4)
    # screening rocks in front (hide the fire)
    fx = Vector((math.cos(yaw - math.pi / 2), math.sin(yaw - math.pi / 2), 0))
    for k, lat in enumerate((-2.6, 2.4)):
        p = Vector((al.x, al.y, 0)) + fx * 4.4 + Vector((-fx.y, fx.x, 0)) * lat
        o = C.inst(f"ASC_AlcoveScreen_{k}", rocks[k], col, (p.x, p.y, 0), (0.2, 0, r.uniform(0, 6.28)), (1.6, 1.2, 1.5))
        _place_on_ground(o, sink=0.5)
    C.log(AGENT, f"ascent pieces {cnt}")


def dress_pilgrim(D):
    col = C.coll("07_Pilgrim_Path")
    r = C.rng("pilgrim")
    slabs = _slab_protos()
    rocks = _rock_protos("PIL", 6, 1.0)
    pil = D["routes"]["pilgrim_path"]["pts"]
    cnt = 0
    for i in range(len(pil)):
        t, nrm = _route_frame(pil, i)
        yaw = math.atan2(t.y, t.x)
        for k in (-1, 0, 1):
            if r.random() > 0.5:
                continue
            p = Vector((pil[i][0], pil[i][1], 0)) + nrm * (k * 1.25) + t * r.uniform(-0.3, 0.3)
            o = C.inst(f"PIL_Slab_{cnt:03d}", slabs[r.randrange(4)], col, (p.x, p.y, 0), (r.uniform(-0.06, 0.06), r.uniform(-0.06, 0.06), yaw + r.uniform(-0.2, 0.2)))
            _place_on_ground(o, sink=r.uniform(0.05, 0.16))
            cnt += 1
    # blank weathered way-stones (no symbols), some toppled
    def stele(name):
        bm = bmesh.new()
        C.bm_box(bm, 0, 0, 0, 0.75, 0.35, 2.1)
        for v in bm.verts:
            if v.co.z > 2.0:
                v.co.x *= 0.82
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.05, segments=1, affect="EDGES")
        me = C.mesh_from_bm(bm, name)
        C.set_mats(me, [C.mat("M_Stone_Weathered")])
        return me
    sm = C.proto("MSH_PIL_Stele", stele)
    k = 0
    for i in range(6, len(pil), 14):
        t, nrm = _route_frame(pil, i)
        p = Vector((pil[i][0], pil[i][1], 0)) - nrm * 3.4
        toppled = k % 3 == 2
        o = C.inst(f"PIL_WayStone_{k:02d}", sm, col, (p.x, p.y, 0),
                   ((1.35 if toppled else r.uniform(-0.08, 0.08)), r.uniform(-0.08, 0.08), math.atan2(t.y, t.x)))
        _place_on_ground(o, sink=0.3 if not toppled else -0.1)
        k += 1
    # ch.12: tall rocks hiding the crevice of the small cave + the cave shell
    cave = D["cave"]
    near = min(pil, key=lambda q: (q[0] - cave.x) ** 2 + (q[1] - cave.y) ** 2)
    yaw = math.atan2(near[1] - cave.y, near[0] - cave.x) + math.pi / 2
    me = _shell_mesh("MSH_PIL_CaveShell", 4.0, 5.0, 3.4, open_deg=24, seed=5)
    _shell_obj("PIL_HiddenCave", me, col, (cave.x, cave.y, D["cave_floor_z"] - 0.2), yaw, 3.0)
    fx = Vector((math.cos(yaw - math.pi / 2), math.sin(yaw - math.pi / 2), 0))
    for j, (fwd, lat, s) in enumerate(((6.5, -2.4, 2.4), (7.2, 2.6, 2.8), (9.5, -0.6, 1.6))):
        p = Vector((cave.x, cave.y, 0)) + fx * fwd + Vector((-fx.y, fx.x, 0)) * lat
        o = C.inst(f"PIL_CaveScreenRock_{j}", rocks[j], col, (p.x, p.y, 0), (0, 0, r.uniform(0, 6.28)), (s * 0.8, s * 0.8, s * 1.6))
        _place_on_ground(o, sink=0.6)
    C.log(AGENT, f"pilgrim pieces {cnt}")


def build_distant(D):
    col = C.coll("18_Distant_Mountains")
    dr = C.LAYOUT["distant_range"]
    r = C.rng("distant")
    protos = []
    for k in range(7):
        def b(name, k=k):
            bm = bmesh.new()
            rings, segs = 18, 44
            from mathutils import noise
            verts = [[None] * segs for _ in range(rings)]
            top = bm.verts.new((0, 0, 1.0))
            for i in range(rings):
                rr = (i + 1) / rings
                for j in range(segs):
                    a = 2 * math.pi * j / segs
                    p = Vector((math.cos(a) * rr, math.sin(a) * rr, 0))
                    ridge = 1 - abs(noise.noise(Vector((math.cos(a) * 2.5 + k, math.sin(a) * 2.5, rr * 1.5))))
                    h = (1 - rr) ** 1.25 * (0.75 + 0.5 * ridge) + 0.06 * noise.noise(p * 7 + Vector((k, 0, 0)))
                    verts[i][j] = bm.verts.new((p.x, p.y, max(0.0, h) if i < rings - 1 else -0.05))
            for j in range(segs):
                bm.faces.new((top, verts[0][j], verts[0][(j + 1) % segs]))
            for i in range(rings - 1):
                for j in range(segs):
                    jj = (j + 1) % segs
                    bm.faces.new((verts[i][j], verts[i + 1][j], verts[i + 1][jj], verts[i][jj]))
            me = C.mesh_from_bm(bm, name)
            C.set_mats(me, [C.mat("M_Distant_Rock")])
            for p in me.polygons:
                p.use_smooth = True
            return me
        protos.append(C.proto(f"MSH_DIS_Peak{k}", b))
    for i in range(dr["count"]):
        a = 2 * math.pi * i / dr["count"] + r.uniform(-0.1, 0.1)
        rad = r.uniform(dr["r_min"], dr["r_max"])
        topz = r.uniform(dr["top_z_min"], dr["top_z_max"]) * (rad / dr["r_max"]) ** 0.3
        base = dr["base_z"]
        hgt = topz - base
        width = hgt * r.uniform(*dr.get("width_factor", [0.9, 1.4]))
        o = C.inst(f"DIS_Peak_{i:02d}", protos[i % 7], col, (math.cos(a) * rad, math.sin(a) * rad, base),
                   (0, 0, r.uniform(0, 6.28)), (width, width * r.uniform(0.7, 1.2), hgt))
    C.log(AGENT, "distant range placed")


# ----------------------------------------------------------- anchors / exports
def write_anchors(D):
    rd = D["routes"]
    road = rd["ancient_road"]
    def on_road(th):
        q = min(road["pts"], key=lambda p: abs(p[3] - th))
        return [round(q[0], 2), round(q[1], 2), round(C.ground(q[0], q[1]), 2)]
    pf = D["platform"]["c"]
    outward = Vector((pf.x, pf.y, 0)).normalized()
    edge = Vector((pf.x, pf.y, 0)) + outward * (D["platform"]["radius"] - 1.5)
    lo, hi = sorted(road["collapsed"])
    tm = D["temple"]
    ax3 = Vector((tm["axis"].x, tm["axis"].y, 0))
    ent = tm["front"] - ax3 * 11.5
    altar = tm["front"] + ax3 * 48.5 + Vector((0, 0, 2.4))
    st = D["stair"]
    A = {
        "caravan_spawn": on_road(-62),
        "caravan_resting_area": [round(pf.x, 2), round(pf.y, 2), round(C.ground(pf.x, pf.y), 2)],
        "cliff_encounter": [round(edge.x, 2), round(edge.y, 2), round(C.ground(edge.x, edge.y), 2)],
        "destroyed_road": on_road((lo + hi) / 2),
        "natural_ascent": [round(v, 2) for v in rd["frozen_ascent"]["pts"][0][:3]],
        "alcove_shelter": [round(D["alcove"].x, 2), round(D["alcove"].y, 2), round(D["alcove_floor_z"], 2)],
        "hidden_cave": [round(D["cave"].x, 2), round(D["cave"].y, 2), round(D["cave_floor_z"], 2)],
        "pilgrim_path": [round(v, 2) for v in rd["pilgrim_path"]["pts"][0][:3]],
        "intermediate_terrace": [round(v, 2) for v in D["terrace"]["c"]],
        "staircase_entrance": [round(v, 2) for v in st["a"]],
        "staircase_top": [round(v, 2) for v in st["b"]],
        "summit_courtyard": [round(v, 2) for v in D["courtyard"]["c"]],
        "temple_entrance": [round(ent.x, 2), round(ent.y, 2), round(ent.z, 2)],
        "interior_altar": [round(altar.x, 2), round(altar.y, 2), round(altar.z, 2)],
    }
    data = {"units": "m", "up": "Z", "anchors": A,
            "stair": {"length": round(st["length"], 2), "slope_deg": round(st["slope"], 2), "dir": [round(st["dir"].x, 4), round(st["dir"].y, 4)]},
            "temple_frame": {"front": A["temple_entrance"], "axis": [round(tm["axis"].x, 4), round(tm["axis"].y, 4)], "width": tm["width"], "length": tm["length"]},
            "routes": {k: [[round(p[0], 2), round(p[1], 2), round(p[2], 2)] for p in v["pts"][::3]] for k, v in rd.items()}}
    C.save_json("manifests/terrain_anchors.json", data)
    return A


def export_unity_heightmap(H, M):
    out = C.P("exports", "unity")
    os.makedirs(out, exist_ok=True)
    n = H.shape[0]
    res = 1025
    src = np.linspace(0, n - 1, res)
    i0 = np.floor(src).astype(int); i1 = np.minimum(i0 + 1, n - 1); f = src - i0
    Hx = H[:, i0] * (1 - f) + H[:, i1] * f
    Hr = Hx[i0, :] * (1 - f)[:, None] + Hx[i1, :] * f[:, None]
    hmin, hmax = float(Hr.min()), float(Hr.max())
    q = np.clip((Hr - hmin) / (hmax - hmin), 0, 1)
    (q * 65535).astype("<u2").tofile(os.path.join(out, "FN_Height.raw"))
    mres = 1024
    srcm = np.linspace(0, n - 1, mres)
    j0 = np.round(srcm).astype(int)
    Mm = M[j0][:, j0]
    (np.clip(Mm, 0, 1) * 255).astype(np.uint8).tofile(os.path.join(out, "FN_Mask.raw"))
    T = C.LAYOUT["terrain"]
    meta = {"heightmap": "FN_Height.raw", "format": "uint16 little endian, row-major, row 0 = Blender y=-half, col 0 = Blender x=-half",
            "resolution": res, "mask": "FN_Mask.raw (uint8, 2 channels R=trampled G=paving, same orientation)", "mask_resolution": mres,
            "half_size": T["half_size"], "min_z": hmin, "max_z": hmax}
    with open(os.path.join(out, "FN_Terrain.json"), "w") as fh:
        json.dump(meta, fh, indent=2)
    return meta


def build(save_cache=True):
    C.clear_colls(OWN)
    D = C.derived()
    H, M = compute_heights(save=save_cache)
    build_terrain_mesh(H, M)
    dress_road(D)
    dress_destroyed(D)
    dress_ascent(D)
    dress_pilgrim(D)
    build_distant(D)
    A = write_anchors(D)
    meta = export_unity_heightmap(H, M)
    C.update_task(AGENT, "built", {"height_range": [round(meta["min_z"], 1), round(meta["max_z"], 1)]})
    C.log(AGENT, f"terrain built: {H.shape}, z {meta['min_z']:.1f}..{meta['max_z']:.1f}")
    return A


def main(standalone=True):
    if standalone:
        C.reset_empty_scene()
    build()
    if standalone:
        C.save_blend_copy("assets/terrain.blend")


if __name__ == "__main__":
    main(standalone=True)
