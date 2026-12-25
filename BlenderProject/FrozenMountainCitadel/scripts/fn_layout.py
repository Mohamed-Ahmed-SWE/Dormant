"""Pure-python/numpy layout for the Frozen Mountain Citadel (v2). No bpy here, so it can be
tested outside Blender. Blender X = east, Y = north, Z = up. Map 400 x 400 m.

Level flow v3 "Black Mountain boss level" (three tiers on one jagged massif):
 Tier 1  caravan (spawn) in the valley -> the ancient paved road switchbacks up the south face (two combat pull-outs)
 Tier 2  the intermediate combat terrace (26 m) on a rock shelf, checkpoint
 Stair   seven stone flights (~300 steps) up the summit tower's face
 Tier 3  the circular boss arena (56 m) on the summit, jagged spires behind it
Shared contract: world origin at the map centre, metres, Blender Z up (Unity x, y, z = Blender x, z, y);
the map is 400 x 400 m; heights below are the design levels every agent uses.
"""
import math
import numpy as np

SEED = 4242
HALF = 200.0
CELL = 1.0
N = int(round(2 * HALF / CELL)) + 1

# ---- shared anchors (tiers)
CAMP = {"c": (0.0, -152.0), "z": 2.0, "r": 16.0}           # Tier 1: compact caravan clearing
SPAWN = (-4.0, -147.0)
OUTPOST_X = 24.0
OUTPOST = {"c": (OUTPOST_X, -15.0), "z": 80.0, "r": 13.0}     # Tier 2 terrace (26 m); z = where the road arrives
SHELF_Z = 80.0
TRAIL_W = 5.0                                                 # road width (4-6 m)
PULLOUTS = (0.30, 0.64)                                       # wider combat spaces at these fractions of the road
PULLOUT_R = 8.5
MASSIF_C = (-20.0, 95.0)                                      # centre of the natural massif
STEP_RISE, STEP_RUN = 0.20, 0.30
STAIR_W = 5.0
SUMMIT_TARGET_Z = 140.0
SUMMIT_Z = 140.0          # snapped to a whole number of steps above the terrace in stairs()
SUMMIT_R = 31.0           # summit plateau
ARENA_R = 28.0            # boss arena (56 m)
ALTAR_R = 5.0             # the low central platform
FLIGHT_STEPS = 43
LANDING_LEN = 4.5
TURN_R = 3.5
STAIR_HEADINGS = [(0.0, 1.0)] * 3 + [(-0.6, 0.8)] * 4         # three flights north, a turn landing, four flights north-west

# the road: switchbacks up the south face, hairpins at both ends of each leg (catmull-rom through these points)
ROAD_PTS = [(0.0, -137.0), (30.0, -133.0), (56.0, -127.0), (70.0, -118.0), (66.0, -107.0), (40.0, -103.0),
            (-40.0, -97.0), (-64.0, -92.0), (-72.0, -82.0), (-62.0, -72.0), (-30.0, -69.0), (40.0, -63.0),
            (64.0, -56.0), (70.0, -45.0), (58.0, -37.0), (20.0, -33.0), (-20.0, -29.0), (-36.0, -22.0),
            (-30.0, -12.0), (-12.0, -12.0), (OUTPOST_X - 14.5, -15.0)]
TRAIL_Z0 = CAMP["z"] + 0.4
ROAD_GRADE = 0.14
MAX_GRADE = 0.16


def _catmull(pts, step=1.0):
    P = [np.array(p, float) for p in pts]
    out = []
    n = len(P)
    for i in range(n - 1):
        p0 = P[i - 1] if i > 0 else 2 * P[0] - P[1]
        p1, p2 = P[i], P[i + 1]
        p3 = P[i + 2] if i + 2 < n else 2 * P[-1] - P[-2]
        seg = max(2, int(np.linalg.norm(p2 - p1) / step))
        for k in range(seg):
            t = k / seg
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(P[-1])
    return np.array(out)


_TRAIL_CACHE = None


