using System.Collections.Generic;
using System.IO;
using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Winter Mountain > Build Frozen Mountain.
    /// The Frozen Mountain: one great snowy mountain rising from the south of the map to a summit in the north.
    /// Lower mountain (start): open snow, sparse pines, abandoned huts and small stone ruins, frozen streams with wooden bridges.
    /// Frozen ruins (middle): two terraces of a ruined settlement, courtyards, a fountain, a great hall, statues, a watchtower and a stone bridge.
    /// The ascent: a narrow switchback path up a cliff band through an ancient gate, past frozen falls.
    /// The summit: a circular boss arena of dark stone on a plateau ringed by cliffs.
    /// Layout (metres, +Z = north): spawn (0,-178); terraces at z 8..46 (34 m) and 68..104 (50 m); cliff band z 106..154;
    /// summit plateau centred on (0,225), radius 62, at 122 m.
    /// Shares the terrain, prop and lighting helpers of the old caravan map (WinterMountainBuilder.cs).
    /// </summary>
    public static partial class WinterMountainBuilder
    {
        static bool _frozen;
        static Vector2 ArenaC = new Vector2(0f, 225f);
        static float ArenaY = 122f;
        const float ArenaPlateauR = 62f, ArenaR = 48f;
        static float _arenaEntranceDeg = -90f;                 // where the stair comes in (maths angle round the arena centre)
        static Vector3 _arenaStairA = new Vector3(0f, 111f, 152f), _arenaStairB = new Vector3(0f, 122f, 170f);
        static bool _summitMap;                                // the simple mountain with the arena on top (WinterMountainSummit.cs)
        const float TerraceA = 34f, TerraceB = 50f;
        static readonly List<List<Vector2>> Streams = new List<List<Vector2>>();
        static Material _stone, _stoneDark, _ice, _groove;

        [MenuItem("Dormant/Winter Mountain/Build Frozen Mountain")]
        public static void BuildFrozen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; Debug.LogWarning("[Dormant] Stopped Play mode. Build again."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            _frozen = true;
            _summitMap = false;
            ArenaC = new Vector2(0f, 225f);
            ArenaY = 122f;
            _arenaEntranceDeg = -90f;
            _arenaStairA = new Vector3(0f, 111f, 152f);
            _arenaStairB = new Vector3(0f, 122f, 170f);
            _rnd = new System.Random(23);
            Taken.Clear();
            Roads.Clear();
            Craters.Clear();
            EnsureFolders();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                EditorUtility.DisplayProgressBar("Frozen Mountain", "Routes", 0.05f);
                FrozenRoutes();
                _spawnXZ = new Vector2(0f, -176f);
                _areaName = "The Frozen Mountain";
                _areaSubtitle = "Something waits at the summit";

                EditorUtility.DisplayProgressBar("Frozen Mountain", "Heights", 0.15f);
                ComputeHeights();

                EditorUtility.DisplayProgressBar("Frozen Mountain", "Terrain", 0.3f);
                var snow = Layer("Snow", PHTex(TexSet("snow_02", "diff")), PHTex(TexSet("snow_02", "nor_gl"), normal: true), 6f, 0.3f, new Color(0.96f, 0.98f, 1.04f));
                var rock = Layer("Rock", PHTex(TexSet("rock_face_03", "diff")), PHTex(TexSet("rock_face_03", "nor_gl"), normal: true), 12f, 0.15f, new Color(0.5f, 0.55f, 0.68f));
                var road = Layer("Trampled", PHTex(TexSet("rocky_trail", "diff")), PHTex(TexSet("rocky_trail", "nor_gl"), normal: true), 5f, 0.1f, new Color(0.58f, 0.6f, 0.7f));
                var shadow = Layer("ShadowRock", PHTex(TexSet("dark_rock", "diff")), PHTex(TexSet("dark_rock", "nor_gl"), normal: true), 10f, 0.4f, new Color(0.2f, 0.17f, 0.27f));
                var mud = Layer("BattleMud", PHTex(TexSet("rocky_trail", "diff")), PHTex(TexSet("rocky_trail", "nor_gl"), normal: true), 4f, 0.25f, new Color(0.42f, 0.38f, 0.38f));
                BuildTerrain(new[] { snow, rock, road, shadow, mud });

                _stone = TexSetSurface("FrozenStone", "stone_block_wall", new Color(0.74f, 0.76f, 0.84f), true, 3f, 0.55f);
                _stoneDark = TexSetSurface("FrozenStoneDark", "stone_block_wall", new Color(0.5f, 0.52f, 0.6f), true, 3f, 0.4f);
                _ice = Mat("Ice", new Color(0.62f, 0.74f, 0.88f), null, 1f, 0.93f, null);
                _groove = Mat("ArenaGroove", new Color(0.08f, 0.09f, 0.12f), null, 1f, 0.3f, null);

                var level = new GameObject("Level_FrozenMountain").transform;
                EditorUtility.DisplayProgressBar("Frozen Mountain", "Lower mountain", 0.45f);
                BuildLowerMountain(level);
                EditorUtility.DisplayProgressBar("Frozen Mountain", "Frozen ruins", 0.55f);
                BuildFrozenRuins(level);
                EditorUtility.DisplayProgressBar("Frozen Mountain", "Ascent", 0.65f);
                BuildAscent(level);
                EditorUtility.DisplayProgressBar("Frozen Mountain", "Summit arena", 0.72f);
                BuildArena(level);
                EditorUtility.DisplayProgressBar("Frozen Mountain", "Pines, rocks", 0.8f);
                FrozenPinesAndRocks(level);
                FrozenFog(level);
                Zone(level, "The Foot of the Mountain", "Abandoned, all of it", 0f, -165f, 20f);
                Zone(level, "The Frozen Ruins", "Older than anyone's memory", 0f, 20f, 18f);
                Zone(level, "The Ascent", "Only one way up", -40f, 104f, 8f);
                Zone(level, "The Summit", "Something waits here", 0f, 172f, 10f);

                EditorUtility.DisplayProgressBar("Frozen Mountain", "Lighting, player, systems", 0.9f);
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
                _spawnXZ = null;
                _areaName = "The Winter Mountain";
                _areaSubtitle = "A caravan beneath the peak";
            }
            Debug.Log("[Dormant] Frozen Mountain built: " + ScenePath + ". Spawn at the foot; the road climbs through the frozen ruins and up the cliffs to the arena.");
        }

        // ---------------------------------------------------------------------
        // Land
        // ---------------------------------------------------------------------

        // the height of the central corridor along the mountain, south to north
        static readonly Vector2[] Anchors =
        {
            new Vector2(-220f, 0f), new Vector2(-150f, 2f), new Vector2(-90f, 6f), new Vector2(-50f, 11f), new Vector2(-28f, 16f),
            new Vector2(-6f, 30f), new Vector2(46f, 36f), new Vector2(62f, 46f), new Vector2(104f, 52f), new Vector2(110f, 56f),
            new Vector2(124f, 72f), new Vector2(139f, 90f), new Vector2(154f, 109f), new Vector2(170f, 92f), new Vector2(240f, 80f), new Vector2(340f, 66f),
        };

        static float AnchorH(float z)
        {
            if (z <= Anchors[0].x) return Anchors[0].y;
            for (int i = 1; i < Anchors.Length; i++)
                if (z <= Anchors[i].x)
                {
                    float t = Mathf.InverseLerp(Anchors[i - 1].x, Anchors[i].x, z);
                    return Mathf.Lerp(Anchors[i - 1].y, Anchors[i].y, Mathf.SmoothStep(0f, 1f, t));
                }
            return Anchors[Anchors.Length - 1].y;
        }

        /// <summary>The Frozen Mountain before paths, terraces and the summit are cut into it.</summary>
        static float FrozenNatural(float x, float z)
        {
            float ax = Mathf.Abs(x);
            float c = AnchorH(z);
            float rough = (Ridged(x, z, 0.03f, 5f) - 0.35f) * 2.2f + Noise(x, z, 0.08f, 17f) * 1.2f + Noise(x, z, 0.018f, 31f) * 4f;
            // below: open in the middle, rising into broken rocky ridges towards the sides
            float ridge = Smooth(95f, 210f, ax) * (14f + 26f * Ridged(x, z, 0.018f, 3f));
            float low = c + rough + ridge;
            // above the ruins only a buttress carries the path; to either side the ground stays low, under cliffs
            float side = 58f + Noise(x, z, 0.03f, 44f) * 14f + Smooth(150f, 220f, ax) * 25f;
            float k = Smooth(70f, 96f, ax + Noise(x, z, 0.05f, 9f) * 12f);
            float high = Mathf.Lerp(c, side, k) + rough * 1.6f;
            float h = Mathf.Lerp(low, high, Smooth(92f, 116f, z));

            // the summit: a plateau with sheer sides all round
            float d = Vector2.Distance(new Vector2(x, z), ArenaC);
            if (d < ArenaPlateauR + 16f)
            {
                float w = Smooth(ArenaPlateauR, ArenaPlateauR + 13f, d + Noise(x, z, 0.09f, 71f) * 6f);
                h = Mathf.Lerp(ArenaY, Mathf.Min(h, ArenaY - 30f), w);
            }

            float edge = Mathf.Max(Smooth(205f, 238f, ax), Mathf.Max(Smooth(-160f, -196f, z), Smooth(300f, 318f, z)));
            return h + edge * (50f + Noise(x, z, 0.03f, 91f) * 28f);
        }

        /// <summary>Terraces and ravines, cut before the paths.</summary>
        static void FrozenShapeEarly()
        {
            if (_summitMap) { SummitShapeEarly(); return; }
            FlattenBox(new Vector2(0f, 8f), Vector2.up, 38f, 55f, 5f, TerraceA);                // the lower courtyard terrace
            FlattenBox(new Vector2(-8f, 68f), Vector2.up, 36f, 52f, 5f, TerraceB);              // the upper terrace with the great hall
            FlattenCircle(new Vector2(94f, 54f), 14f, 5f, TerraceB);                            // the watchtower knoll
            CarveBox(new Vector2(48f, 70f), new Vector2(1f, -0.45f).normalized, 34f, 9f, 6f, 30f);   // the ravine under the stone bridge
            FlattenCircle(new Vector2(-98f, 86f), 10f, 4f, TerraceB);                           // the west overlook
            FlattenCircle(new Vector2(-130f, 104f), 6f, 2f, TerraceB);                          // an isolated rock platform
            CarveBox(new Vector2(-106f, 92f), new Vector2(-1f, 0.6f).normalized, 18f, 5f, 4f, 24f);
            FlattenCircle(new Vector2(88f, 128f), 6f, 2f, 71f);                                 // a platform off the ascent's first hairpin
            CarveBox(new Vector2(68f, 126f), Vector2.right, 14f, 4f, 3f, 52f);
            FlattenCircle(new Vector2(0f, -176f), 12f, 8f, Natural(0f, -176f));                 // the start
        }

        /// <summary>The stair ramps, the frozen stream beds: cut after the paths.</summary>
        static void FrozenShapeLate()
        {
            if (_summitMap) { SummitShapeLate(); return; }
            Ramp(new Vector2(0f, 44f), Vector2.up, 26f, 8f, 3f, TerraceA, TerraceB);           // between the terraces
            FlattenCircle(ArenaC, ArenaPlateauR - 4f, 3f, ArenaY);
            Ramp(new Vector2(0f, 152f), Vector2.up, 19f, 9f, 3f, 111f, ArenaY);               // up to the arena
            foreach (var s in Streams)
                for (int i = 0; i < s.Count - 1; i++)
                {
                    var a = s[i];
                    var b = s[i + 1];
                    var ab = b - a;
                    ForCells((a + b) * 0.5f, ab.magnitude * 0.5f + 5f, (zi, xi, p) =>
                    {
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        float dd = (p - (a + ab * t)).magnitude;
                        float w = 1f - Smooth(1.6f, 3.8f, dd);
                        if (w <= 0f) return;
                        float bed = Mathf.Min(_h[zi, xi], StreamBed(p));
                        _h[zi, xi] = Mathf.Lerp(_h[zi, xi], bed, w);
                    });
                }
        }

        static float StreamBed(Vector2 p) => Natural(p.x, p.y) - 2.2f;

        static void CarveBox(Vector2 start, Vector2 dir, float len, float half, float fall, float floor)
        {
            var side = new Vector2(-dir.y, dir.x);
            ForCells(start + dir * len * 0.5f, len * 0.5f + half + fall + 2f, (zi, xi, p) =>
            {
                var q = p - start;
                float along = Vector2.Dot(q, dir), across = Mathf.Abs(Vector2.Dot(q, side));
                float outside = Mathf.Max(across - half, Mathf.Max(-along, along - len));
                float w = 1f - Smooth(0f, fall, outside);
                _h[zi, xi] = Mathf.Lerp(_h[zi, xi], Mathf.Min(_h[zi, xi], floor), w);
            });
        }

        static void Ramp(Vector2 start, Vector2 dir, float len, float half, float fall, float h0, float h1)
        {
            var side = new Vector2(-dir.y, dir.x);
            ForCells(start + dir * len * 0.5f, len * 0.5f + half + fall + 2f, (zi, xi, p) =>
            {
                var q = p - start;
                float along = Vector2.Dot(q, dir), across = Mathf.Abs(Vector2.Dot(q, side));
                float outside = Mathf.Max(across - half, Mathf.Max(-along, along - len));
                float w = 1f - Smooth(0f, fall, outside);
                float target = Mathf.Lerp(h0, h1, Mathf.Clamp01(along / len));
                _h[zi, xi] = Mathf.Lerp(_h[zi, xi], target, w);
            });
        }

        // ---------------------------------------------------------------------
        // Routes: one main way up, side paths off it
        // ---------------------------------------------------------------------

        static void FrozenRoutes()
        {
            Streams.Clear();
            Streams.Add(new List<Vector2> { new Vector2(75f, -8f), new Vector2(55f, -45f), new Vector2(20f, -62f), new Vector2(-15f, -85f), new Vector2(-40f, -120f), new Vector2(-70f, -165f), new Vector2(-92f, -210f) });
            Streams.Add(new List<Vector2> { new Vector2(-62f, -28f), new Vector2(-76f, -70f), new Vector2(-100f, -110f), new Vector2(-118f, -150f), new Vector2(-150f, -210f) });

            // main road: wide below, narrow on the cliffs
            var lower = TrailPath(RoadHalf - 0.4f,
                V(0f, -172f, 1.5f), V(15f, -140f, 3f), V(5f, -105f, 5f), V(7f, -72f, 7f), V(10f, -50f, 12f), V(-25f, -35f, 17f),
                V(20f, -20f, 23f), V(12f, -6f, 29f), V(0f, 8f, TerraceA));
            var ruins = TrailPath(RoadHalf - 0.6f,
                V(0f, 8f, TerraceA), V(0f, 30f, TerraceA), V(0f, 44f, TerraceA), V(0f, 70f, TerraceB), V(-12f, 74f, TerraceB),
                V(-14f, 90f, TerraceB), V(-24f, 100f, TerraceB), V(-40f, 106f, 52f));
            var ascent = TrailPath(TrailHalf,
                V(-40f, 106f, 52f), V(55f, 118f, 70f), V(62f, 124f, 71f), V(-55f, 134f, 89f), V(-62f, 140f, 90f),
                V(45f, 150f, 108f), V(18f, 153f, 110f), V(0f, 154f, 111f));
            Roads.Add(lower);
            Roads.Add(ruins);
            Roads.Add(ascent);
            // side paths
            Roads.Add(TrailPath(TrailHalf, V(30f, 34f, TerraceA), V(55f, 38f, TerraceA), V(75f, 45f, 42f), V(88f, 50f, TerraceB)));          // to the watchtower
            Roads.Add(TrailPath(TrailHalf, V(-58f, 86f, TerraceB), V(-92f, 86f, TerraceB)));                                                // to the west overlook
            Roads.Add(TrailPath(TrailHalf, V(15f, -140f, 3f), V(-40f, -150f, 4f), V(-82f, -142f, 5f), V(-104f, -131f, 6f)));                // to the abandoned camp and the broken bridge
            Roads.Add(TrailPath(TrailHalf, V(5f, -105f, 5f), V(50f, -100f, 6f), V(92f, -96f, 8f)));                                         // to the stone ruin
            _roadEnd = new Vector3(0f, 111f, 154f);
            _caveMouth = new Vector3(0f, -999f, -999f);
            _caveIn = Vector2.up;
            _stairFoot = new Vector2(9999f, 9999f);
            foreach (var r in Roads)
                foreach (var p in r.Pts)
                    Claim(p.x, p.z, r.Half + 1.5f);
        }

        static Vector3 V(float x, float z, float h) => new Vector3(x, h, z);

        /// <summary>A path through waypoints (x, height, z): smoothed in plan, heights eased between waypoints, a point every 2 m.</summary>
        static Road TrailPath(float half, params Vector3[] w)
        {
            var road = new Road { Half = half };
            for (int i = 0; i < w.Length - 1; i++)
            {
                var p0 = w[Mathf.Max(0, i - 1)];
                var p1 = w[i];
                var p2 = w[i + 1];
                var p3 = w[Mathf.Min(w.Length - 1, i + 2)];
                float len = Vector2.Distance(new Vector2(p1.x, p1.z), new Vector2(p2.x, p2.z));
                int n = Mathf.Max(2, Mathf.CeilToInt(len / 2f));
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n;
                    var q = CatmullRom(p0, p1, p2, p3, t);
                    q.y = Mathf.Lerp(p1.y, p2.y, Mathf.SmoothStep(0f, 1f, t) * 0.5f + t * 0.5f);
                    road.Pts.Add(q);
                }
            }
            road.Pts.Add(w[w.Length - 1]);
            return road;
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        // ---------------------------------------------------------------------
        // Building blocks
        // ---------------------------------------------------------------------

        static GameObject Block(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion rot, Material mat, bool collider = true)
        {
            var go = Prim(PrimitiveType.Cube, name, parent, centre, size, mat);
            go.transform.rotation = rot;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>A ruined wall from a to b on the ground: 2 m sections, each broken off at its own height; some sections fallen.</summary>
        static void RuinWall(Transform parent, Vector2 a, Vector2 b, float height, float thick, Material mat, float missing = 0.18f, float baseY = float.NaN, float gapFrom = -1f, float gapTo = -1f)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            var dir = d / len;
            var rot = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
            float seg = len / n;
            for (int i = 0; i < n; i++)
            {
                float s0 = i * seg, s1 = s0 + seg;
                if (gapFrom >= 0f && s1 > gapFrom && s0 < gapTo) continue;
                var mid = a + dir * (s0 + seg * 0.5f);
                float y0 = float.IsNaN(baseY) ? Height(mid.x, mid.y) - 0.4f : baseY - 0.3f;
                if (R(0f, 1f) < missing)
                {
                    // fallen: a low course of stones and a block lying beside it
                    Block(parent, "WallStump", new Vector3(mid.x, y0 + 0.5f, mid.y), new Vector3(thick, 1f, seg * 0.95f), rot, mat);
                    var off = new Vector2(-dir.y, dir.x) * R(-2f, 2f);
                    Block(parent, "FallenStone", OnGround(mid.x + off.x, mid.y + off.y, 0.3f), new Vector3(R(0.6f, 1.2f), R(0.5f, 0.8f), R(0.8f, 1.6f)),
                        Quaternion.Euler(R(-10f, 10f), R(0f, 360f), R(-10f, 10f)), mat);
                    continue;
                }
                float h = height * R(0.45f, 1f);
                Block(parent, "Wall", new Vector3(mid.x, y0 + h * 0.5f, mid.y), new Vector3(thick, h, seg * 0.98f), rot, mat);
            }
        }

        /// <summary>A ruined building: four broken walls with doorways, a roof mostly fallen in, rubble inside.</summary>
        static void RuinedBuilding(Transform parent, string name, Vector2 c, float yawDeg, float w, float d, float h, Material mat,
            float doorSouth = 0f, float doorNorth = float.NaN, float roofLeft = 0.35f)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent);
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector2 P(float lx, float lz) { var v = rot * new Vector3(lx, 0f, lz); return c + new Vector2(v.x, v.z); }
            float y = Height(c.x, c.y);
            float hw = w * 0.5f, hd = d * 0.5f;
            // south wall with its door, north wall (door optional), east and west walls
            RuinWall(root, P(-hw, -hd), P(hw, -hd), h, 1.1f, mat, 0.12f, y, hw + doorSouth - 2f, hw + doorSouth + 2f);
            if (float.IsNaN(doorNorth)) RuinWall(root, P(-hw, hd), P(hw, hd), h, 1.1f, mat, 0.12f, y);
            else RuinWall(root, P(-hw, hd), P(hw, hd), h, 1.1f, mat, 0.12f, y, hw + doorNorth - 2f, hw + doorNorth + 2f);
            RuinWall(root, P(-hw, -hd), P(-hw, hd), h, 1.1f, mat, 0.15f, y);
            RuinWall(root, P(hw, -hd), P(hw, hd), h, 1.1f, mat, 0.15f, y);
            // corner piers stand tallest
            foreach (var corner in new[] { P(-hw, -hd), P(hw, -hd), P(-hw, hd), P(hw, hd) })
                Block(root, "Pier", new Vector3(corner.x, y + h * 0.55f - 0.3f, corner.y), new Vector3(1.8f, h * 1.1f, 1.8f), rot, mat);
            // what is left of the roof: a few slabs still up, one fallen in
            int nx = Mathf.Max(2, Mathf.RoundToInt(w / 6f)), nz = Mathf.Max(2, Mathf.RoundToInt(d / 6f));
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    if (R(0f, 1f) > roofLeft) continue;
                    var p = P(-hw + (i + 0.5f) * w / nx, -hd + (k + 0.5f) * d / nz);
                    Block(root, "RoofSlab", new Vector3(p.x, y + h + 0.3f, p.y), new Vector3(w / nx + 0.3f, 0.6f, d / nz + 0.3f), rot, _stoneDark);
                }
            var fp = P(R(-hw * 0.4f, hw * 0.4f), R(-hd * 0.4f, hd * 0.4f));
            Block(root, "FallenRoof", new Vector3(fp.x, y + 1.6f, fp.y), new Vector3(w / nx, 0.6f, d / nz), rot * Quaternion.Euler(R(25f, 40f), 0f, R(-15f, 15f)), _stoneDark);
            for (int i = 0; i < 6; i++)
            {
                var p = P(R(-hw + 1.5f, hw - 1.5f), R(-hd + 1.5f, hd - 1.5f));
                Block(root, "Rubble", OnGround(p.x, p.y, 0.25f), new Vector3(R(0.5f, 1.4f), R(0.4f, 0.8f), R(0.5f, 1.4f)), Quaternion.Euler(R(-15f, 15f), R(0f, 360f), R(-15f, 15f)), mat);
            }
            Claim(c.x, c.y, Mathf.Max(w, d) * 0.6f);
        }

        static void StoneColumn(Transform parent, Vector3 basePos, float height, float radius, Material mat, bool broken)
        {
            Block(parent, "ColumnBase", basePos + Vector3.up * 0.3f, new Vector3(radius * 2.6f, 0.6f, radius * 2.6f), Quaternion.identity, mat);
            float shaft = broken ? height * R(0.25f, 0.65f) : height;
            var s = Prim(PrimitiveType.Cylinder, "ColumnShaft", parent, basePos + Vector3.up * (0.6f + shaft * 0.5f), new Vector3(radius * 2f, shaft * 0.5f, radius * 2f), mat);
            if (broken)
            {
                MeshObj("BrokenTop", parent, ConeMesh(), basePos + Vector3.up * (0.6f + shaft - 0.1f), Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)),
                    new Vector3(radius * 1.9f, R(0.5f, 1.4f), radius * 1.9f), mat);
                // the rest of the shaft lies in pieces nearby
                float yaw = R(0f, 360f);
                var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                for (int k = 0; k < 2; k++)
                {
                    var p = basePos + dir * (radius * 2.5f + k * radius * 2.4f);
                    var drum = Prim(PrimitiveType.Cylinder, "Drum", parent, OnGround(p.x, p.z, radius * 0.9f), new Vector3(radius * 2f, radius * 1.1f, radius * 2f), mat);
                    drum.transform.rotation = Quaternion.Euler(90f, yaw + R(-20f, 20f), 0f);
                }
            }
            else Block(parent, "Capital", basePos + Vector3.up * (0.6f + shaft + 0.35f), new Vector3(radius * 2.7f, 0.7f, radius * 2.7f), Quaternion.identity, mat);
        }

        static GameObject Statue(Transform parent, Vector3 basePos, float yaw, float height, bool fallen, Material plinthMat)
        {
            var mat = ModelSurface("gothic_statue", 0.4f, new Color(0.42f, 0.44f, 0.52f));
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PH}/Models/gothic_statue/gothic_statue.fbx")?.transform;
            if (!fallen) Block(parent, "Plinth", basePos + Vector3.up * 0.6f, new Vector3(height * 0.42f, 1.2f, height * 0.42f), Quaternion.Euler(0f, yaw, 0f), plinthMat);
            var st = PlaceModel("gothic_statue", parent, basePos, Quaternion.identity, 1f, mat);
            if (st == null || src == null) return st;
            st.transform.localScale = src.localScale;
            st.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * src.localRotation;
            FitHeight(st, height, basePos.y + (fallen ? 0f : 1.2f));
            if (fallen)
            {
                // toppled onto its side, half sunk in the snow
                st.transform.rotation = Quaternion.Euler(0f, yaw, 84f) * src.localRotation;
                var rs = st.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                st.transform.position += Vector3.up * (basePos.y - b.min.y - b.size.y * 0.25f);
            }
            Vary(st, 0.8f, 1.05f);
            return st;
        }

        /// <summary>Steps from a (bottom, centre) to b (top, centre), each step a block running down into the ramp under it. No colliders: you walk the ramp.</summary>
        static void Steps(Transform parent, Vector3 a, Vector3 b, float width, Material mat, float stepRise = 0.3f)
        {
            float rise = b.y - a.y;
            int n = Mathf.Max(1, Mathf.CeilToInt(rise / stepRise));
            var flat = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float run = flat.magnitude;
            var rot = Quaternion.LookRotation(flat.normalized);
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n;
                var p = new Vector3(Mathf.Lerp(a.x, b.x, t), a.y + rise * (i + 1f) / n, Mathf.Lerp(a.z, b.z, t));
                Block(parent, "Step", p + Vector3.down * 0.7f, new Vector3(width, 1.4f, run / n + 0.05f), rot, mat, collider: false);
            }
        }

        static void WoodBridge(Transform parent, Vector2 a, Vector2 b, float deckY, float width, bool broken)
        {
            var root = new GameObject(broken ? "BrokenBridge" : "WoodBridge").transform;
            root.SetParent(parent);
            var wood = WoodMat;
            var d = b - a;
            float len = d.magnitude;
            var dir = d / len;
            var side = new Vector2(-dir.y, dir.x);
            var rot = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
            int planks = Mathf.RoundToInt(len / 0.42f);
            for (int i = 0; i < planks; i++)
            {
                float t = (i + 0.5f) / planks;
                if (broken && t > 0.38f && t < 0.68f) continue;
                if (R(0f, 1f) < 0.06f) continue;
                var p = a + d * t;
                var pl = Block(root, "Plank", new Vector3(p.x, deckY, p.y), new Vector3(width, 0.1f, 0.36f), rot * Quaternion.Euler(R(-2f, 2f), R(-3f, 3f), R(-2f, 2f)), wood);
            }
            if (broken)
            {
                // the middle hangs down into the stream
                var m = a + d * 0.42f;
                Block(root, "HangingPlanks", new Vector3(m.x, deckY - 1.2f, m.y), new Vector3(width * 0.8f, 0.1f, 2.6f), rot * Quaternion.Euler(55f, R(-10f, 10f), R(-8f, 8f)), wood, false);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Block(root, "Beam", new Vector3(a.x + side.x * s * width * 0.45f + d.x * 0.5f, deckY - 0.18f, a.y + side.y * s * width * 0.45f + d.y * 0.5f),
                    new Vector3(0.22f, 0.25f, broken ? len * 0.36f : len), rot, wood, false);
                foreach (float t in new[] { 0f, 1f })
                {
                    var p = a + d * t + side * s * (width * 0.5f + 0.1f);
                    Block(root, "Post", new Vector3(p.x, deckY + 0.3f, p.y), new Vector3(0.22f, 2.4f, 0.22f), rot, wood, false);
                }
                if (!broken)
                {
                    var rm = a + d * 0.5f + side * s * (width * 0.5f + 0.1f);
                    Block(root, "Rail", new Vector3(rm.x, deckY + 1.05f, rm.y), new Vector3(0.12f, 0.12f, len), rot * Quaternion.Euler(R(-2f, 2f), 0f, 0f), wood, false);
                }
            }
        }

        static void StoneBridge(Transform parent, Vector2 a, Vector2 b, float deckY, float width, float breakFrom = -1f, float breakTo = -1f)
        {
            var root = new GameObject("StoneBridge").transform;
            root.SetParent(parent);
            var d = b - a;
            float len = d.magnitude;
            var dir = d / len;
            var side = new Vector2(-dir.y, dir.x);
            var rot = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
            int n = Mathf.CeilToInt(len / 2.5f);
            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n, t1 = (i + 1f) / n;
                if (breakFrom >= 0f && t1 > breakFrom && t0 < breakTo) continue;
                var p = a + d * (t0 + t1) * 0.5f;
                Block(root, "Deck", new Vector3(p.x, deckY - 0.5f, p.y), new Vector3(width, 1f, len / n + 0.02f), rot, _stone);
                foreach (float s in new[] { -1f, 1f })
                    if (R(0f, 1f) > 0.2f)
                    {
                        var q = p + side * s * (width * 0.5f - 0.3f);
                        Block(root, "Parapet", new Vector3(q.x, deckY + R(0.3f, 0.6f), q.y), new Vector3(0.6f, R(0.6f, 1.2f), len / n), rot, _stone);
                    }
            }
            // piers down into the ravine
            foreach (float t in new[] { 0.33f, 0.66f })
            {
                if (breakFrom >= 0f && t > breakFrom && t < breakTo) continue;
                var p = a + d * t;
                float g = Height(p.x, p.y);
                float ph = deckY - 1f - g + 2f;
                if (ph < 1f) continue;
                Block(root, "Pier", new Vector3(p.x, g - 2f + ph * 0.5f, p.y), new Vector3(width * 0.7f, ph, 3f), rot, _stoneDark);
            }
        }

        static void WoodHut(Transform parent, Vector2 c, float yaw)
        {
            var root = new GameObject("AbandonedHut").transform;
            root.SetParent(parent);
            var wood = WoodMat;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            float y = Height(c.x, c.y);
            const float w = 5f, d = 4f, h = 2.6f;
            Vector3 P(float lx, float ly, float lz) => new Vector3(c.x, y, c.y) + rot * new Vector3(lx, ly, lz);
            // plank walls, the door side half open, one wall leaning
            Block(root, "WallBack", P(0f, h * 0.5f, d * 0.5f), new Vector3(w, h, 0.18f), rot, wood);
            Block(root, "WallLeft", P(-w * 0.5f, h * 0.5f, 0f), new Vector3(0.18f, h, d), rot, wood);
            Block(root, "WallRight", P(w * 0.5f + 0.3f, h * 0.45f, 0f), new Vector3(0.18f, h * 0.9f, d), rot * Quaternion.Euler(0f, 0f, -12f), wood);
            Block(root, "WallFrontL", P(-w * 0.32f, h * 0.5f, -d * 0.5f), new Vector3(w * 0.36f, h, 0.18f), rot, wood);
            Block(root, "WallFrontR", P(w * 0.36f, h * 0.5f, -d * 0.5f), new Vector3(w * 0.28f, h, 0.18f), rot, wood);
            // the roof has fallen in on one side
            Block(root, "RoofA", P(0f, h + 0.55f, d * 0.22f), new Vector3(w + 0.6f, 0.12f, d * 0.62f), rot * Quaternion.Euler(-24f, 0f, 0f), wood, false);
            Block(root, "RoofB", P(0.4f, h * 0.55f, -d * 0.15f), new Vector3(w * 0.9f, 0.12f, d * 0.55f), rot * Quaternion.Euler(38f, 6f, 8f), wood, false);
            Block(root, "SnowOnRoof", P(0f, h + 0.68f, d * 0.22f), new Vector3(w + 0.4f, 0.16f, d * 0.58f), rot * Quaternion.Euler(-24f, 0f, 0f), Mat("SnowLump", new Color(0.88f, 0.92f, 1f), null, 1f, 0.15f, null), false);
            PlaceModel("wooden_crate_01", root, P(-1.2f, 0f, 0.8f), rot, 1.2f, ModelSurface("wooden_crate_01", 0.55f));
            Claim(c.x, c.y, 5f);
        }

        static void StoneHouse(Transform parent, Vector2 c, float yaw)
        {
            RuinedBuilding(parent, "StoneRuin", c, yaw, 7f, 6f, 3.6f, _stone, 0f, float.NaN, 0.15f);
        }

        static void IceShards(Transform parent, Vector2 c, int n, float spread, float size)
        {
            for (int k = 0; k < n; k++)
            {
                var q = c + new Vector2(R(-spread, spread), R(-spread, spread));
                MeshObj("IceShard", parent, ConeMesh(), OnGround(q.x, q.y, -0.3f), Quaternion.Euler(R(-25f, 25f), R(0f, 360f), R(-25f, 25f)),
                    new Vector3(R(0.4f, 1f), R(1.2f, 3.4f), R(0.4f, 1f)) * size, _ice);
            }
        }

        /// <summary>A frozen waterfall: sheets of ice down a cliff from top to bottom, icicles along its lip, a mound of ice at its foot.</summary>
        static void IceFall(Transform parent, Vector2 top, Vector2 bottom, float width)
        {
            var root = new GameObject("FrozenFall").transform;
            root.SetParent(parent);
            var a = OnGround(top.x, top.y);
            var b = OnGround(bottom.x, bottom.y);
            int n = 7;
            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n, t1 = (i + 1f) / n;
                var p0 = Vector3.Lerp(a, b, t0);
                var p1 = Vector3.Lerp(a, b, t1);
                p0.y = Mathf.Max(p0.y, Height(p0.x, p0.z));
                p1.y = Mathf.Max(p1.y, Height(p1.x, p1.z));
                var mid = (p0 + p1) * 0.5f;
                var dir = p1 - p0;
                var sheet = Block(root, "IceSheet", mid + Vector3.up * 0.4f, new Vector3(width * R(0.8f, 1.1f), 1.6f, dir.magnitude + 1.5f), Quaternion.LookRotation(dir.normalized), _ice, false);
                for (int k = 0; k < 4; k++)
                {
                    var q = mid + new Vector3(R(-width, width) * 0.5f, 0f, R(-width, width) * 0.5f);
                    MeshObj("Icicle", root, ConeMesh(), q + Vector3.up * 0.8f, Quaternion.Euler(180f + R(-8f, 8f), R(0f, 360f), R(-8f, 8f)),
                        new Vector3(R(0.4f, 0.9f), R(1.5f, 4f), R(0.4f, 0.9f)), _ice);
                }
            }
            IceShards(root, bottom, 10, width * 0.6f, 1.6f);
        }

        static void Gate(Transform parent, Vector3 pos, float yaw, float width, float height)
        {
            var root = new GameObject("AncientGate").transform;
            root.SetParent(parent);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            foreach (float s in new[] { -1f, 1f })
            {
                var p = pos + rot * new Vector3(s * (width * 0.5f + 1.2f), 0f, 0f);
                Block(root, "GatePillar", p + Vector3.up * (height * 0.5f - 0.5f), new Vector3(2.4f, height + 1f, 2.4f), rot, _stoneDark);
                Block(root, "PillarCap", p + Vector3.up * (height + 0.3f), new Vector3(3f, 0.8f, 3f), rot, _stoneDark);
            }
            // the lintel cracked through: one half still up, the other fallen
            Block(root, "Lintel", pos + rot * new Vector3(-width * 0.25f - 0.6f, height + 1.2f, 0f), new Vector3(width * 0.55f + 1.2f, 1.4f, 2.2f), rot * Quaternion.Euler(0f, 0f, -4f), _stoneDark);
            var fall = pos + rot * new Vector3(width * 0.6f, 0f, R(2f, 3f));
            Block(root, "FallenLintel", OnGround(fall.x, fall.z, 0.6f), new Vector3(width * 0.5f, 1.3f, 2.1f), rot * Quaternion.Euler(R(-8f, 8f), R(20f, 40f), R(-6f, 6f)), _stoneDark);
        }

        static void Tower(Transform parent, Vector2 c, float size, float height, float yaw)
        {
            var root = new GameObject("Watchtower").transform;
            root.SetParent(parent);
            float y = Height(c.x, c.y);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            float half = size * 0.5f;
            for (int s = 0; s < 4; s++)
            {
                var face = Quaternion.Euler(0f, yaw + s * 90f, 0f);
                // each face broken off at its own height; the doorway on the first
                float h = height * (s == 2 ? R(0.45f, 0.6f) : R(0.75f, 1f));
                var centre = new Vector3(c.x, y, c.y) + face * new Vector3(0f, 0f, half);
                if (s == 0)
                {
                    foreach (float side in new[] { -1f, 1f })
                        Block(root, "TowerWall", centre + face * new Vector3(side * size * 0.33f, h * 0.5f, 0f), new Vector3(size * 0.34f + 1f, h, 1.2f), face, _stone);
                    Block(root, "TowerWall", centre + face * new Vector3(0f, h * 0.5f + 2f, 0f), new Vector3(size * 0.34f, h - 4f, 1.2f), face, _stone);
                }
                else Block(root, "TowerWall", centre + Vector3.up * h * 0.5f, new Vector3(size + 1.2f, h, 1.2f), face, _stone);
            }
            Block(root, "TowerFloor", new Vector3(c.x, y + height * 0.55f, c.y), new Vector3(size * 0.6f, 0.4f, size), rot, _stoneDark);
            Claim(c.x, c.y, size);
        }

        static void Fountain(Transform parent, Vector2 c)
        {
            var root = new GameObject("FrozenFountain").transform;
            root.SetParent(parent);
            float y = Height(c.x, c.y);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 5f;
                if (i == 5) { Block(root, "BasinBroken", new Vector3(p.x, y + 0.3f, p.y), new Vector3(0.9f, 0.6f, 2f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), _stone); continue; }
                Block(root, "Basin", new Vector3(p.x, y + 0.45f, p.y), new Vector3(0.9f, 0.9f, 2.1f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), _stone);
            }
            var ice = Prim(PrimitiveType.Cylinder, "FrozenWater", root, new Vector3(c.x, y + 0.6f, c.y), new Vector3(9.4f, 0.05f, 9.4f), _ice);
            Object.DestroyImmediate(ice.GetComponent<Collider>());
            Prim(PrimitiveType.Cylinder, "FountainShaft", root, new Vector3(c.x, y + 2f, c.y), new Vector3(1.2f, 2f, 1.2f), _stone);
            var bowl = Prim(PrimitiveType.Cylinder, "UpperBowl", root, new Vector3(c.x, y + 4.1f, c.y), new Vector3(4f, 0.25f, 4f), _stone);
            Object.DestroyImmediate(bowl.GetComponent<Collider>());
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f;
                var p = new Vector3(c.x + Mathf.Cos(a) * 1.9f, y + 3.9f, c.y + Mathf.Sin(a) * 1.9f);
                MeshObj("Icicle", root, ConeMesh(), p, Quaternion.Euler(180f, 0f, 0f), new Vector3(R(0.15f, 0.35f), R(0.8f, 2.6f), R(0.15f, 0.35f)), _ice);
            }
            Claim(c.x, c.y, 7f);
        }

        // ---------------------------------------------------------------------
        // The lower mountain
        // ---------------------------------------------------------------------

        static void BuildLowerMountain(Transform parent)
        {
            var root = new GameObject("LowerMountain").transform;
            root.SetParent(parent);

            // the start: a small fire someone left burning, a rest point
            BuildFire(root, new Vector2(6f, -180f), "FrozenFoot", "The Foot of the Mountain", 1f);

            // frozen streams: an ice ribbon down each bed, ice shards along the banks
            foreach (var s in Streams)
            {
                var pts = new List<Vector2>();
                for (int i = 0; i < s.Count - 1; i++)
                    for (float t = 0f; t < 1f; t += 0.1f) pts.Add(Vector2.Lerp(s[i], s[i + 1], t));
                pts.Add(s[s.Count - 1]);
                var mesh = new Mesh { name = "StreamIce" };
                var v = new List<Vector3>();
                var tri = new List<int>();
                for (int i = 0; i < pts.Count; i++)
                {
                    var dir = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                    var side = new Vector2(-dir.y, dir.x) * 1.7f;
                    float y = Mathf.Min(Height(pts[i].x, pts[i].y), StreamBed(pts[i])) + 0.25f;
                    v.Add(new Vector3(pts[i].x - side.x, y, pts[i].y - side.y));
                    v.Add(new Vector3(pts[i].x + side.x, y, pts[i].y + side.y));
                    if (i > 0)
                    {
                        int a0 = (i - 1) * 2, b0 = i * 2;
                        tri.AddRange(new[] { a0, b0, a0 + 1, a0 + 1, b0, b0 + 1 });
                    }
                }
                mesh.SetVertices(v);
                mesh.SetTriangles(tri, 0);
                mesh.RecalculateNormals();
                if (mesh.normals.Length > 0 && mesh.normals[0].y < 0f) { tri.Reverse(); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); }
                AssetDatabase.CreateAsset(mesh, $"{MeshDir}/StreamIce_{Streams.IndexOf(s)}.asset");
                var go = MeshObj("FrozenStream", root, mesh, Vector3.zero, Quaternion.identity, Vector3.one, _ice);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                for (int i = 2; i < pts.Count - 2; i += 9)
                    IceShards(root, pts[i] + new Vector2(R(-3f, 3f), R(-3f, 3f)), 4, 1.5f, 0.8f);
            }

            // bridges: the main road crosses the east stream on a sound bridge; an old path ends at a broken one
            WoodBridge(root, new Vector2(6.2f, -77f), new Vector2(8.4f, -63f), 7.3f, 4.2f, false);
            // the camp path crosses the west stream on a small sound bridge
            var cb0 = new Vector2(-50.8f, -147.9f);
            var cb1 = new Vector2(-64.6f, -145.3f);
            WoodBridge(root, cb0, cb1, Mathf.Max(Height(cb0.x, cb0.y), Height(cb1.x, cb1.y)) + 0.15f, 3.2f, false);
            var bb0 = new Vector2(-104f, -131f);
            WoodBridge(root, bb0, bb0 + new Vector2(-14f, -4f), Height(bb0.x, bb0.y) + 0.2f, 3f, true);

            // abandoned camp: a collapsed tent, crates, a fire long dead with a few embers, a hut
            var camp = new Vector2(-82f, -146f);
            Tent(root, camp + new Vector2(-4f, 3f), 30f);
            PlaceModel("wooden_crate_02", root, OnGround(camp.x + 3f, camp.y + 2f), Quaternion.Euler(0f, 20f, 0f), 1.35f, ModelSurface("wooden_crate_02", 0.55f));
            PlaceModel("wooden_crate_01", root, OnGround(camp.x + 4.2f, camp.y, 0.3f), Quaternion.Euler(0f, 40f, 70f), 1.2f, ModelSurface("wooden_crate_01", 0.5f));
            var embers = Prim(PrimitiveType.Sphere, "DeadFire", root, OnGround(camp.x, camp.y, 0.05f), new Vector3(1.2f, 0.12f, 1.2f),
                Mat("Embers", new Color(0.06f, 0.05f, 0.05f), null, 1f, 0.2f, new Color(0.5f, 0.12f, 0.02f)));
            Object.DestroyImmediate(embers.GetComponent<Collider>());
            var glow = new GameObject("EmberGlow").AddComponent<Light>();
            glow.transform.SetParent(root, false);
            glow.transform.position = OnGround(camp.x, camp.y, 0.6f);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.45f, 0.15f);
            glow.intensity = 3f;
            glow.range = 7f;
            glow.shadows = LightShadows.None;
            Claim(camp.x, camp.y, 9f);
            WoodHut(root, new Vector2(-70f, -128f), 200f);
            WoodHut(root, new Vector2(45f, -128f), -20f);
            WoodHut(root, new Vector2(52f, -70f), 160f);

            // small stone ruins
            StoneHouse(root, new Vector2(98f, -93f), -10f);
            StoneHouse(root, new Vector2(-38f, -52f), 25f);
            RuinWall(root, new Vector2(30f, -40f), new Vector2(44f, -34f), 2.4f, 1f, _stone, 0.3f);

            // fallen trees
            for (int i = 0, placed = 0; i < 80 && placed < 7; i++)
            {
                float x = R(-160f, 160f), z = R(-165f, -40f);
                if (RoadDistance(x, z) < 3f || !Free(x, z, 5f)) continue;
                placed++;
                Claim(x, z, 5f);
                PlaceModel(placed % 2 == 0 ? "dead_tree_trunk" : "dead_tree_trunk_02", root, OnGround(x, z, -0.2f),
                    Quaternion.Euler(0f, R(0f, 360f), 0f), R(1f, 1.6f), ModelSurface(placed % 2 == 0 ? "dead_tree_trunk" : "dead_tree_trunk_02", 0.6f));
            }
        }

        // ---------------------------------------------------------------------
        // The frozen ruins
        // ---------------------------------------------------------------------

        static void BuildFrozenRuins(Transform parent)
        {
            var root = new GameObject("FrozenRuins").transform;
            root.SetParent(parent);
            float yA = TerraceA, yB = TerraceB;

            // the lower terrace: a courtyard round a frozen fountain, broken colonnades, a hall on the west, a house on the east
            Fountain(root, new Vector2(0f, 27f));
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 10f + new Vector2(0f, 27f);
                Statue(root, new Vector3(p.x, yA, p.y), Mathf.Atan2(-p.x, -(p.y - 27f)) * Mathf.Rad2Deg, R(4.5f, 5.5f), i == 2, _stone);
                Claim(p.x, p.y, 3f);
            }
            foreach (float sx in new[] { -15f, 15f })
                for (float z = 12f; z <= 43f; z += 6.2f)
                    StoneColumn(root, new Vector3(sx, yA, z), 8f, 0.7f, _stone, R(0f, 1f) < 0.45f);
            RuinedBuilding(root, "WestHall", new Vector2(-38f, 27f), 90f, 28f, 20f, 9f, _stone, 0f, float.NaN, 0.3f);
            RuinedBuilding(root, "EastHouse", new Vector2(37f, 16f), -90f, 14f, 13f, 6.5f, _stone, 0f, float.NaN, 0.25f);
            Tower(root, new Vector2(47f, 41f), 6f, 14f, 10f);
            // terrace edge walls with gaps for the paths, narrow passages between them and the buildings
            RuinWall(root, new Vector2(-55f, 8.5f), new Vector2(55f, 8.5f), 3.6f, 1.2f, _stone, 0.25f, yA, 50f, 60f);
            RuinWall(root, new Vector2(-55f, 8.5f), new Vector2(-55f, 46f), 3.6f, 1.2f, _stone, 0.25f, yA);
            RuinWall(root, new Vector2(55f, 8.5f), new Vector2(55f, 46f), 3.6f, 1.2f, _stone, 0.25f, yA, 24f, 34f);
            RuinWall(root, new Vector2(-24f, 40f), new Vector2(-24f, 14f), 4.5f, 1.2f, _stone, 0.2f, yA, 9f, 13f);
            RuinWall(root, new Vector2(24f, 30f), new Vector2(24f, 46f), 4.5f, 1.2f, _stone, 0.2f, yA);

            // the great stair up to the upper terrace, statues at its head
            Steps(root, new Vector3(0f, yA, 44f), new Vector3(0f, yB, 70f), 12f, _stone);
            foreach (float s in new[] { -1f, 1f })
            {
                Block(root, "StairWall", new Vector3(s * 6.8f, (yA + yB) * 0.5f, 57f), new Vector3(1.2f, 3f, 28f), Quaternion.Euler(-Mathf.Atan2(yB - yA, 26f) * Mathf.Rad2Deg, 0f, 0f), _stone);
                Statue(root, new Vector3(s * 9f, yB, 72.5f), s > 0f ? -90f : 90f, 6.5f, s > 0f, _stone);
            }

            // the upper terrace: a great hall, roof fallen in, with a broken portico; the path runs through it
            RuinedBuilding(root, "GreatHall", new Vector2(-12f, 88f), 0f, 36f, 24f, 14f, _stone, 0f, -12f, 0.25f);
            for (int i = 0; i < 8; i++)
                StoneColumn(root, new Vector3(-28f + i * 4.6f, yB, 73.5f), 13f, 1f, _stone, i == 2 || i == 5 || i == 6);
            for (int i = 0; i < 3; i++)
                foreach (float s in new[] { -1f, 1f })
                    StoneColumn(root, new Vector3(-12f + s * 9f, yB, 81f + i * 6f), 12f, 0.9f, _stone, R(0f, 1f) < 0.5f);
            Statue(root, new Vector3(-12f, yB, 97f), 180f, 8f, false, _stoneDark);
            RuinedBuilding(root, "Archive", new Vector2(30f, 92f), 0f, 14f, 16f, 8f, _stone, 0f, float.NaN, 0.2f);
            RuinWall(root, new Vector2(10f, 78f), new Vector2(10f, 102f), 5f, 1.2f, _stone, 0.15f, yB, 6f, 9f);          // a narrow passage between hall and archive
            RuinWall(root, new Vector2(-60f, 68.5f), new Vector2(-60f, 104f), 3f, 1.2f, _stone, 0.3f, yB, 14f, 21f);
            RuinWall(root, new Vector2(-60f, 104f), new Vector2(-34f, 104f), 3f, 1.2f, _stone, 0.3f, yB);
            RuinWall(root, new Vector2(-6f, 104f), new Vector2(44f, 104f), 3f, 1.2f, _stone, 0.3f, yB);

            // east: the watchtower on its knoll, a stone bridge over the ravine back to the upper terrace
            Tower(root, new Vector2(97f, 56f), 8f, 20f, -15f);
            StoneBridge(root, new Vector2(84f, 62f), new Vector2(45f, 80f), yB + 0.1f, 4.5f);
            // west: an overlook, and a bridge that no longer reaches the rock platform beyond it
            RuinWall(root, new Vector2(-106f, 80f), new Vector2(-104f, 94f), 1.4f, 0.8f, _stone, 0.35f, yB);
            StoneBridge(root, new Vector2(-104f, 90f), new Vector2(-126f, 102f), yB + 0.1f, 3.5f, 0.45f, 1.01f);
            Statue(root, new Vector3(-130f, yB, 104f), 135f, 5f, false, _stone);
            Claim(-130f, 104f, 6f);
        }

        // ---------------------------------------------------------------------
        // The ascent
        // ---------------------------------------------------------------------

        static void BuildAscent(Transform parent)
        {
            var root = new GameObject("Ascent").transform;
            root.SetParent(parent);
            Gate(root, new Vector3(-36f, 52f, 107f), 75f, 5f, 8f);
            Claim(-36f, 107f, 6f);

            // narrow stone steps on the steep stretches of the path
            var pts = Roads[2].Pts;
            for (int i = 0; i < pts.Count - 1; i += 1)
            {
                var a = pts[i];
                var b = pts[i + 1];
                float grade = (b.y - a.y) / Mathf.Max(0.1f, Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)));
                if (grade < 0.14f || i % 3 != 0) continue;
                Steps(root, a, b, TrailHalf * 2f - 0.4f, _stoneDark, 0.25f);
            }

            // frozen falls down the cliffs either side of the path
            IceFall(root, new Vector2(-74f, 128f), new Vector2(-92f, 122f), 7f);
            IceFall(root, new Vector2(72f, 146f), new Vector2(92f, 140f), 8f);
            IceFall(root, new Vector2(-30f, 160f), new Vector2(-42f, 168f), 6f);

            // a platform off the first hairpin, the bridge to it broken
            StoneBridge(root, new Vector2(65f, 125f), new Vector2(83f, 127.5f), 71.1f, 3f, 0.4f, 0.62f);
            Block(root, "PlatformRim", OnGround(88f, 128f, 0.3f), new Vector3(9f, 0.6f, 9f), Quaternion.Euler(0f, 12f, 0f), _stone);
            StoneColumn(root, OnGround(90f, 131f), 6f, 0.6f, _stone, true);
            Claim(88f, 128f, 7f);
        }

        // ---------------------------------------------------------------------
        // The summit arena
        // ---------------------------------------------------------------------

        static Mesh AnnulusMesh(string name, float r0, float r1, int seg)
        {
            string path = $"{MeshDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a) * r0, 0f, Mathf.Sin(a) * r0));
                v.Add(new Vector3(Mathf.Cos(a) * r1, 0f, Mathf.Sin(a) * r1));
                if (i > 0)
                {
                    int a0 = (i - 1) * 2;
                    t.AddRange(new[] { a0, a0 + 1, a0 + 2, a0 + 1, a0 + 3, a0 + 2 });
                }
            }
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            if (m.normals[0].y < 0f) { t.Reverse(); m.SetTriangles(t, 0); m.RecalculateNormals(); }
            m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void BuildArena(Transform parent)
        {
            var root = new GameObject("SummitArena").transform;
            root.SetParent(parent);
            var c3 = new Vector3(ArenaC.x, ArenaY, ArenaC.y);
            var floorMat = TexSetSurface("ArenaStone", "stone_block_wall", new Color(0.66f, 0.7f, 0.8f), true, 1.6f, 0.62f);
            var ringMat = _stoneDark;
            var rune = Mat("ArenaRune", new Color(0.05f, 0.08f, 0.12f), null, 1f, 0.6f, new Color(0.12f, 0.34f, 0.6f));

            // the great platform and its engraved rings
            var floor = MeshObj("ArenaFloor", root, AnnulusMesh("ArenaFloorDisc", 0f, ArenaR, 128), c3 + Vector3.up * 0.04f, Quaternion.identity, Vector3.one, floorMat);
            float[] rings = { 15f, 24f, 33f, 42f };
            for (int i = 0; i < rings.Length; i++)
            {
                MeshObj("EngravedRing", root, AnnulusMesh("ArenaRing_" + i, rings[i] - 0.6f, rings[i] + 0.6f, 128), c3 + Vector3.up * 0.07f, Quaternion.identity, Vector3.one, ringMat);
                MeshObj("RingGroove", root, AnnulusMesh("ArenaGroove_" + i, rings[i] + 0.9f, rings[i] + 1.15f, 128), c3 + Vector3.up * 0.075f, Quaternion.identity, Vector3.one, _groove);
            }
            MeshObj("IcyMarking", root, AnnulusMesh("ArenaRune", 28.3f, 28.6f, 160), c3 + Vector3.up * 0.08f, Quaternion.identity, Vector3.one, rune);
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * 360f;
                var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Block(root, "RuneMark", c3 + d * 28.45f + Vector3.up * 0.085f, new Vector3(0.25f, 0.02f, 1.4f), Quaternion.Euler(0f, a, 0f), rune, false);
            }
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * 360f + 15f;
                var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Block(root, "Spoke", c3 + d * 28.5f + Vector3.up * 0.07f, new Vector3(0.7f, 0.05f, 27f), Quaternion.Euler(0f, a, 0f), ringMat, false);
            }
            // the outer curb
            MeshObj("OuterCurb", root, AnnulusMesh("ArenaCurb", ArenaR - 1.2f, ArenaR + 0.4f, 128), c3 + Vector3.up * 0.25f, Quaternion.identity, Vector3.one, ringMat);

            // the raised centre: three rings of steps up to an open dais
            for (int k = 0; k < 3; k++)
            {
                float r = 12f - k * 0.9f, h = 0.45f * (k + 1);
                var step = Prim(PrimitiveType.Cylinder, "DaisStep", root, c3 + Vector3.up * h * 0.5f, new Vector3(r * 2f, h * 0.5f, r * 2f), k == 2 ? floorMat : ringMat);
                Object.DestroyImmediate(step.GetComponent<Collider>());
                step.AddComponent<MeshCollider>().sharedMesh = step.GetComponent<MeshFilter>().sharedMesh;
            }
            MeshObj("DaisRing", root, AnnulusMesh("ArenaDaisRing", 6f, 6.4f, 96), c3 + Vector3.up * 1.37f, Quaternion.identity, Vector3.one, rune);
            Claim(ArenaC.x, ArenaC.y, ArenaPlateauR);

            // four monumental pillars, ruined to different heights
            float[] heights = { 32f, 15f, 26f, 9f };
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                var p = c3 + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 38f;
                bool broken = heights[i] < 30f;
                Block(root, "PillarBase", p + Vector3.up * 1f, new Vector3(7f, 2f, 7f), Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), ringMat);
                var shaft = Prim(PrimitiveType.Cylinder, "PillarShaft", root, p + Vector3.up * (2f + heights[i] * 0.5f), new Vector3(4.4f, heights[i] * 0.5f, 4.4f), _stone);
                if (broken)
                {
                    MeshObj("PillarBreak", root, ConeMesh(), p + Vector3.up * (2f + heights[i] - 0.2f), Quaternion.Euler(R(-10f, 10f), R(0f, 360f), R(-10f, 10f)), new Vector3(4.2f, R(1.5f, 3f), 4.2f), _stone);
                    // its upper drums lie where they fell, outward
                    var outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var sideDir = Vector3.Cross(Vector3.up, outDir);
                    for (int k = 0; k < 3; k++)
                    {
                        var dp = p + outDir * (5f + k * 4.6f) + sideDir * R(-2f, 2f);
                        var drum = Prim(PrimitiveType.Cylinder, "PillarDrum", root, new Vector3(dp.x, ArenaY + 2.1f, dp.z), new Vector3(4.2f, 2.1f, 4.2f), _stone);
                        drum.transform.rotation = Quaternion.LookRotation(outDir) * Quaternion.Euler(90f, R(-25f, 25f), 0f);
                    }
                }
                else
                {
                    Block(root, "PillarCapital", p + Vector3.up * (2f + heights[i] + 0.8f), new Vector3(6.4f, 1.6f, 6.4f), Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), ringMat);
                    Block(root, "PillarTop", p + Vector3.up * (2f + heights[i] + 2.2f), new Vector3(5f, 1.2f, 5f), Quaternion.Euler(0f, a * Mathf.Rad2Deg + 45f, 0f), _stone);
                }
            }

            // massive statues at the back, one toppled, one only legs on its plinth
            Statue(root, c3 + new Vector3(-14f, 0f, 44f), 180f, 16f, false, ringMat);
            Statue(root, c3 + new Vector3(15f, 0f, 47f), 160f, 15f, true, ringMat);
            Block(root, "BrokenStatueLegs", c3 + new Vector3(42f, 4f, 12f), new Vector3(3.5f, 8f, 2.5f), Quaternion.Euler(0f, -70f, 0f), _stone);
            Block(root, "BrokenStatuePlinth", c3 + new Vector3(42f, 0.8f, 12f), new Vector3(6f, 1.6f, 6f), Quaternion.Euler(0f, -70f, 0f), ringMat);
            Block(root, "StatueHead", c3 + new Vector3(36f, 1.4f, 4f), new Vector3(2.8f, 2.8f, 3.2f), Quaternion.Euler(30f, 20f, 15f), _stone);

            // the wide stair up from the cliff path, walls either side
            Steps(root, _arenaStairA, _arenaStairB, 16f, ringMat, 0.32f);
            {
                var sa = _arenaStairA;
                var sb = _arenaStairB;
                var flat = new Vector3(sb.x - sa.x, 0f, sb.z - sa.z);
                float run = flat.magnitude;
                var fw = flat / run;
                var sideV = Vector3.Cross(Vector3.up, fw);
                var tilt = Quaternion.LookRotation(fw) * Quaternion.Euler(-Mathf.Atan2(sb.y - sa.y, run) * Mathf.Rad2Deg, 0f, 0f);
                foreach (float s in new[] { -1f, 1f })
                {
                    Block(root, "StairWall", (sa + sb) * 0.5f + sideV * s * 9f + Vector3.up * 1.5f, new Vector3(1.6f, 4f, Mathf.Sqrt(run * run + (sb.y - sa.y) * (sb.y - sa.y)) + 1f), tilt, ringMat);
                    Block(root, "StairPost", sb + sideV * s * 9f + fw * 0.5f + Vector3.up * 1.6f, new Vector3(2.2f, 3.2f, 2.2f), Quaternion.LookRotation(fw), ringMat);
                    Brazier(root, sb + sideV * s * 11.5f + fw * 2f);
                }
            }

            // a broken balustrade round the edge, the gap at the stair; low walls and fallen sections
            var rail = TexSetSurface("ArenaRail", "stone_block_wall", new Color(0.6f, 0.62f, 0.7f), true, 1.2f, 0.5f);
            int posts = 72;
            for (int i = 0; i < posts; i++)
            {
                float a0 = i / (float)posts * 360f;
                float off = Mathf.Abs(Mathf.DeltaAngle(a0, _arenaEntranceDeg));
                if (off < 12f) continue;                                    // the entrance
                bool gone = Mathf.PerlinNoise(i * 0.3f, 4.2f) < 0.32f;
                var d = Quaternion.Euler(0f, -a0, 0f) * Vector3.right;
                float rr = ArenaR + 2.5f;
                var p = new Vector3(ArenaC.x + d.x * rr, 0f, ArenaC.y + d.z * rr);
                p.y = Mathf.Max(ArenaY, Height(p.x, p.z));
                if (gone)
                {
                    if (R(0f, 1f) < 0.5f) Block(root, "FallenRail", p + Vector3.up * 0.3f + d * R(0.5f, 2f), new Vector3(0.5f, 0.5f, 4f), Quaternion.Euler(R(-10f, 10f), -a0 + R(-30f, 30f), 0f), rail);
                    continue;
                }
                Block(root, "BalustradePost", p + Vector3.up * 0.75f, new Vector3(0.7f, 1.5f, 0.7f), Quaternion.Euler(0f, -a0, 0f), rail);
                var next = Quaternion.Euler(0f, -(a0 + 360f / posts), 0f) * Vector3.right;
                var pn = new Vector3(ArenaC.x + next.x * rr, p.y, ArenaC.y + next.z * rr);
                var mid = (p + pn) * 0.5f;
                var len = Vector3.Distance(p, pn);
                Block(root, "BalustradeRail", mid + Vector3.up * 1.35f, new Vector3(0.45f, 0.25f, len), Quaternion.LookRotation(pn - p), rail);
                Block(root, "BalustradePanel", mid + Vector3.up * 0.7f, new Vector3(0.18f, 0.9f, len - 0.6f), Quaternion.LookRotation(pn - p), _groove, false);
            }

            // snow banked along the edges, fragments everywhere
            var snowMat = Mat("SnowLump", new Color(0.88f, 0.92f, 1f), null, 1f, 0.15f, null);
            for (int i = 0; i < 40; i++)
            {
                float a = R(0f, 360f);
                if (Mathf.Abs(Mathf.DeltaAngle(a, _arenaEntranceDeg)) < 14f) continue;
                var d = Quaternion.Euler(0f, -a, 0f) * Vector3.right;
                var p = c3 + d * R(ArenaR - 2f, ArenaR + 1.5f) + Vector3.down * 0.25f;
                var lump = Prim(PrimitiveType.Sphere, "SnowDrift", root, p, new Vector3(R(6f, 11f), R(0.5f, 0.9f), R(2.5f, 4f)), snowMat);
                lump.transform.rotation = Quaternion.Euler(0f, -a + 90f, 0f);
                Object.DestroyImmediate(lump.GetComponent<Collider>());
            }
            for (int i = 0; i < 26; i++)
            {
                float a = R(0f, 360f);
                var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                var p = c3 + d * R(16f, ArenaR - 2f);
                Block(root, "Fragment", p + Vector3.up * 0.3f, new Vector3(R(0.8f, 2.4f), R(0.5f, 1.4f), R(0.8f, 2.4f)), Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)), R(0f, 1f) < 0.5f ? _stone : ringMat);
            }

            // the presence: a cold light over the centre, a faint violet one low on the far side
            var cold = new GameObject("ArenaColdLight").AddComponent<Light>();
            cold.transform.SetParent(root, false);
            cold.transform.position = c3 + Vector3.up * 16f;
            cold.type = LightType.Point;
            cold.color = new Color(0.55f, 0.7f, 1f);
            cold.intensity = 160f;
            cold.range = 60f;
            cold.shadows = LightShadows.Soft;
            var violet = new GameObject("ArenaPresence").AddComponent<Light>();
            violet.transform.SetParent(root, false);
            violet.transform.position = c3 + new Vector3(0f, 3f, 30f);
            violet.type = LightType.Point;
            violet.color = new Color(0.45f, 0.3f, 0.85f);
            violet.intensity = 25f;
            violet.range = 30f;
            violet.shadows = LightShadows.None;
            var dust = new GameObject("ArenaSnowDust");
            dust.transform.SetParent(root, false);
            dust.transform.position = c3 + Vector3.up * 6f;
            var fd = dust.AddComponent<FloatingDust>();
            var so = new SerializedObject(fd);
            var box = so.FindProperty("boxSize"); if (box != null) box.vector3Value = new Vector3(ArenaR * 2f, 12f, ArenaR * 2f);
            var col = so.FindProperty("colour"); if (col != null) col.colorValue = new Color(0.75f, 0.85f, 1f, 0.25f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------------
        // Pines, rocks, fog
        // ---------------------------------------------------------------------

        static void FrozenPinesAndRocks(Transform parent)
        {
            var root = new GameObject("PinesAndRocks").transform;
            root.SetParent(parent);
            var meshes = new Mesh[8];
            for (int i = 0; i < meshes.Length; i++) meshes[i] = PineMesh(i);
            var mats = new[] { PineBarkMat, PineNeedleMat };

            // fewer trees the higher you go
            void Pines(int count, float z0, float z1, float xMax)
            {
                for (int tries = 0, placed = 0; tries < count * 30 && placed < count; tries++)
                {
                    float x = R(-xMax, xMax), z = R(z0, z1);
                    if (RoadDistance(x, z) < 3f || !Free(x, z, 3f) || Slope(x, z) > 32f) continue;
                    placed++;
                    Claim(x, z, 3f);
                    var go = new GameObject("Pine", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(root);
                    float s = R(0.55f, 1.25f);
                    go.transform.SetPositionAndRotation(OnGround(x, z, -0.3f), Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-4f, 4f)));
                    go.transform.localScale = new Vector3(s * R(0.85f, 1.15f), s, s * R(0.85f, 1.15f));
                    go.GetComponent<MeshFilter>().sharedMesh = meshes[(int)R(0f, 7.99f)];
                    go.GetComponent<MeshRenderer>().sharedMaterials = mats;
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 2f, 0f);
                    cap.height = 4f;
                    cap.radius = 0.35f;
                }
            }
            Pines(55, -160f, -30f, 190f);
            Pines(12, -30f, 104f, 200f);
            Pines(4, 104f, 165f, 200f);

            // rocks: scattered below, big ones on the ledges above, boulders at the summit's edge
            void Rocks(int count, float z0, float z1, float xMax, float s0, float s1)
            {
                for (int tries = 0, placed = 0; tries < count * 30 && placed < count; tries++)
                {
                    float x = R(-xMax, xMax), z = R(z0, z1);
                    if (RoadDistance(x, z) < 2f || !Free(x, z, 2.5f)) continue;
                    placed++;
                    Claim(x, z, 2.5f);
                    PlaceRock(root, x, z, R(s0, s1), RockMat);
                }
            }
            Rocks(45, -160f, -30f, 195f, 1f, 3.5f);
            Rocks(25, -30f, 104f, 200f, 1f, 3f);
            Rocks(30, 104f, 290f, 200f, 2.5f, 6f);
            for (int i = 0; i < 18; i++)
            {
                float a = R(0f, 360f);
                if (Mathf.Abs(Mathf.DeltaAngle(a, _arenaEntranceDeg)) < 20f) continue;
                var d = Quaternion.Euler(0f, -a, 0f) * Vector3.right;
                var p = new Vector2(ArenaC.x + d.x * R(ArenaPlateauR - 2f, ArenaPlateauR + 6f), ArenaC.y + d.z * R(ArenaPlateauR - 2f, ArenaPlateauR + 6f));
                PlaceRock(root, p.x, p.y, R(3f, 7f), RockMat);
            }
        }

        static void FrozenFog(Transform parent)
        {
            // thick fog below the summit, thinner fog in the low ground at the foot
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
            Mist("FogUnderSummit", new Vector3(0f, 78f, 215f), new Vector3(400f, 22f, 200f), new Color(0.62f, 0.68f, 0.8f, 0.3f), 110, new Vector2(30f, 60f));
            Mist("FogCliffs", new Vector3(0f, 58f, 130f), new Vector3(420f, 18f, 60f), new Color(0.58f, 0.64f, 0.78f, 0.22f), 60, new Vector2(24f, 44f));
            Mist("FogLowland", new Vector3(0f, 6f, -120f), new Vector3(460f, 10f, 150f), new Color(0.55f, 0.6f, 0.74f, 0.14f), 60, new Vector2(20f, 40f));
        }
    }
}
