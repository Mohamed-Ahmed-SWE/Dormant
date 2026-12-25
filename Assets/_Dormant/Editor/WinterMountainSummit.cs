using System.Collections.Generic;
using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Winter Mountain > Build Summit Arena.
    /// After the concept art (ss-arena1): one lonely snowy mountain, a single road spiralling up from a small caravan camp at its foot,
    /// a fire-lit circular fighting ground (the proving ring) where the road ends under the summit cliffs, a wide stair up the cliff,
    /// and the ancient circular boss arena on the flat summit.
    /// Layout (metres, +Z = north): mountain centred on (0,140), its foot ~200 m out; summit plateau radius 58 at 118 m with sheer
    /// cliffs; proving ring centred on (6,64) at 86 m, radius 18; the stair climbs north-west from it (about 31°) to the arena; camp at (0,-112).
    /// Reuses the Frozen Mountain's arena and building blocks (WinterMountainFrozen.cs).
    /// </summary>
    public static partial class WinterMountainBuilder
    {
        static readonly Vector2 SummitP = new Vector2(0f, 140f);
        const float SummitTopY = 118f, ConeTopY = 92f;
        static readonly Vector2 RingC = new Vector2(6f, 64f);
        const float RingR = 18f, RingY = 86f;
        static readonly Vector2 SummitCamp = new Vector2(0f, -112f);

        [MenuItem("Dormant/Winter Mountain/Build Summit Arena")]
        public static void BuildSummitArena()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; Debug.LogWarning("[Dormant] Stopped Play mode. Build again."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            _frozen = true;
            _summitMap = true;
            ArenaC = SummitP;
            ArenaY = SummitTopY;
            _arenaStairA = new Vector3(-6f, RingY, 76f);
            _arenaStairB = new Vector3(-44f, SummitTopY, 114f);
            _arenaEntranceDeg = Mathf.Atan2(_arenaStairB.z - SummitP.y, _arenaStairB.x - SummitP.x) * Mathf.Rad2Deg;
            _rnd = new System.Random(41);
            Taken.Clear();
            Roads.Clear();
            Craters.Clear();
            Streams.Clear();
            EnsureFolders();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                EditorUtility.DisplayProgressBar("Summit Arena", "Road", 0.05f);
                SummitRoad();
                _spawnXZ = SummitCamp + new Vector2(2f, 12f);
                _areaName = "The Mountain";
                _areaSubtitle = "Something waits at the top";

                EditorUtility.DisplayProgressBar("Summit Arena", "Heights", 0.15f);
                ComputeHeights();

                EditorUtility.DisplayProgressBar("Summit Arena", "Terrain", 0.3f);
                var snow = Layer("Snow", PHTex(TexSet("snow_02", "diff")), PHTex(TexSet("snow_02", "nor_gl"), normal: true), 6f, 0.3f, new Color(0.96f, 0.98f, 1.04f));
                var rock = Layer("Rock", PHTex(TexSet("rock_face_03", "diff")), PHTex(TexSet("rock_face_03", "nor_gl"), normal: true), 12f, 0.15f, new Color(0.42f, 0.45f, 0.54f));
                var road = Layer("Trampled", PHTex(TexSet("rocky_trail", "diff")), PHTex(TexSet("rocky_trail", "nor_gl"), normal: true), 5f, 0.1f, new Color(0.58f, 0.6f, 0.7f));
                var shadow = Layer("ShadowRock", PHTex(TexSet("dark_rock", "diff")), PHTex(TexSet("dark_rock", "nor_gl"), normal: true), 10f, 0.4f, new Color(0.2f, 0.17f, 0.27f));
                var mud = Layer("BattleMud", PHTex(TexSet("rocky_trail", "diff")), PHTex(TexSet("rocky_trail", "nor_gl"), normal: true), 4f, 0.25f, new Color(0.42f, 0.38f, 0.38f));
                BuildTerrain(new[] { snow, rock, road, shadow, mud });

                _stone = TexSetSurface("FrozenStone", "stone_block_wall", new Color(0.74f, 0.76f, 0.84f), true, 3f, 0.55f);
                _stoneDark = TexSetSurface("FrozenStoneDark", "stone_block_wall", new Color(0.5f, 0.52f, 0.6f), true, 3f, 0.4f);
                _ice = Mat("Ice", new Color(0.62f, 0.74f, 0.88f), null, 1f, 0.93f, null);
                _groove = Mat("ArenaGroove", new Color(0.08f, 0.09f, 0.12f), null, 1f, 0.3f, null);

                var level = new GameObject("Level_SummitArena").transform;
                EditorUtility.DisplayProgressBar("Summit Arena", "Camp", 0.45f);
                BuildCamp(level, "CaravanCamp", SummitCamp, 3, 3, true, "SummitCamp", "The Caravan Camp");
                EditorUtility.DisplayProgressBar("Summit Arena", "Road", 0.52f);
                SummitRoadDressing(level);
                EditorUtility.DisplayProgressBar("Summit Arena", "Proving ring", 0.6f);
                BuildProvingRing(level);
                EditorUtility.DisplayProgressBar("Summit Arena", "Arena", 0.68f);
                BuildArena(level);
                ArenaFires(level);
                EditorUtility.DisplayProgressBar("Summit Arena", "Pines, rocks, fog", 0.8f);
                SummitPinesAndRocks(level);
                SummitFog(level);
                Zone(level, "The Caravan Camp", "Fires against the cold", SummitCamp.x, SummitCamp.y, 20f);
                Zone(level, "The Mountain Road", "The only way up", 0f, -60f, 10f);
                Zone(level, "The Proving Ring", "Many stopped here", RingC.x, RingC.y, 14f);
                Zone(level, "The Summit", "Something waits here", _arenaStairB.x, _arenaStairB.z, 9f);

                EditorUtility.DisplayProgressBar("Summit Arena", "Lighting, player, systems", 0.9f);
                SetupLighting();
                BuildPlayerAndSystems();
                AddAudioDirector("Music_Ethereal.ogg");
                AddVolume();
                new GameObject("AmbientDirector").AddComponent<AmbientDirector>();
                new GameObject("SnowFall").AddComponent<SnowFall>();
                foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    c.clearFlags = CameraClearFlags.Skybox;

                EditorSceneManager.SaveScene(scene, ScenePath);
                RegisterInBuildSettings();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                _frozen = false;
                _summitMap = false;
                _spawnXZ = null;
                _areaName = "The Winter Mountain";
                _areaSubtitle = "A caravan beneath the peak";
            }
            Debug.Log("[Dormant] Summit Arena built: " + ScenePath + ". Spawn at the caravan camp; the road spirals up to the proving ring and the stair to the arena.");
        }

        // ---------------------------------------------------------------------
        // Land: one broad snowy cone, a flat summit with sheer cliffs
        // ---------------------------------------------------------------------

        /// <summary>Distance from the mountain's centre at which the cone stands at height h (the road follows it).</summary>
        static float ConeRadiusAt(float h) => 60f + 140f * (1f - Mathf.Pow(Mathf.Clamp01(h / ConeTopY), 2f / 3f));

        static float SummitNatural(float x, float z)
        {
            float d = Vector2.Distance(new Vector2(x, z), SummitP);
            float cone = ConeTopY * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Max(0f, d - 60f) / 140f), 1.5f);
            float slopeBand = Smooth(205f, 120f, d) * Smooth(52f, 70f, d);                    // rock and ridges on the mountain's sides
            float rough = ((Ridged(x, z, 0.03f, 5f) - 0.35f) * 5f + Noise(x, z, 0.07f, 17f) * 1.6f) * slopeBand
                        + Noise(x, z, 0.018f, 31f) * 3f;
            // the low land round the mountain: rolling snow and low rocky hills towards the edges
            float hills = Smooth(190f, 240f, d) * (6f + 14f * Ridged(x, z, 0.016f, 3f));
            float h = cone + rough + hills;

            // the summit: cut flat, ringed by sheer cliffs
            if (d < 72f)
            {
                float w = Smooth(56f, 66f, d + Noise(x, z, 0.1f, 71f) * 4f);
                h = Mathf.Lerp(SummitTopY, h, w);
            }
            float ax = Mathf.Abs(x);
            float edge = Mathf.Max(Smooth(205f, 238f, ax), Mathf.Max(Smooth(-160f, -196f, z), Smooth(300f, 318f, z)));
            return h + edge * (40f + Noise(x, z, 0.03f, 91f) * 24f);
        }

        static void SummitShapeEarly()
        {
            FlattenCircle(SummitCamp, 18f, 8f, SummitNatural(SummitCamp.x, SummitCamp.y));
            FlattenCircle(RingC, RingR + 1f, 8f, RingY);                                       // the proving ring, cut into the slope and built out over it
        }

        static void SummitShapeLate()
        {
            FlattenCircle(SummitP, 54f, 3f, SummitTopY);
            var a = new Vector2(_arenaStairA.x, _arenaStairA.z);
            var b = new Vector2(_arenaStairB.x, _arenaStairB.z);
            Ramp(a, (b - a).normalized, Vector2.Distance(a, b) + 2f, 8.5f, 3f, RingY, SummitTopY);
            FlattenCircle(RingC, RingR - 1f, 2f, RingY);
        }

        // ---------------------------------------------------------------------
        // The road: straight out of the camp, one turn round the mountain at an even grade, into the proving ring
        // ---------------------------------------------------------------------

        static void SummitRoad()
        {
            const float startDeg = -90f, endDeg = 258f, h0 = 1.5f, h1 = RingY;
            float Simulate(float g, List<Vector3> pts)
            {
                float h = h0, travelled = 0f, nextPt = 0f;
                const float step = 0.2f;
                for (float a = startDeg; a <= endDeg; a += step)
                {
                    float r = ConeRadiusAt(h) + 5f;
                    float ds = r * step * Mathf.Deg2Rad;
                    if (pts != null && travelled >= nextPt)
                    {
                        float rad = a * Mathf.Deg2Rad;
                        pts.Add(new Vector3(SummitP.x + Mathf.Cos(rad) * r, h + 0.4f, SummitP.y + Mathf.Sin(rad) * r));
                        nextPt += 2f;
                    }
                    travelled += ds;
                    h += g * ds;
                }
                return h;
            }
            float lo = 0.01f, hi = 0.4f;
            for (int i = 0; i < 40; i++)
            {
                float g = (lo + hi) * 0.5f;
                if (Simulate(g, null) > h1) hi = g; else lo = g;
            }
            var spiral = new List<Vector3>();
            Simulate((lo + hi) * 0.5f, spiral);

            var road = new Road { Half = RoadHalf };
            for (float z = SummitCamp.y + 14f; z < spiral[0].z - 3f; z += 3f)
                road.Pts.Add(new Vector3(0f, Natural(0f, z) + 0.3f, z));
            road.Pts.AddRange(spiral);
            // and on into the middle of the proving ring
            var last = spiral[spiral.Count - 1];
            var ring = new Vector3(RingC.x, RingY + 0.4f, RingC.y);
            int n = Mathf.CeilToInt(Vector3.Distance(last, ring) / 2f);
            for (int i = 1; i <= n; i++) road.Pts.Add(Vector3.Lerp(last, ring, i / (float)n));
            Roads.Add(road);
            _roadEnd = ring;
            _caveMouth = new Vector3(0f, -999f, -999f);
            _caveIn = Vector2.up;
            _stairFoot = new Vector2(9999f, 9999f);
            Debug.Log($"[Dormant] summit road: {road.Pts.Count} points, grade {(lo + hi) * 50f:0.0}%");
            foreach (var p in road.Pts) Claim(p.x, p.z, RoadHalf + 1.5f);
        }

        /// <summary>Dark stone embankments and timber retaining walls where the road is built out over the slope, lanterns along the way.</summary>
        static void SummitRoadDressing(Transform parent)
        {
            var root = new GameObject("RoadDressing").transform;
            root.SetParent(parent);
            var wood = WoodMat;
            var pts = Roads[0].Pts;
            float travelled = 0f, nextWall = 0f, nextLamp = 40f;
            for (int i = 1; i < pts.Count - 1; i++)
            {
                var a = pts[i - 1];
                var b = pts[i];
                travelled += Vector3.Distance(a, b);
                var dir = new Vector2(b.x - a.x, b.z - a.z).normalized;
                var outward = (new Vector2(b.x, b.z) - SummitP).normalized;
                if (Vector2.Distance(new Vector2(b.x, b.z), RingC) < RingR + 4f) continue;
                if (travelled >= nextWall)
                {
                    nextWall = travelled + 4f;
                    var edge = new Vector2(b.x, b.z) + outward * (RoadHalf + 0.6f);
                    float drop = b.y - Natural(edge.x + outward.x * 3f, edge.y + outward.y * 3f);
                    if (drop > 2f)
                    {
                        // a stone embankment holding the road up, with a timber kerb on top
                        float hgt = Mathf.Min(drop + 1.5f, 9f);
                        Block(root, "Embankment", new Vector3(edge.x, b.y - hgt * 0.5f + 0.5f, edge.y), new Vector3(1.6f, hgt, 4.4f),
                            Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y)) * Quaternion.Euler(0f, 0f, R(-2f, 2f)), _stoneDark);
                        Block(root, "Kerb", new Vector3(edge.x, b.y + 0.75f, edge.y), new Vector3(0.35f, 0.35f, 4.3f),
                            Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y)), wood, false);
                    }
                    else if (R(0f, 1f) < 0.35f)
                        SpikeFence(root, edge - dir * 1.8f, edge + dir * 1.8f, b.y - 0.3f, 0.25f);
                }
                if (travelled >= nextLamp)
                {
                    nextLamp = travelled + R(45f, 60f);
                    var edge = new Vector2(b.x, b.z) - outward * (RoadHalf + 1f);
                    LanternPost(root, OnGround(edge.x, edge.y));
                }
            }
        }

        static void LanternPost(Transform parent, Vector3 basePos)
        {
            var wood = WoodMat;
            Block(parent, "LanternPost", basePos + Vector3.up * 1.6f, new Vector3(0.22f, 3.6f, 0.22f), Quaternion.Euler(R(-3f, 3f), R(0f, 360f), R(-3f, 3f)), wood);
            Block(parent, "LanternArm", basePos + Vector3.up * 3.3f + Vector3.right * 0.4f, new Vector3(0.9f, 0.12f, 0.12f), Quaternion.identity, wood, false);
            Lantern(parent, basePos + Vector3.up * 2.55f + Vector3.right * 0.75f);
        }

        /// <summary>A fence of sharpened stakes leaning outwards, two rails, a few stakes broken.</summary>
        static void SpikeFence(Transform parent, Vector2 a, Vector2 b, float baseY, float broken)
        {
            var wood = WoodMat;
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            var dir = d / len;
            var outN = new Vector3(-dir.y, 0f, dir.x);
            var rot = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.55f));
            for (int i = 0; i <= n; i++)
            {
                var p = a + d * (i / (float)n);
                float y = float.IsNaN(baseY) ? Height(p.x, p.y) : baseY;
                bool snapped = R(0f, 1f) < broken;
                float h = snapped ? R(0.5f, 1f) : R(1.6f, 2.1f);
                var lean = Quaternion.AngleAxis(R(12f, 22f), Vector3.Cross(outN, Vector3.up)) ;
                var stake = Block(parent, "Stake", new Vector3(p.x, y + h * 0.5f - 0.2f, p.y), new Vector3(0.16f, h, 0.16f), lean * rot, wood, false);
                if (!snapped)
                    MeshObj("StakeTip", parent, ConeMesh(), new Vector3(p.x, y - 0.2f, p.y) + lean * Vector3.up * h, lean * rot, new Vector3(0.17f, 0.35f, 0.17f), wood);
            }
            var mid = (a + b) * 0.5f;
            float my = float.IsNaN(baseY) ? Height(mid.x, mid.y) : baseY;
            Block(parent, "FenceRail", new Vector3(mid.x, my + 0.5f, mid.y), new Vector3(0.12f, 0.12f, len), rot, wood, false);
            Block(parent, "FenceRail", new Vector3(mid.x, my + 1.1f, mid.y), new Vector3(0.12f, 0.12f, len), rot * Quaternion.Euler(R(-3f, 3f), 0f, 0f), wood);
        }

        // ---------------------------------------------------------------------
        // The proving ring: a round flagged fighting ground where the road ends under the cliffs
        // ---------------------------------------------------------------------

        static void BuildProvingRing(Transform parent)
        {
            var root = new GameObject("ProvingRing").transform;
            root.SetParent(parent);
            var c3 = new Vector3(RingC.x, RingY, RingC.y);
            var flags = TexSetSurface("RingFlagstones", "stone_block_wall", new Color(0.6f, 0.62f, 0.7f), true, 1.4f, 0.6f);
            MeshObj("RingFloor", root, AnnulusMesh("ProvingRingFloor", 0f, RingR, 96), c3 + Vector3.up * 0.04f, Quaternion.identity, Vector3.one, flags);
            MeshObj("RingInner", root, AnnulusMesh("ProvingRingInner", 7.6f, 8.4f, 96), c3 + Vector3.up * 0.07f, Quaternion.identity, Vector3.one, _stoneDark);
            MeshObj("RingCurb", root, AnnulusMesh("ProvingRingCurb", RingR - 0.9f, RingR + 0.2f, 96), c3 + Vector3.up * 0.09f, Quaternion.identity, Vector3.one, _stoneDark);
            Claim(RingC.x, RingC.y, RingR + 3f);

            // where to leave gaps: the road coming in, and the stair going up
            var roadIn = Roads[0].Pts[Roads[0].Pts.Count - 12];
            float roadDeg = Mathf.Atan2(roadIn.z - RingC.y, roadIn.x - RingC.x) * Mathf.Rad2Deg;
            float stairDeg = Mathf.Atan2(_arenaStairA.z - RingC.y, _arenaStairA.x - RingC.x) * Mathf.Rad2Deg;
            bool Gap(float deg) => Mathf.Abs(Mathf.DeltaAngle(deg, roadDeg)) < 16f || Mathf.Abs(Mathf.DeltaAngle(deg, stairDeg)) < 24f;

            const int segs = 36;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * 360f / segs, a1 = (i + 1) * 360f / segs, am = (a0 + a1) * 0.5f;
                if (Gap(am)) continue;
                Vector2 P(float deg, float r) => RingC + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r;
                var pm = P(am, RingR + 0.6f);
                var outD = (pm - RingC).normalized;
                float ground = Natural(pm.x + outD.x * 3f, pm.y + outD.y * 3f);
                var tangent = new Vector3(-outD.y, 0f, outD.x);
                var rot = Quaternion.LookRotation(tangent);
                float segLen = 2f * Mathf.PI * (RingR + 0.6f) / segs + 0.1f;
                if (ground < RingY - 1.5f)
                {
                    // built out over the slope: a heavy retaining wall down to the ground, timber facing on the worst of it
                    float hgt = RingY - ground + 2f;
                    Block(root, "RetainingWall", new Vector3(pm.x, RingY - hgt * 0.5f + 0.9f, pm.y), new Vector3(1.8f, hgt, segLen), rot, _stoneDark);
                    if (i % 3 == 0)
                    {
                        var face = pm + outD * 1.1f;
                        for (int k = 0; k < 3; k++)
                            Block(root, "TimberFacing", new Vector3(face.x, RingY - 0.6f - k * 1.4f, face.y), new Vector3(0.3f, 0.3f, segLen * 0.95f), rot, WoodMat, false);
                    }
                }
                // a low stone barrier, broken in places, or a stake fence
                if (i % 4 == 1) SpikeFence(root, P(a0, RingR + 0.8f), P(a1, RingR + 0.8f), RingY, 0.3f);
                else if (R(0f, 1f) > 0.18f)
                    Block(root, "Barrier", new Vector3(pm.x, RingY + R(0.35f, 0.6f), pm.y), new Vector3(1.1f, R(0.7f, 1.2f), segLen * 0.96f), rot * Quaternion.Euler(0f, 0f, R(-3f, 3f)), _stone);
                else
                    Block(root, "FallenBarrier", OnGround(pm.x + outD.x * 2.5f, pm.y + outD.y * 2.5f, 0.3f), new Vector3(1f, 0.8f, segLen * 0.8f), rot * Quaternion.Euler(R(-15f, 15f), R(-30f, 30f), R(-10f, 10f)), _stone);
            }

            // braziers round the edge, lantern posts at the two openings, snow-capped boulders behind the barrier
            for (int i = 0; i < 7; i++)
            {
                float a = i * 360f / 7f + 10f;
                if (Gap(a)) continue;
                var p = RingC + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * (RingR - 2f);
                Brazier(root, new Vector3(p.x, RingY, p.y));
            }
            foreach (float a in new[] { roadDeg, stairDeg })
                foreach (float s in new[] { -1f, 1f })
                {
                    float deg = a + s * (a == roadDeg ? 19f : 27f);
                    var p = RingC + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * (RingR - 0.6f);
                    LanternPost(root, new Vector3(p.x, RingY, p.y));
                }
            for (int i = 0; i < 9; i++)
            {
                float a = R(0f, 360f);
                if (Gap(a)) continue;
                var p = RingC + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * (RingR + R(3f, 6f));
                PlaceRock(root, p.x, p.y, R(1.5f, 3.2f), RockMat);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = R(0f, 360f);
                var p = RingC + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * R(4f, RingR - 4f);
                Block(root, "CrackedFlag", new Vector3(p.x, RingY + 0.1f, p.y), new Vector3(R(1f, 2f), 0.2f, R(1f, 2f)), Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-4f, 4f)), _stoneDark, false);
            }
        }

        /// <summary>Braziers round the arena's rim and at its gate.</summary>
        static void ArenaFires(Transform parent)
        {
            var root = new GameObject("ArenaFires").transform;
            root.SetParent(parent);
            for (int i = 0; i < 10; i++)
            {
                float a = _arenaEntranceDeg + 18f + i * 32f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, _arenaEntranceDeg)) < 14f) continue;
                var p = ArenaC + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * (ArenaR + 0.5f);
                Brazier(root, new Vector3(p.x, ArenaY + 0.3f, p.y));
            }
        }

        // ---------------------------------------------------------------------
        // Pines, rocks, fog
        // ---------------------------------------------------------------------

        static void SummitPinesAndRocks(Transform parent)
        {
            var root = new GameObject("PinesAndRocks").transform;
            root.SetParent(parent);
            var meshes = new Mesh[8];
            for (int i = 0; i < meshes.Length; i++) meshes[i] = PineMesh(i);
            var mats = new[] { PineBarkMat, PineNeedleMat };
            // sparse dark pines on the lower slopes and in the low land, none high up
            for (int tries = 0, placed = 0; tries < 4000 && placed < 90; tries++)
            {
                float x = R(-200f, 200f), z = R(-170f, 300f);
                float d = Vector2.Distance(new Vector2(x, z), SummitP);
                if (d < 125f || RoadDistance(x, z) < 3.5f || !Free(x, z, 3f) || Slope(x, z) > 30f) continue;
                placed++;
                Claim(x, z, 3f);
                var go = new GameObject("Pine", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root);
                float s = R(0.55f, 1.2f);
                go.transform.SetPositionAndRotation(OnGround(x, z, -0.3f), Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-4f, 4f)));
                go.transform.localScale = new Vector3(s * R(0.85f, 1.15f), s, s * R(0.85f, 1.15f));
                go.GetComponent<MeshFilter>().sharedMesh = meshes[(int)R(0f, 7.99f)];
                go.GetComponent<MeshRenderer>().sharedMaterials = mats;
                var cap = go.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 2f, 0f);
                cap.height = 4f;
                cap.radius = 0.35f;
            }
            // rocks on the slopes, big boulders at the cliff foot
            for (int tries = 0, placed = 0; tries < 3000 && placed < 70; tries++)
            {
                float x = R(-200f, 200f), z = R(-160f, 300f);
                float d = Vector2.Distance(new Vector2(x, z), SummitP);
                if (d < 66f || RoadDistance(x, z) < 2.5f || !Free(x, z, 3f)) continue;
                placed++;
                Claim(x, z, 3f);
                PlaceRock(root, x, z, d < 100f ? R(3f, 6f) : R(1f, 3.5f), RockMat);
            }
        }

        static void SummitFog(Transform parent)
        {
            void Mist(string name, Vector3 pos, Vector3 size, Color colour, int count, Vector2 sizes)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.position = pos;
                var sm = go.AddComponent<ShadowMist>();
                var so = new SerializedObject(sm);
                so.FindProperty("boxSize").vector3Value = size;
                so.FindProperty("colour").colorValue = colour;
                so.FindProperty("count").intValue = count;
                so.FindProperty("size").vector2Value = sizes;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            // fog pooling under the summit cliffs, so the arena seems to float; thin fog on the low slopes
            Mist("FogUnderSummit", new Vector3(SummitP.x, 98f, SummitP.y), new Vector3(240f, 16f, 240f), new Color(0.62f, 0.68f, 0.8f, 0.26f), 90, new Vector2(26f, 50f));
            Mist("FogLowSlopes", new Vector3(0f, 12f, 60f), new Vector3(460f, 14f, 460f), new Color(0.55f, 0.6f, 0.74f, 0.14f), 70, new Vector2(24f, 44f));
        }
    }
}