def _astar(Hc, cell, start, goal, avoid=None):
    """A* on a coarse grid; cost penalises grade and steep side slopes."""
    import heapq
    n = Hc.shape[0]
    gy, gx = np.gradient(Hc, cell)
    side = np.hypot(gx, gy)
    def idx(p):
        return (int(round((p[1] + HALF) / cell)), int(round((p[0] + HALF) / cell)))
    s0, g0 = idx(start), idx(goal)
    moves = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1), (2, 1), (2, -1), (-2, 1), (-2, -1), (1, 2), (1, -2), (-1, 2), (-1, -2)]
    INF = 1e18
    dist = np.full((n, n), INF); dist[s0] = 0
    prev = {}
    pq = [(0.0, s0)]
    while pq:
        f, u = heapq.heappop(pq)
        if u == g0:
            break
        du = dist[u]
        for dj, di in moves:
            v = (u[0] + dj, u[1] + di)
            if not (0 <= v[0] < n and 0 <= v[1] < n):
                continue
            L = math.hypot(dj, di) * cell
            g = abs(Hc[v] - Hc[u]) / L
            if g > MAX_GRADE * 1.6:
                continue
            c = L * (1 + 30 * max(0.0, g - MAX_GRADE * 0.6) ** 2 * 10 + 0.6 * max(0.0, side[v] - 0.7))
            if avoid is not None and avoid[v]:
                c += L * 60.0
            nd = du + c
            if nd < dist[v]:
                dist[v] = nd; prev[v] = u
                h = math.hypot(v[0] - g0[0], v[1] - g0[1]) * cell
                heapq.heappush(pq, (nd + h, v))
    path = [g0]
    while path[-1] in prev:
        path.append(prev[path[-1]])
    path.reverse()
    return [(-HALF + p[1] * cell, -HALF + p[0] * cell) for p in path], path[0] == s0


def trail(Hnat=None):
    """Dense road polyline (x, y, z) every 1 m: catmull-rom through ROAD_PTS, a constant ROAD_GRADE climb from the
    camp gate to the terrace edge (the mountain is shaped and cut around it)."""
    global _TRAIL_CACHE
    if _TRAIL_CACHE is not None:
        return _TRAIL_CACHE
    P = _catmull(ROAD_PTS, 0.5)
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    s_ = np.arange(0, d[-1], 1.0)
    xy = np.c_[np.interp(s_, d, P[:, 0]), np.interp(s_, d, P[:, 1])]
    xy = np.r_[xy, P[-1:]]
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(xy, axis=0), axis=1))]
    z = TRAIL_Z0 + L * ROAD_GRADE
    _TRAIL_CACHE = (np.c_[xy, z], L)
    return _TRAIL_CACHE


def road_end_z():
    tr, L = trail()
    return float(tr[-1, 2])


def stairs():
    """Seven flights of ~40 steps from the outpost's north edge up to the summit rim, with a straight landing between
    flights and one round turn landing. Returns flights, landings and the summit centre / height."""
    global SUMMIT_Z
    ox, oy = OUTPOST["c"]
    zO = OUTPOST["z"]
    total = int(round((SUMMIT_TARGET_Z - zO) / STEP_RISE))
    SUMMIT_Z = round(zO + total * STEP_RISE, 3)
    nf = len(STAIR_HEADINGS)
    counts = [total // nf + (1 if i >= nf - total % nf else 0) for i in range(nf)]
    dirs = [np.array(d, float) / np.linalg.norm(d) for d in STAIR_HEADINGS]
    p = np.array([ox, oy + OUTPOST["r"] - 0.5]); z = zO
    flights, landings = [], []
    for i in range(nf):
        d = dirs[i]; n = counts[i]
        p1 = p + d * n * STEP_RUN; z1 = round(z + n * STEP_RISE, 3)
        flights.append({"p0": p.copy(), "p1": p1, "z0": z, "z1": z1, "n": n, "dir": d})
        if i == nf - 1:
            p, z = p1, z1
            break
        dn = dirs[i + 1]
        if abs(float(np.dot(d, dn)) - 1.0) < 1e-6:
            c = p1 + d * LANDING_LEN / 2
            landings.append({"c": c, "z": z1, "kind": "straight", "len": LANDING_LEN, "dir_in": d, "dir_out": dn})
            p = p1 + d * LANDING_LEN
        else:
            c = p1 + d * TURN_R
            rad = math.hypot(TURN_R, STAIR_W / 2 + 0.6) + 0.35
            landings.append({"c": c, "z": z1, "kind": "turn", "radius": rad, "reach": TURN_R, "dir_in": d, "dir_out": dn})
            p = c + dn * TURN_R
        z = z1
    summit_c = p + dirs[-1] * (SUMMIT_R - 1.0)
    return {"flights": flights, "landings": landings, "summit_c": summit_c, "summit_z": SUMMIT_Z}


def sites():
    st = stairs()
    return {"camp": CAMP, "outpost": OUTPOST, "stairs": st, "summit": {"c": tuple(st["summit_c"]), "z": SUMMIT_Z, "r": SUMMIT_R},
            "spawn": SPAWN, "arena_r": ARENA_R}


# --------------------------------------------------------------- noise
def _hash(ix, iy, seed):
    v = np.sin(ix * 127.1 + iy * 311.7 + seed * 74.7) * 43758.5453
    return v - np.floor(v)


def vnoise(x, y, seed):
    x0 = np.floor(x); y0 = np.floor(y)
    fx = x - x0; fy = y - y0
    ux = fx * fx * (3 - 2 * fx); uy = fy * fy * (3 - 2 * fy)
    a = _hash(x0, y0, seed); b = _hash(x0 + 1, y0, seed); c = _hash(x0, y0 + 1, seed); d = _hash(x0 + 1, y0 + 1, seed)
    return (a * (1 - ux) + b * ux) * (1 - uy) + (c * (1 - ux) + d * ux) * uy


def fbm(x, y, freq, octv, seed, gain=0.5):
    s = np.zeros_like(x); amp = 1.0; norm = 0.0; f = freq
    for o in range(octv):
        s = s + amp * vnoise(x * f, y * f, seed + o * 13)
        norm += amp; amp *= gain; f *= 2.03
    return s / norm


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def grid():
    xs = np.linspace(-HALF, HALF, N)
    return np.meshgrid(xs, xs)  # X[row=y, col=x]


# --------------------------------------------------------------- terrain
def _seg_nearest(X, Y, pts, margin):
    """Per cell: distance to polyline, z of the nearest point, signed side (+ = right of travel), param index."""
    D = np.full(X.shape, np.inf); Z = np.zeros(X.shape); SIDE = np.zeros(X.shape); END = np.zeros(X.shape, bool)
    m = len(pts) - 1
    for k in range(m):
        ax, ay, az = pts[k]; bx, by, bz = pts[k + 1]
        x0, x1 = min(ax, bx) - margin, max(ax, bx) + margin
        y0, y1 = min(ay, by) - margin, max(ay, by) + margin
        i0 = max(0, int((x0 + HALF) / CELL)); i1 = min(N, int((x1 + HALF) / CELL) + 2)
        j0 = max(0, int((y0 + HALF) / CELL)); j1 = min(N, int((y1 + HALF) / CELL) + 2)
        sl = (slice(j0, j1), slice(i0, i1))
        px, py = X[sl], Y[sl]
        vx, vy = bx - ax, by - ay
        L2 = vx * vx + vy * vy + 1e-9
        t = ((px - ax) * vx + (py - ay) * vy) / L2
        tc = np.clip(t, 0, 1)
        qx = ax + tc * vx; qy = ay + tc * vy
        d = np.hypot(px - qx, py - qy)
        z = az + tc * (bz - az)
        side = np.sign(vx * (py - ay) - vy * (px - ax))
        end = ((k == 0) & (t < 0)) | ((k == m - 1) & (t > 1))
        better = d < D[sl]
        D[sl] = np.where(better, d, D[sl]); Z[sl] = np.where(better, z, Z[sl])
        SIDE[sl] = np.where(better, side, SIDE[sl]); END[sl] = np.where(better, end, END[sl])
    return D, Z, SIDE, END


def ridged(X, Y, freq, octv, seed):
    s = np.zeros_like(X); amp = 1.0; norm = 0.0; f = freq; w = 1.0
    for o in range(octv):
        n = 1.0 - np.abs(2.0 * vnoise(X * f, Y * f, seed + o * 17) - 1.0)
        n = n * n * w
        w = np.clip(n * 1.6, 0, 1)
        s = s + amp * n; norm += amp; amp *= 0.5; f *= 2.07
    return s / norm


def natural(S):
    """The jagged massif before anything is cut into it, shaped around the road and the stair spine."""
    X, Y = grid()
    floor = 1.0 + (fbm(X, Y, 1 / 45.0, 4, SEED + 40) - 0.5) * 4.0
    # the south face the road climbs: rises northward, rounds off beyond the hairpins
    zT = OUTPOST["z"]
    Xw = X + (fbm(X, Y, 1 / 55.0, 3, SEED + 11) - 0.5) * 50.0
    Yw = Y + (fbm(X, Y, 1 / 45.0, 3, SEED + 12) - 0.5) * 14.0
    r0 = (Yw + 141.0 + (fbm(X, Y, 1 / 25.0, 2, SEED + 15) - 0.5) * 22.0) / 118.0
    ramp = np.clip(0.07 * np.log1p(np.exp(np.clip(r0 / 0.07, -50, 50))), 0, 1.15)     # soft foot, no crease
    halfw = 82.0 + (fbm(X, Y, 1 / 35.0, 3, SEED + 13) - 0.5) * 40.0
    over = np.maximum(0, np.abs(Xw) - halfw)
    face = (zT - 2.0) * ramp ** 1.08 + 1.0 - over * (0.7 + 0.5 * fbm(X, Y, 1 / 25.0, 2, SEED + 14))
    face = face - np.maximum(0, Yw + 18.0) * 0.45
    # the stair spine: a rock ridge carrying the flights from the terrace to the summit tower
    st = S["stairs"]
    sp = [(OUTPOST["c"][0], OUTPOST["c"][1], zT)] + [(f["p1"][0], f["p1"][1], f["z1"]) for f in st["flights"]]
    D, Z, _, _ = _seg_nearest(X, Y, sp, 140)
    spine = Z - np.maximum(0, D - 7.0) * 0.95
    # the massif around the summit
    sx, sy = S["summit"]["c"]
    dm = np.hypot((X - sx) * 0.9, (Y - sy) * 1.05) * (1 + 0.25 * (fbm(X, Y, 1 / 60.0, 4, SEED) - 0.5))
    body = 128.0 * np.clip(1 - dm / 175.0, 0, 1) ** 1.25
    H = np.maximum.reduce([floor, face, spine, body])
    # aretes and gullies on the flanks (ridged noise), not on the valley floor
    u = np.clip((H - 4.0) / 110.0, 0, 1)
    env = smoothstep(0.02, 0.25, u)
    rn = ridged(X, Y, 1 / 80.0, 4, SEED + 3)
    H = H + (rn - 0.45) * 26.0 * env
    # strata: ledges with short steep risers = cliff bands (they wander, so no rings)
    step = 13.0
    warp = (fbm(X, Y, 1 / 22.0, 3, SEED + 5) - 0.5) * 2.2 + (fbm(X, Y, 1 / 90.0, 2, SEED + 6) - 0.5) * 1.4
    t = H / step + warp
    fr = t - np.floor(t)
    terr = (np.floor(t) + smoothstep(0.5, 0.97, fr) * 0.85 + fr * 0.15) * step     # ledges tilt a little, risers vary
    blend = 0.22 + 0.2 * fbm(X, Y, 1 / 70.0, 2, SEED + 8)                               # strata strong in places, weak in others
    H = np.where(H > 6.0, (1 - blend) * H + blend * terr, H)
    H = np.where(H > 122.0, 122.0 + (H - 122.0) * 0.3, H)          # the natural crest stays below the arena
    edge = np.maximum(np.abs(X), np.abs(Y)) * 0.7 + np.hypot(X, Y) * 0.3
    rim = smoothstep(150, 205, edge) * (22 + 30 * ridged(X, Y, 1 / 40.0, 3, SEED + 41))
    rim *= 1.0 - 0.5 * smoothstep(-80, -140, Y)
    H = np.maximum(H, floor + rim)
    gy, gx = np.gradient(H, CELL)
    steep = smoothstep(0.5, 1.3, np.hypot(gx, gy))
    H = H + ((ridged(X, Y, 1 / 9.0, 3, SEED + 50) - 0.5) * 7.0 + (ridged(X, Y, 1 / 3.5, 2, SEED + 51) - 0.5) * 2.0) * steep
    return H


def spires(sx, sy, entry):
    """Jagged rock spires behind the arena (never on the stair side): (x, y, top, radius)."""
    out = []
    for k, (off, dist, top, rad) in enumerate(((2.4, 43.0, 168.0, 11.0), (3.0, 46.0, 176.0, 13.0), (3.6, 44.0, 163.0, 10.0),
                                               (1.75, 48.0, 156.0, 9.0), (4.25, 47.0, 158.0, 9.5))):
        a = entry + off
        out.append((sx + math.cos(a) * dist, sy + math.sin(a) * dist, top, rad))
    return out


def heights():
    """Returns H (N x N), masks dict (trail, paving, camp) and the locked mask."""
    tr, Ltr = trail()
    OUTPOST["z"] = float(round(road_end_z() + 0.05, 2))
    S = sites()
    S["trail"] = tr; S["trail_len"] = float(Ltr[-1])
    X, Y = grid()
    H = natural(S)
    tx, ty = OUTPOST["c"]
    # Tier 2: a broad rock shelf the terrace is cut into
    dT = np.hypot(X - tx, Y - ty)
    wS = smoothstep(36.0, 20.0, dT)
    H = H + wS * (OUTPOST["z"] + (fbm(X, Y, 1 / 12.0, 2, SEED + 7) - 0.5) * 2.0 - H)
    cx0, cy0 = CAMP["c"]
    dcamp = np.hypot(X - cx0, Y - cy0)
    wcamp = smoothstep(CAMP["r"] + 45, CAMP["r"] + 12, dcamp)
    H = H + wcamp * (np.minimum(H, CAMP["z"] + np.maximum(0, dcamp - CAMP["r"]) * 0.22) - H)

    def mesa(cx, cy, z, r, slope, rough=6.0, seed=0):
        dd = np.hypot(X - cx, Y - cy)
        rr = r * (1 + 0.25 * (fbm(X, Y, 1 / 16.0, 3, SEED + seed) - 0.5))
        return z - np.maximum(0, dd - rr) * slope + (ridged(X, Y, 1 / 8.0, 3, SEED + seed + 5) - 0.5) * rough * np.clip((dd - rr) / 6, 0, 1)

    locked = np.zeros(H.shape, bool)
    mTrail = np.zeros(H.shape, np.float32); mPave = np.zeros(H.shape, np.float32); mCamp = np.zeros(H.shape, np.float32)

    def disc(cx, cy, r, z, drop=1.3, cut=1.6, band=14.0, mask=None, mval=1.0):
        dd = np.hypot(X - cx, Y - cy)
        surf = dd <= r
        H[surf] = z; locked[surf] = True
        ring = (~locked) & (dd > r) & (dd < r + band)
        e = dd[ring] - r
        h = H[ring]
        h = np.where(h > z, np.minimum(h, z + 0.5 + e * cut), np.maximum(h, z - 0.3 - e * drop))
        H[ring] = h
        if mask is not None:
            mask[:] = np.maximum(mask, np.where(dd <= r + 1.5, np.clip(1 - (dd - r) / 1.5, 0, 1) * mval, 0))

    def corridor(pts, width, cut=1.5, drop=1.3, band=14.0, mask=None, mval=1.0, rough=0.0):
        D, Z, SIDE, END = _seg_nearest(X, Y, pts, width / 2 + band)
        half = width / 2
        surf = D <= half + 0.5
        zz = Z + (fbm(X, Y, 0.3, 2, SEED + 60) - 0.5) * 2 * rough
        H[surf] = zz[surf]; locked[surf] = True
        ring = (~locked) & (D > half + 0.5) & (D < half + band) & (~END)
        e = D[ring] - half - 0.5
        h = H[ring]; z = Z[ring]
        H[ring] = np.where(h > z, np.minimum(h, z + 0.6 + e * cut), np.maximum(h, z - 0.4 - e * drop))
        if mask is not None:
            mask[:] = np.maximum(mask, np.where(D <= half + 1.2, np.clip(1 - (D - half) / 1.2, 0, 1) * mval, 0))
        return D

    sx, sy = S["summit"]["c"]
    last = S["stairs"]["flights"][-1]
    entry = math.atan2(-last["dir"][1], -last["dir"][0])
    S["spires"] = spires(sx, sy, entry)
    # Tier 3: the summit tower, then the spires behind the arena
    H = np.maximum(H, mesa(sx, sy, SUMMIT_Z, SUMMIT_R + 2.0, 2.5, 10, 10))
    for (px, py, top, rad) in S["spires"]:
        dd = np.hypot(X - px, Y - py) * (1 + 0.35 * (fbm(X, Y, 1 / 7.0, 2, SEED + int(px)) - 0.5))
        base_top = min(top - 22.0, SUMMIT_Z + 6.0)
        spire = base_top - (dd / (rad * 1.3)) ** 1.1 * (base_top - 95.0) + (ridged(X, Y, 1 / 5.0, 2, SEED + 77) - 0.5) * 7.0
        H = np.maximum(H, np.where(dd < rad * 2.6, spire, -1e9))
    # pull-outs: wider flat combat spaces on the road
    pull = []
    for fpos in PULLOUTS:
        k = int(len(tr) * fpos)
        pull.append((float(tr[k, 0]), float(tr[k, 1]), float(tr[k, 2])))
    S["pullouts"] = pull
    ox, oy = OUTPOST["c"]
    cx, cy = CAMP["c"]
    disc(cx, cy, CAMP["r"], CAMP["z"], drop=0.6, cut=0.7, band=25, mask=mCamp, mval=1.0)
    for (px, py, pz) in pull:
        disc(px, py, PULLOUT_R, pz, drop=1.2, cut=1.5, band=12, mask=mTrail, mval=0.75)
    corridor(tr, TRAIL_W, cut=1.9, drop=1.25, mask=mTrail, rough=0.1)
    disc(ox, oy, OUTPOST["r"] + 2.0, OUTPOST["z"], drop=2.2, cut=2.2)
    disc(sx, sy, SUMMIT_R, SUMMIT_Z, drop=2.6, cut=2.6, mask=mPave, mval=0.0)
    # stairs sit proud on the slope (see v2.1): beds, fill underneath, ground beside them kept below the walls
    st = S["stairs"]
    beds = []
    for f in st["flights"]:
        beds.append(("seg", [(f["p0"][0], f["p0"][1], f["z0"] - 0.4), (f["p1"][0], f["p1"][1], f["z1"] - 0.4)], STAIR_W / 2 + 0.9))
    for L in st["landings"]:
        if L["kind"] == "straight":
            c, d = L["c"], L["dir_in"]
            beds.append(("seg", [(c[0] - d[0] * L["len"] / 2, c[1] - d[1] * L["len"] / 2, L["z"] - 0.4),
                                 (c[0] + d[0] * L["len"] / 2, c[1] + d[1] * L["len"] / 2, L["z"] - 0.4)], STAIR_W / 2 + 0.9))
        else:
            beds.append(("disc", (L["c"][0], L["c"][1], L["z"] - 0.4), L["radius"] + 0.3))
    fields = []
    for kind, geo, half in beds:
        if kind == "seg":
            D, Z, _, END = _seg_nearest(X, Y, geo, half + 28)
            surf = (D <= half) & ~END
        else:
            D = np.hypot(X - geo[0], Y - geo[1]); Z = np.full(X.shape, geo[2])
            surf = D <= half
        fields.append((np.maximum(D - half, 0), Z, surf))
    bed = np.full(H.shape, np.inf)
    for e, Z, surf in fields:
        bed[surf] = np.minimum(bed[surf], Z[surf])
    has = np.isfinite(bed)
    H[has] = bed[has]; locked |= has
    for e, Z, surf in fields:                         # fill: the slope never drops away steeply beside a stair
        ring = (~locked) & (e < 10)
        H[ring] = np.maximum(H[ring], Z[ring] - 0.2 - e[ring] * 1.4)
    for e, Z, surf in fields:                         # cut: rock walls beside the stair, never above its walls
        ring = (~locked) & (e < 28)
        H[ring] = np.minimum(H[ring], Z[ring] + 0.15 + np.maximum(0, e[ring] - 1.5) * 1.6)
    return H, {"trail": mTrail, "paving": mPave, "camp": mCamp}, locked, S
