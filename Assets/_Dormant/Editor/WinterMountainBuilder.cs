using System.Collections.Generic;
using System.IO;
using Dormant.Audio;
using Dormant.UI;
using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Winter Mountain > Build.
    /// A snowy night map: a caravan camp in the valley under a mountain, a road that winds around the mountain
    /// to a dark cave at its summit, and a black shadow mountain on the far side.
    /// Layout (metres, +Z = north): main camp (0,-85), two smaller camps either side, the mountain centred on (0,110),
    /// the road spirals up from its south foot and ends on a ledge on the north-east face; the cave runs into the summit.
    /// The shadow mountain stands north-east at (150,235), facing the cave mouth.
    /// </summary>
    public static partial class WinterMountainBuilder
    {
        const string ScenePath = "Assets/_Dormant/Scenes/WinterMountain.unity";
        const string EnvDir = "Assets/_Dormant/Environment";
        const string SrcDir = EnvDir + "/Textures/Source";
        const string Dir = EnvDir + "/WinterMountain";
        const string TexDir = Dir + "/Textures";
        const string MatDir = Dir + "/Materials";
        const string LayerDir = Dir + "/Layers";
        const string MeshDir = Dir + "/Meshes";
        const string TerrainAsset = Dir + "/WinterMountain_Terrain.asset";
        const string PostProfile = "Assets/SourceFiles/Settings/Postprocessing Profile.asset";
        const string ShotDir = "MapShots";

        const float WorldX = 480f, WorldY = 220f, WorldZ = 520f;
        const float OriginX = -240f, OriginZ = -200f, BaseY = -4f;
        const int HeightRes = 513, SplatRes = 512;

        // the mountain with the road and the cave
        static readonly Vector2 Peak = new Vector2(0f, 110f);
        const float PeakR = 180f, PeakH = 220f, PeakExp = 1.6f;
        const float SummitY = 72f;                 // the summit is cut flat at this height: a broad expanse with the cave's rock and the temple
        // the shadow mountain on the far side
        static readonly Vector2 ShadowPeak = new Vector2(190f, 290f);
        const float ShadowR = 0f, ShadowH = 150f;      // (no separate shadow peak any more)
        // the temple stands on a rock table in front of it, reached by a great stair
        static readonly Vector2 TemplePos = Peak + new Vector2(0f, 40f);       // on the summit's far (north) side, away from the spawn
        static Vector2 TempleDir = Vector2.down;                               // its front faces where the road arrives (set with the road)
        const float TempleTopR = 44f, TempleTopH = SummitY + 2f, TempleSkirt = 6f;
        const float StairRise = 0.45f, StairRun = 0.55f, StairWidth = 4.5f;
        static Vector2 _stairFoot;
        static float _stairFootY;
        // the battlefield between the camps and the mountain
        const float BattleMinZ = -2000f, BattleMaxZ = -1990f, BattleHalfX = 0f;   // (the open fight area is gone: the fight happened at the resting place)
        static readonly List<Vector4> Craters = new List<Vector4>();
        // the road
        const float RoadHalf = 3.6f, RoadFall = 6f, TrailHalf = 2.2f;
        const float RoadStartDeg = -90f, RoadEndDeg = 300f;    // starts at the south foot, a little over one turn anticlockwise, reaches the summit on its south-east side
        const float CaveTopHeight = 70f;
        // the camps
        static readonly Vector2 CampMain = new Vector2(0f, -122f);
        static readonly Vector2 CampWest = new Vector2(-96f, -106f);
        static readonly Vector2 CampEast = new Vector2(96f, -128f);

        class Road { public List<Vector3> Pts = new List<Vector3>(); public float Half; }
        static readonly List<Road> Roads = new List<Road>();
        static Vector3 _roadEnd;          // where the road reaches the summit
        static Vector3 _caveMouth;        // ledge in front of the cave (x, floor height, z), beside the lower road
        static Vector2 _caveIn;           // unit direction from the ledge into the mountain
        const float CaveLen = 34f, CaveHalfW = 5f, ChamberR = 20f, CaveRoof = 9f, ChamberRoof = 22f;
        const float MassifH = 80f;                     // the cave's rock outcrop rises this far above its sunken foot (8 m under the cave floor)
        const float CaveFloorH = 6f;                    // the summit's jagged rock rises this far above its foot (3 m under the cave floor)
        const float SummitH = 30f;                     // the flat top stands this far above the cave floor (minus 3)
        static float SummitTop => CaveTopHeight - 3f + SummitH;

        // final world heights on the heightmap grid, and the distance to the nearest road per cell
        static float[,] _h;
        static float[,] _roadDist;

        static System.Random _rnd;
        static float R(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);

        static readonly List<Vector3> Taken = new List<Vector3>();
        static void Claim(float x, float z, float r) => Taken.Add(new Vector3(x, z, r));
        static bool Free(float x, float z, float r)
        {
            foreach (var t in Taken)
            {
                float d = r + t.z;
                if ((x - t.x) * (x - t.x) + (z - t.y) * (z - t.y) < d * d) return false;
            }
            return true;
        }

        [MenuItem("Dormant/Winter Mountain/Open")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; return; }
            if (!File.Exists(ScenePath)) { Debug.LogWarning("[Dormant] Winter Mountain is not built yet: Dormant > Winter Mountain > Build."); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Dormant/Winter Mountain/Build Old Caravan Map")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; Debug.LogWarning("[Dormant] Stopped Play mode. Build again."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            _rnd = new System.Random(11);
            Taken.Clear();
            EnsureFolders();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                EditorUtility.DisplayProgressBar("Winter Mountain", "Road", 0.05f);
                BuildCraters();
                BuildRoads();
                Claim(CampMain.x, CampMain.y, 25f);

                EditorUtility.DisplayProgressBar("Winter Mountain", "Heights", 0.15f);
                ComputeHeights();

                EditorUtility.DisplayProgressBar("Winter Mountain", "Textures", 0.3f);
                var snow = Layer("Snow", PHTex(TexSet("snow_02", "diff")), PHTex(TexSet("snow_02", "nor_gl"), normal: true), 6f, 0.3f, new Color(0.96f, 0.98f, 1.04f));
                var rock = Layer("Rock", PHTex(TexSet("rock_face_03", "diff")), PHTex(TexSet("rock_face_03", "nor_gl"), normal: true), 12f, 0.15f, new Color(0.6f, 0.66f, 0.82f));
                var road = Layer("Trampled", PHTex(TexSet("rocky_trail", "diff")), PHTex(TexSet("rocky_trail", "nor_gl"), normal: true), 5f, 0.1f, new Color(0.58f, 0.6f, 0.7f));
                var shadow = Layer("ShadowRock", PHTex(TexSet("dark_rock", "diff")), PHTex(TexSet("dark_rock", "nor_gl"), normal: true), 10f, 0.4f, new Color(0.2f, 0.17f, 0.27f));

                EditorUtility.DisplayProgressBar("Winter Mountain", "Terrain", 0.4f);
                var mud = Layer("BattleMud", PHTex(TexSet("rocky_trail", "diff")), PHTex(TexSet("rocky_trail", "nor_gl"), normal: true), 4f, 0.25f, new Color(0.42f, 0.38f, 0.38f));
                BuildTerrain(new[] { snow, rock, road, shadow, mud });

                EditorUtility.DisplayProgressBar("Winter Mountain", "Camps", 0.55f);
                var level = new GameObject("Level_WinterMountain").transform;
                BuildCamp(level, "RestingPlace", CampMain, 3, 1, true, "WinterCamp", "The Resting Place");
                BuildRestingPlaceStory(level);

                EditorUtility.DisplayProgressBar("Winter Mountain", "Road, cave, shadow peak", 0.7f);
                BuildRoadProps(level);
                BuildCave(level);
                BuildShadowMountain(level);
                BuildPines(level);
                BuildBoulders(level);
                BuildAreaTitles(level);

                EditorUtility.DisplayProgressBar("Winter Mountain", "Lighting, player, systems", 0.85f);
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
            }
            Debug.Log("[Dormant] Winter Mountain built: " + ScenePath + ". Spawn at the caravan camp; follow the torches up the mountain road to the summit cave.");
        }

        // ---------------------------------------------------------------------
        // Heights
        // ---------------------------------------------------------------------

        static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));
        static float Noise(float x, float z, float f, float seed) => Mathf.PerlinNoise((x + seed) * f, (z + seed) * f) - 0.5f;
        static float Ridged(float x, float z, float f, float seed)
        {
            float n = 1f - Mathf.Abs(Mathf.PerlinNoise((x + seed) * f, (z + seed) * f) * 2f - 1f);
            return n * n;
        }

        static float MainProfile(float d) => d >= PeakR ? 0f : PeakH * Mathf.Pow(1f - d / PeakR, PeakExp);
        static float MainRadiusAt(float h) => PeakR * (1f - Mathf.Pow(Mathf.Clamp01(h / PeakH), 1f / PeakExp));

        /// <summary>The land before the road and the cave are cut into it.</summary>
        static float Natural(float x, float z)
        {
            if (_frozen) return _summitMap ? SummitNatural(x, z) : FrozenNatural(x, z);
            float valley = 0.6f + Noise(x, z, 0.03f, 11f) * 2.2f + Noise(x, z, 0.11f, 37f) * 0.5f;

            float dm = Vector2.Distance(new Vector2(x, z), Peak);
            float m = MainProfile(dm);
            float face = Smooth(PeakR, PeakR * 0.4f, dm) * Smooth(MainRadiusAt(SummitY) - 2f, MainRadiusAt(SummitY) + 14f, dm);
            m += (Ridged(x, z, 0.03f, 5f) - 0.35f) * 6f * face + Noise(x, z, 0.08f, 17f) * 2.5f * face;
            m = Mathf.Min(m, SummitY);       // the flat summit

            // the shadow mountain: a steeper, jagged black peak
            float ds = Vector2.Distance(new Vector2(x, z), ShadowPeak);
            float s = 0f;
            if (ds < ShadowR)
            {
                float k = 1f - ds / ShadowR;
                s = ShadowH * Mathf.Pow(k, 2.1f) + (Ridged(x, z, 0.06f, 71f) - 0.3f) * 22f * Mathf.Sin(k * Mathf.PI);
                s += Ridged(x, z, 0.16f, 13f) * 5f * k;
            }

            float h = Mathf.Max(valley + m, valley + s);

            // the temple's rock table: flat on top, falling away in rough cliffs
            float dt = Vector2.Distance(new Vector2(x, z), TemplePos);
            if (dt < TempleTopR + TempleSkirt + 2f)
            {
                float table = TempleTopH * (1f - Smooth(TempleTopR, TempleTopR + TempleSkirt, dt + Noise(x, z, 0.15f, 61f) * 4f));
                h = Mathf.Max(h, table);
            }
            if (dt < TempleTopR + 20f && h > TempleTopH)
            {
                // rising ground behind the temple is cut back in a rough bowl, so nothing comes up through its floor
                float w = Smooth(TempleTopR - 2f, TempleTopR + 18f, dt + Noise(x, z, 0.12f, 63f) * 5f);
                h = Mathf.Lerp(TempleTopH, h, w);
            }
            h -= CraterDepth(x, z);

            // the map ends in mountain walls on the east, west and south
            float edge = Mathf.Max(Smooth(200f, 236f, Mathf.Abs(x)), Mathf.Max(Smooth(-150f, -192f, z), Smooth(298f, 318f, z)));
            return h + edge * (55f + Noise(x, z, 0.03f, 91f) * 30f);
        }

        static void BuildCraters()
        {
            Craters.Clear();
            return;       // the fight area is plain snow now; craters kept as an option
            var rnd = new System.Random(77);
            int tries = 0;
            while (Craters.Count < 30 && tries++ < 400)
            {
                float x = (float)rnd.NextDouble() * 2f * BattleHalfX - BattleHalfX;
                float z = BattleMinZ + 6f + (float)rnd.NextDouble() * (BattleMaxZ - BattleMinZ - 10f);
                if (Mathf.Abs(x) < 8f) continue;                                   // the road runs through at x = 0
                float r = 2.5f + (float)rnd.NextDouble() * 4f;
                bool clash = false;
                foreach (var c in Craters) if (Vector2.Distance(new Vector2(c.x, c.y), new Vector2(x, z)) < c.z + r + 2f) clash = true;
                if (clash) continue;
                Craters.Add(new Vector4(x, z, r, 0.6f + (float)rnd.NextDouble() * 1.1f));
            }
        }

        /// <summary>Shell and boulder craters on the battlefield: a dip with a raised lip.</summary>
        static float CraterDepth(float x, float z)
        {
            if (z < BattleMinZ - 10f || z > BattleMaxZ + 10f) return 0f;
            float d = 0f;
            foreach (var c in Craters)
            {
                float dist = Vector2.Distance(new Vector2(x, z), new Vector2(c.x, c.y));
                if (dist > c.z * 1.8f) continue;
                d += c.w * (1f - Smooth(0f, c.z, dist)) - c.w * 0.35f * Mathf.Exp(-Mathf.Pow((dist - c.z) / (0.35f * c.z), 2f));
            }
            return d;
        }

        static float BattleWeight(float x, float z)
        {
            float inX = 1f - Smooth(BattleHalfX - 15f, BattleHalfX + 5f, Mathf.Abs(x));
            float inZ = Smooth(BattleMinZ - 6f, BattleMinZ + 8f, z) * (1f - Smooth(BattleMaxZ - 8f, BattleMaxZ + 6f, z));
            return inX * inZ;
        }

        static bool InBattlefield(float x, float z, float margin = 0f) =>
            Mathf.Abs(x) < BattleHalfX + margin && z > BattleMinZ - margin && z < BattleMaxZ + margin;

        static bool NearTemple(float x, float z, float margin) =>
            Vector2.Distance(new Vector2(x, z), TemplePos) < TempleTopR + TempleSkirt + margin || StairDistance(x, z) < margin;

        static float StairDistance(float x, float z)
        {
            var edge = TemplePos + TempleDir * TempleTopR;
            var ab = _stairFoot - edge;
            var p = new Vector2(x, z) - edge;
            float t = Mathf.Clamp01(Vector2.Dot(p, ab) / Mathf.Max(1e-3f, ab.sqrMagnitude));
            return (p - ab * t).magnitude - StairWidth * 0.5f;
        }

        /// <summary>World height at a point (bilinear on the final heightmap). Valid after ComputeHeights.</summary>
        public static float Height(float x, float z)
        {
            float fx = Mathf.Clamp((x - OriginX) / WorldX * (HeightRes - 1), 0f, HeightRes - 1.001f);
            float fz = Mathf.Clamp((z - OriginZ) / WorldZ * (HeightRes - 1), 0f, HeightRes - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            float a = Mathf.Lerp(_h[iz, ix], _h[iz, ix + 1], tx);
            float b = Mathf.Lerp(_h[iz + 1, ix], _h[iz + 1, ix + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        static float RoadDistance(float x, float z)
        {
            int ix = Mathf.Clamp(Mathf.RoundToInt((x - OriginX) / WorldX * (HeightRes - 1)), 0, HeightRes - 1);
            int iz = Mathf.Clamp(Mathf.RoundToInt((z - OriginZ) / WorldZ * (HeightRes - 1)), 0, HeightRes - 1);
            return _roadDist[iz, ix];
        }

        static float Slope(float x, float z)
        {
            float dx = (Height(x + 1.5f, z) - Height(x - 1.5f, z)) / 3f;
            float dz = (Height(x, z + 1.5f) - Height(x, z - 1.5f)) / 3f;
            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
        }

        static Vector3 OnGround(float x, float z, float up = 0f) => new Vector3(x, Height(x, z) + up, z);

        // ---------------------------------------------------------------------
        // Road: a constant-grade spiral around the mountain, from the camp to the cave ledge
        // ---------------------------------------------------------------------

        static void BuildRoads()
        {
            Roads.Clear();

            // find the grade that brings the spiral exactly to the cave ledge height
            float lo = 0.01f, hi = 0.5f;
            for (int i = 0; i < 40; i++)
            {
                float g = (lo + hi) * 0.5f;
                if (Spiral(g, null) > SummitY) hi = g; else lo = g;
            }
            var spiral = new List<Vector3>();
            Spiral((lo + hi) * 0.5f, spiral);

            var main = new Road { Half = RoadHalf };
            // straight in from the resting place to the foot of the mountain
            var foot = spiral[0];
            for (float z = CampMain.y + 12f; z < foot.z - 4f; z += 4f)
                main.Pts.Add(new Vector3(0f, Natural(0f, z), z));
            int straight = main.Pts.Count;
            main.Pts.AddRange(spiral);
            // smooth the join between the straight and the spiral
            for (int pass = 0; pass < 3; pass++)
                for (int i = 1; i < main.Pts.Count - 1; i++)
                {
                    var p = main.Pts[i];
                    p.y = (main.Pts[i - 1].y + p.y * 2f + main.Pts[i + 1].y) * 0.25f;
                    main.Pts[i] = p;
                }
            // the Empire widened the lower road; above, it is still the narrow, ancient pilgrims' path
            int split = main.Pts.FindIndex(p => p.y > SummitY * 0.55f);
            if (split < straight + 2) split = main.Pts.Count / 2;
            var upper = new Road { Half = TrailHalf + 0.3f };
            upper.Pts.AddRange(main.Pts.GetRange(split, main.Pts.Count - split));
            main.Pts.RemoveRange(split + 1, main.Pts.Count - split - 1);
            Roads.Add(main);
            Roads.Add(upper);
            _roadEnd = upper.Pts[upper.Pts.Count - 1];
            TempleDir = (Peak - TemplePos).normalized;          // the temple faces across the summit, towards the cave's rock

            // the cave: the road ends on the summit at the foot of a great jagged rock, and the cave opens into it
            var e2 = new Vector2(_roadEnd.x, _roadEnd.z);
            _caveIn = (Peak - e2).normalized;
            var m2 = e2 + _caveIn * (RoadHalf + 3f);
            _caveMouth = new Vector3(m2.x, SummitY, m2.y);
            Debug.Log($"[Dormant] cave mouth {_caveMouth}, outcrop centre {m2 + _caveIn * CaveLen}, road end {_roadEnd}");

            // the temple stair: from the edge of the rock table straight down towards the valley
            var edgeP = TemplePos + TempleDir * (TempleTopR + TempleSkirt + 1f);
            float groundGuess = Natural(edgeP.x, edgeP.y);
            for (int k = 0; k < 3; k++)
            {
                int steps = Mathf.CeilToInt((TempleTopH - groundGuess) / StairRise);
                float run = steps * StairRun;
                _stairFoot = TemplePos + TempleDir * (TempleTopR + run);
                groundGuess = Natural(_stairFoot.x, _stairFoot.y);
            }
            _stairFootY = groundGuess;

        }


        static Road Trail(Vector2 a, Vector2 b)
        {
            var road = new Road { Half = TrailHalf };
            int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(a, b) / 4f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)n);
                p.x += Mathf.Sin(i / (float)n * Mathf.PI) * 6f;      // a gentle bend
                road.Pts.Add(new Vector3(p.x, Natural(p.x, p.y), p.y));
            }
            return road;
        }

        /// <summary>Integrates dh/dθ = grade * r(h) and returns the end height. Fills pts every 2 degrees when given.</summary>
        static float Spiral(float grade, List<Vector3> pts)
        {
            const float stepDeg = 0.5f;
            float h = 0.3f, step = stepDeg * Mathf.Deg2Rad;
            int i = 0;
            for (float a = RoadStartDeg; a <= RoadEndDeg + 0.001f; a += stepDeg, i++)
            {
                float r = MainRadiusAt(h);
                if (pts != null && (i % 4 == 0 || a + stepDeg > RoadEndDeg + 0.001f))
                {
                    float rad = a * Mathf.Deg2Rad;
                    pts.Add(new Vector3(Peak.x + Mathf.Cos(rad) * r, h + 0.6f, Peak.y + Mathf.Sin(rad) * r));
                }
                h += grade * r * step;
            }
            return h;
        }

        static void ComputeHeights()
        {
            _h = new float[HeightRes, HeightRes];
            _roadDist = new float[HeightRes, HeightRes];
            var roadH = new float[HeightRes, HeightRes];
            var roadHalf = new float[HeightRes, HeightRes];
            float cellX = WorldX / (HeightRes - 1), cellZ = WorldZ / (HeightRes - 1);

            for (int zi = 0; zi < HeightRes; zi++)
                for (int xi = 0; xi < HeightRes; xi++)
                {
                    _h[zi, xi] = Natural(OriginX + xi * cellX, OriginZ + zi * cellZ);
                    _roadDist[zi, xi] = 1e6f;
                }

            // camps sit on flat ground
            if (_frozen) FrozenShapeEarly();
            else
                foreach (var c in new[] { CampMain })
                {
                    float ch = Natural(c.x, c.y);
                    FlattenCircle(c, 16f, 9f, ch);
                }

            // nearest road segment per cell
            foreach (var road in Roads)
                for (int s = 0; s < road.Pts.Count - 1; s++)
                {
                    var a = road.Pts[s];
                    var b = road.Pts[s + 1];
                    float reach = road.Half + RoadFall + 1f;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach - OriginX) / cellX));
                    int x1 = Mathf.Min(HeightRes - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach - OriginX) / cellX));
                    int z0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, b.z) - reach - OriginZ) / cellZ));
                    int z1 = Mathf.Min(HeightRes - 1, Mathf.CeilToInt((Mathf.Max(a.z, b.z) + reach - OriginZ) / cellZ));
                    var ab = new Vector2(b.x - a.x, b.z - a.z);
                    float len2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
                    for (int zi = z0; zi <= z1; zi++)
                        for (int xi = x0; xi <= x1; xi++)
                        {
                            var p = new Vector2(OriginX + xi * cellX - a.x, OriginZ + zi * cellZ - a.z);
                            float t = Mathf.Clamp01(Vector2.Dot(p, ab) / len2);
                            float d = (p - ab * t).magnitude;
                            // compare by distance beyond the road edge so the main road wins over a trail at the junction
                            if (d - road.Half < _roadDist[zi, xi] - roadHalf[zi, xi])
                            {
                                _roadDist[zi, xi] = d;
                                roadHalf[zi, xi] = road.Half;
                                roadH[zi, xi] = Mathf.Lerp(a.y, b.y, t);
                            }
                        }
                }
            for (int zi = 0; zi < HeightRes; zi++)
                for (int xi = 0; xi < HeightRes; xi++)
                {
                    if (_roadDist[zi, xi] > 1e5f) continue;
                    float half = roadHalf[zi, xi];
                    float w = 1f - Smooth(half, half + RoadFall, _roadDist[zi, xi]);
                    _h[zi, xi] = Mathf.Lerp(_h[zi, xi], roadH[zi, xi], w);
                    _roadDist[zi, xi] -= half;     // from here on: distance beyond the road edge
                }

            if (_frozen) { FrozenShapeLate(); return; }

            // ledge in front of the cave, the tunnel and the chamber, all at the ledge height
            var end = new Vector2(_caveMouth.x, _caveMouth.z);
            FlattenCircle(end - _caveIn * 2f, 9f, 4f, _caveMouth.y);
            FlattenBox(end, _caveIn, CaveLen, CaveHalfW + 0.8f, 1.2f, _caveMouth.y);
            FlattenCircle(end + _caveIn * CaveLen, ChamberR + 0.8f, 1.2f, _caveMouth.y);

            // cut the secret stair's notch into the table's cliff, so the steps sit in the rock instead of under it
            var sEdge = TemplePos + TempleDir * TempleTopR;
            float sRun = Vector2.Distance(sEdge, _stairFoot) + 2f;
            var sSide = new Vector2(TempleDir.y, -TempleDir.x);
            ForCells(sEdge + TempleDir * sRun * 0.5f, sRun * 0.5f + StairWidth + 3f, (zi, xi, p) =>
            {
                var q = p - sEdge;
                float along = Vector2.Dot(q, TempleDir), across = Mathf.Abs(Vector2.Dot(q, sSide));
                if (along < -1f || along > sRun || across > StairWidth * 0.5f + 2.5f) return;
                float stepTop = TempleTopH - Mathf.Max(0f, along) / StairRun * StairRise;
                float w = 1f - Smooth(StairWidth * 0.5f + 0.8f, StairWidth * 0.5f + 2.5f, across);
                _h[zi, xi] = Mathf.Lerp(_h[zi, xi], Mathf.Min(_h[zi, xi], stepTop - 0.1f), w);
            });

        }

        static void FlattenCircle(Vector2 c, float r, float fall, float height)
        {
            ForCells(c, r + fall, (zi, xi, p) =>
            {
                float w = 1f - Smooth(r, r + fall, Vector2.Distance(p, c));
                _h[zi, xi] = Mathf.Lerp(_h[zi, xi], height, w);
            });
        }

        static void FlattenBox(Vector2 start, Vector2 dir, float len, float half, float fall, float height)
        {
            var side = new Vector2(-dir.y, dir.x);
            ForCells(start + dir * len * 0.5f, len * 0.5f + half + fall + 2f, (zi, xi, p) =>
            {
                var q = p - start;
                float along = Vector2.Dot(q, dir), across = Mathf.Abs(Vector2.Dot(q, side));
                float outside = Mathf.Max(across - half, Mathf.Max(-along, along - len));
                float w = 1f - Smooth(0f, fall, outside);
                _h[zi, xi] = Mathf.Lerp(_h[zi, xi], height, w);
            });
        }

        static void ForCells(Vector2 c, float reach, System.Action<int, int, Vector2> f)
        {
            float cellX = WorldX / (HeightRes - 1), cellZ = WorldZ / (HeightRes - 1);
            int x0 = Mathf.Max(0, Mathf.FloorToInt((c.x - reach - OriginX) / cellX));
            int x1 = Mathf.Min(HeightRes - 1, Mathf.CeilToInt((c.x + reach - OriginX) / cellX));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((c.y - reach - OriginZ) / cellZ));
            int z1 = Mathf.Min(HeightRes - 1, Mathf.CeilToInt((c.y + reach - OriginZ) / cellZ));
            for (int zi = z0; zi <= z1; zi++)
                for (int xi = x0; xi <= x1; xi++)
                    f(zi, xi, new Vector2(OriginX + xi * cellX, OriginZ + zi * cellZ));
        }

        static bool InCave(float x, float z)
        {
            if (_frozen) return false;
            var end = new Vector2(_caveMouth.x, _caveMouth.z);
            var q = new Vector2(x, z) - end;
            var side = new Vector2(-_caveIn.y, _caveIn.x);
            float along = Vector2.Dot(q, _caveIn), across = Mathf.Abs(Vector2.Dot(q, side));
            if (along > 2f && along < CaveLen && across < CaveHalfW + 1f) return true;
            return Vector2.Distance(new Vector2(x, z), end + _caveIn * CaveLen) < ChamberR + 1f;
        }

        // ---------------------------------------------------------------------
        // Terrain
        // ---------------------------------------------------------------------

        static void BuildTerrain(TerrainLayer[] layers)
        {
            var data = new TerrainData { heightmapResolution = HeightRes, size = new Vector3(WorldX, WorldY, WorldZ) };
            var hm = new float[HeightRes, HeightRes];
            for (int zi = 0; zi < HeightRes; zi++)
                for (int xi = 0; xi < HeightRes; xi++)
                    hm[zi, xi] = Mathf.Clamp01((_h[zi, xi] - BaseY) / WorldY);
            data.SetHeights(0, 0, hm);
            // save the data as an asset before layers and alpha maps go on, or Unity drops the painted weights
            AssetDatabase.DeleteAsset(TerrainAsset);
            AssetDatabase.CreateAsset(data, TerrainAsset);

            data.terrainLayers = layers;
            data.alphamapResolution = SplatRes;
            var maps = new float[SplatRes, SplatRes, 5];
            for (int zi = 0; zi < SplatRes; zi++)
                for (int xi = 0; xi < SplatRes; xi++)
                {
                    float x = OriginX + (xi + 0.5f) / SplatRes * WorldX;
                    float z = OriginZ + (zi + 0.5f) / SplatRes * WorldZ;
                    float slope = Slope(x, z);
                    float rockW = Smooth(35f, 48f, slope);
                    if (InCave(x, z)) rockW = 1f;
                    float ds = Vector2.Distance(new Vector2(x, z), ShadowPeak);
                    float shadowW = Smooth(ShadowR * 1.05f, ShadowR * 0.7f, ds);
                    float dtab = Vector2.Distance(new Vector2(x, z), TemplePos);
                    float templeW = _frozen ? 0f : Mathf.Clamp01((1f - Smooth(TempleTopR + 16f, TempleTopR + 38f, dtab)) * (0.9f + 0.25f * Noise(x, z, 0.08f, 17f)));
                    float roadW = 1f - Smooth(-0.5f, 1.2f, RoadDistance(x, z));
                    float campD = _frozen ? 1e6f : Vector2.Distance(new Vector2(x, z), CampMain) - 4f;
                    roadW = Mathf.Max(roadW, (1f - Smooth(7f, 13f, campD)) * (0.65f + Noise(x, z, 0.3f, 3f)));

                    float wRoad = Mathf.Clamp01(roadW) * (1f - rockW);
                    // churned, trampled ground where the battle was fought, worst round the craters
                    float churn = Mathf.Clamp01(Noise(x, z, 0.06f, 404f) * 2.2f + 0.55f + CraterDepth(x, z) * 0.6f);
                    float wBattle = 0f;      // plain snow on the fight area
                    float wShadow = Mathf.Max(shadowW * (0.72f + 0.28f * rockW), templeW * 0.97f) * (1f - wRoad);
                    shadowW = Mathf.Max(shadowW, templeW);
                    float wRock = rockW * (1f - shadowW) * (1f - wRoad);
                    float wSnow = Mathf.Max(0f, 1f - wShadow - wRock - wRoad - wBattle);
                    float sum = wSnow + wRock + wRoad + wShadow + wBattle;
                    maps[zi, xi, 0] = wSnow / sum;
                    maps[zi, xi, 1] = wRock / sum;
                    maps[zi, xi, 2] = wRoad / sum;
                    maps[zi, xi, 3] = wShadow / sum;
                    maps[zi, xi, 4] = wBattle / sum;
                }
            data.SetAlphamaps(0, 0, maps);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain_WinterMountain";
            go.transform.position = new Vector3(OriginX, BaseY, OriginZ);
            go.isStatic = true;
            var t = go.GetComponent<Terrain>();
            t.heightmapPixelError = 3f;
            t.basemapDistance = 400f;
        }

        // ---------------------------------------------------------------------
        // Camps: covered wagons around a fire, tents, crates, the caravan's chained line of stakes
        // ---------------------------------------------------------------------

        static void BuildCamp(Transform parent, string name, Vector2 c, int wagons, int tents, bool main, string fireId, string fireName)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent);
            root.position = OnGround(c.x, c.y);
            float fireScale = main ? 1.3f : 1f;
            BuildFire(root, c, fireId, fireName, fireScale);

            // the wagons close a ring round the fire (a wagon fort), nose to tail, the gap facing the road north
            float ringR = main ? 12.5f : 9f;
            float gapDeg = 60f, span = 360f - gapDeg;
            for (int i = 0; i < wagons; i++)
            {
                float deg = 90f + gapDeg * 0.5f + span * (i + 0.5f) / wagons;
                float a = deg * Mathf.Deg2Rad;
                var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var p = c + radial * ringR;
                float yaw = Mathf.Atan2(-radial.y, radial.x) * Mathf.Rad2Deg + R(-4f, 4f);   // along the ring
                var wagon = Wagon(root, p, yaw, lit: main ? i % 2 == 0 : i == 0, seed: i);
                // supplies against the outside of each wagon
                var outside = c + radial * (ringR + 2.4f);
                var rot = Quaternion.Euler(0f, yaw, 0f);
                if (i % 2 == 0)
                {
                    PlaceModel("wooden_crate_02", root, OnGround(outside.x, outside.y), rot, 1.35f, ModelSurface("wooden_crate_02", 0.55f));
                    PlaceModel("wooden_crate_01", root, OnGround(outside.x, outside.y, 0.6f), rot * Quaternion.Euler(0f, R(-15f, 15f), 0f), 1.2f, ModelSurface("wooden_crate_01", 0.55f));
                }
                else
                {
                    var side = new Vector2(-radial.y, radial.x);
                    for (int k = 0; k < 2; k++)
                    {
                        var bp = outside + side * (k - 0.5f) * 0.9f;
                        PlaceModel("wooden_bucket_01", root, OnGround(bp.x, bp.y), Quaternion.Euler(0f, R(0f, 360f), 0f), 1.25f, ModelSurface("wooden_bucket_01", 0.4f));
                    }
                }
            }

            // tents in a row behind the ring, doors towards the fire
            for (int i = 0; i < tents; i++)
            {
                float deg = 270f + (i - (tents - 1) * 0.5f) * (main ? 26f : 32f);
                float a = deg * Mathf.Deg2Rad;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (ringR + 7f);
                Tent(root, p, -deg + 90f);
            }

            // seats round the fire: stools, a stump with an axe, a fallen trunk
            float seatR = fireScale * 2.6f;
            var stool = ModelSurface("folding_wooden_stool", 0.4f);
            for (int i = 0; i < (main ? 4 : 2); i++)
            {
                float a = (200f + i * 45f) * Mathf.Deg2Rad;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * seatR;
                PlaceModel("folding_wooden_stool", root, OnGround(p.x, p.y), Quaternion.LookRotation(new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a))), 1.15f, stool);
            }
            {
                float a = 35f * Mathf.Deg2Rad;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (seatR + 0.6f);
                PlaceModel("tree_stump_01", root, OnGround(p.x, p.y, -0.05f), Quaternion.Euler(0f, R(0f, 360f), 0f), 0.55f, ModelSurface("tree_stump_01", 0.55f));
                PlaceModel("hatchet", root, OnGround(p.x, p.y, 0.3f), Quaternion.Euler(R(-25f, -10f), R(0f, 360f), 0f), 1.7f, ModelSurface("hatchet", 0.2f), collider: false);
            }
            if (main)
            {
                float a = 140f * Mathf.Deg2Rad;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (seatR + 0.4f);
                PlaceModel("dead_tree_trunk", root, OnGround(p.x, p.y, 0.1f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f), 1.1f,
                    ModelSurface("dead_tree_trunk", 0.6f, new Color(0.75f, 0.7f, 0.68f)));
                ChainLine(root, c + new Vector2(-ringR - 6f, -4f), c + new Vector2(-ringR - 1f, -ringR - 3f));
            }
        }

        static void BuildFire(Transform parent, Vector2 c, string id, string displayName, float scale)
        {
            var root = new GameObject("Campfire").transform;
            root.SetParent(parent);
            root.position = OnGround(c.x, c.y);

            PlaceModel("stone_fire_pit", root, root.position + Vector3.up * 0.12f * scale, Quaternion.Euler(0f, R(0f, 360f), 0f), 0.85f * scale,
                ModelSurface("stone_fire_pit", 0.25f), collider: false);

            // logs stacked in a cone, charred at the bottom
            var bark = PineBarkMat;
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f * 360f + R(-12f, 12f)) * Mathf.Deg2Rad;
                var outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var axis = (-outDir * 0.75f + Vector3.up).normalized;
                var log = Prim(PrimitiveType.Cylinder, "Log", root, root.position + outDir * 0.38f * scale + axis * 0.32f * scale + Vector3.up * 0.05f,
                    new Vector3(0.13f, 0.38f, 0.13f) * scale, bark);
                log.transform.up = axis;
                Object.DestroyImmediate(log.GetComponent<Collider>());
            }
            var coals = Prim(PrimitiveType.Sphere, "Coals", root, root.position + Vector3.up * 0.06f, new Vector3(0.6f, 0.08f, 0.6f) * scale,
                Mat("Coals", new Color(0.08f, 0.05f, 0.04f), null, 1f, 0.2f, new Color(1.3f, 0.28f, 0.03f)));
            Object.DestroyImmediate(coals.GetComponent<Collider>());

            // a cooking pot at the edge
            PlaceModel("pot_enamel_01", root, root.position + new Vector3(0.75f, 0.12f, -0.35f) * scale, Quaternion.Euler(0f, R(0f, 360f), 0f), 1.6f * scale,
                ModelSurface("pot_enamel_01", 0f), collider: false);

            var fx = new GameObject("Fire");
            fx.transform.SetParent(root, false);
            fx.transform.position = root.position + Vector3.up * 0.12f * scale;
            fx.AddComponent<CampfireFX>().Configure(scale, true);

            var lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.position = root.position + Vector3.up * 1.2f * scale;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.24f);
            light.intensity = 7f * scale;
            light.range = 18f * scale;
            light.shadows = scale > 1.2f ? LightShadows.Soft : LightShadows.None;
            AddFlicker(lightGo, light.intensity);

            var fire = root.gameObject.AddComponent<Campfire>();
            fire.Configure(id, displayName);
        }

        static void AddFlicker(GameObject go, float intensity)
        {
            var flick = go.AddComponent<LightFlicker>();
            var so = new SerializedObject(flick);
            var p = so.FindProperty("baseIntensity");
            if (p != null) p.floatValue = intensity;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Wagon(Transform parent, Vector2 p, float yaw, bool lit, int seed = 0)
        {
            var wood = WoodMat;
            var canvas = CanvasMat(lit);
            var iron = Mat("Iron", new Color(0.12f, 0.12f, 0.13f), null, 1f, 0.5f, null);

            var root = new GameObject("CoveredWagon").transform;
            root.SetParent(parent);
            float y = Mathf.Min(Height(p.x, p.y), Mathf.Min(Height(p.x + 2f, p.y), Height(p.x - 2f, p.y)));
            root.SetPositionAndRotation(new Vector3(p.x, y, p.y), Quaternion.Euler(0f, yaw, 0f));

            Local(PrimitiveType.Cube, "Bed", root, new Vector3(0f, 1.0f, 0f), new Vector3(2.1f, 0.5f, 4.4f), Quaternion.identity, wood);
            Local(PrimitiveType.Cube, "SideBoardL", root, new Vector3(-1.02f, 1.35f, 0f), new Vector3(0.08f, 0.35f, 4.3f), Quaternion.identity, wood);
            Local(PrimitiveType.Cube, "SideBoardR", root, new Vector3(1.02f, 1.35f, 0f), new Vector3(0.08f, 0.35f, 4.3f), Quaternion.identity, wood);
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1.15f : 1.15f, sz = i < 2 ? -1.5f : 1.5f;
                SpokedWheel(root, new Vector3(sx, 0.62f, sz), 0.62f, wood, iron, i * 13f + seed * 7f);
            }
            // under-frame, driver's bench and footboard, stakes along the sides
            Local(PrimitiveType.Cube, "Frame", root, new Vector3(0f, 0.72f, 0f), new Vector3(0.22f, 0.14f, 4.2f), Quaternion.identity, wood);
            Local(PrimitiveType.Cube, "Bench", root, new Vector3(0f, 1.75f, 2.45f), new Vector3(1.9f, 0.12f, 0.45f), Quaternion.identity, wood);
            Local(PrimitiveType.Cube, "BenchBack", root, new Vector3(0f, 2.0f, 2.24f), new Vector3(1.9f, 0.4f, 0.08f), Quaternion.Euler(-12f, 0f, 0f), wood);
            Local(PrimitiveType.Cube, "Footboard", root, new Vector3(0f, 1.3f, 2.75f), new Vector3(1.9f, 0.08f, 0.5f), Quaternion.Euler(25f, 0f, 0f), wood);
            foreach (float sx in new[] { -1.08f, 1.08f })
                for (int k = 0; k < 4; k++)
                    Local(PrimitiveType.Cube, "Stake", root, new Vector3(sx, 1.4f, -1.8f + k * 1.2f), new Vector3(0.1f, 0.5f, 0.1f), Quaternion.identity, wood);
            Local(PrimitiveType.Cylinder, "Axle", root, new Vector3(0f, 0.62f, -1.5f), new Vector3(0.12f, 1.2f, 0.12f), Quaternion.Euler(0f, 0f, 90f), wood);
            Local(PrimitiveType.Cylinder, "Axle", root, new Vector3(0f, 0.62f, 1.5f), new Vector3(0.12f, 1.2f, 0.12f), Quaternion.Euler(0f, 0f, 90f), wood);
            var tongue = Local(PrimitiveType.Cube, "Tongue", root, new Vector3(0f, 0.75f, 3.3f), new Vector3(0.16f, 0.16f, 2.4f), Quaternion.Euler(-8f, 0f, 0f), wood);
            Object.DestroyImmediate(tongue.GetComponent<Collider>());

            var cover = new GameObject("Cover", typeof(MeshFilter), typeof(MeshRenderer));
            cover.transform.SetParent(root, false);
            cover.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            cover.transform.localScale = new Vector3(1.08f, 1.35f, 4.2f);
            cover.GetComponent<MeshFilter>().sharedMesh = HalfTubeMesh();
            cover.GetComponent<MeshRenderer>().sharedMaterial = canvas;
            cover.isStatic = true;
            for (int i = 0; i < 3; i++)
            {
                var hoop = new GameObject("Hoop", typeof(MeshFilter), typeof(MeshRenderer));
                hoop.transform.SetParent(root, false);
                hoop.transform.localPosition = new Vector3(0f, 1.25f, -1.6f + i * 1.6f);
                hoop.transform.localScale = new Vector3(1.11f, 1.38f, 0.1f);
                hoop.GetComponent<MeshFilter>().sharedMesh = HalfTubeMesh();
                hoop.GetComponent<MeshRenderer>().sharedMaterial = wood;
            }
            // cargo showing at the open back: a crate and sacks
            PlaceModel("wooden_crate_01", root, root.TransformPoint(new Vector3(0.3f, 1.25f, -1.7f)), root.rotation * Quaternion.Euler(0f, 90f + R(-10f, 10f), 0f), 1.1f, ModelSurface("wooden_crate_01", 0.2f), collider: false);
            var sack = CanvasMat(false);
            for (int k = 0; k < 2; k++)
            {
                var sk = Prim(PrimitiveType.Sphere, "Sack", root, root.TransformPoint(new Vector3(-0.45f + k * 0.2f, 1.45f + k * 0.25f, -1.85f)), new Vector3(0.6f, 0.45f, 0.75f), sack);
                Object.DestroyImmediate(sk.GetComponent<Collider>());
            }
            // a rope binding the canvas at each end
            foreach (float z in new[] { -2.05f, 2.05f })
            {
                var rope = new GameObject("RopeHoop", typeof(MeshFilter), typeof(MeshRenderer));
                rope.transform.SetParent(root, false);
                rope.transform.localPosition = new Vector3(0f, 1.25f, z);
                rope.transform.localScale = new Vector3(1.09f, 1.36f, 0.06f);
                rope.GetComponent<MeshFilter>().sharedMesh = HalfTubeMesh();
                rope.GetComponent<MeshRenderer>().sharedMaterial = Mat("Rope", new Color(0.36f, 0.3f, 0.22f), null, 1f, 0.1f, null);
            }
            Vary(root.gameObject, 0.82f, 1.12f);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.5f, 0f);
            box.size = new Vector3(2.4f, 2.9f, 4.5f);

            if (lit)
            {
                Lantern(root, root.TransformPoint(new Vector3(0.75f, 1.25f, 2.05f)));
                var lg = new GameObject("CoverGlow");
                lg.transform.SetParent(root, false);
                lg.transform.localPosition = new Vector3(0f, 1.8f, 0f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.62f, 0.3f);
                l.intensity = 2.2f;
                l.range = 6f;
                l.shadows = LightShadows.None;
                AddFlicker(lg, 2.2f);
            }
            return root.gameObject;
        }

        /// <summary>A cart wheel: hub, eight spokes, a wooden felloe and an iron tyre.</summary>
        static void SpokedWheel(Transform parent, Vector3 local, float radius, Material wood, Material iron, float spin)
        {
            var w = new GameObject("Wheel").transform;
            w.SetParent(parent, false);
            w.localPosition = local;
            w.localRotation = Quaternion.Euler(spin, 0f, 0f);
            const int segs = 14;
            float segLen = 2f * Mathf.PI * radius / segs * 1.08f;
            for (int k = 0; k < segs; k++)
            {
                float ang = k * 360f / segs;
                var q = Quaternion.Euler(ang, 0f, 0f);
                var f = Local(PrimitiveType.Cube, "Felloe", w, q * new Vector3(0f, radius - 0.05f, 0f), new Vector3(0.08f, 0.1f, segLen), q, wood);
                Object.DestroyImmediate(f.GetComponent<Collider>());
                var t = Local(PrimitiveType.Cube, "Tyre", w, q * new Vector3(0f, radius + 0.015f, 0f), new Vector3(0.09f, 0.03f, segLen), q, iron);
                Object.DestroyImmediate(t.GetComponent<Collider>());
            }
            for (int k = 0; k < 4; k++)
            {
                var sp = Local(PrimitiveType.Cube, "Spoke", w, Vector3.zero, new Vector3(0.06f, radius * 1.9f, 0.07f), Quaternion.Euler(k * 45f, 0f, 0f), wood);
                Object.DestroyImmediate(sp.GetComponent<Collider>());
            }
            var hub = Local(PrimitiveType.Cylinder, "Hub", w, new Vector3(Mathf.Sign(local.x) * 0.06f, 0f, 0f), new Vector3(0.3f, 0.12f, 0.3f), Quaternion.Euler(0f, 0f, 90f), iron);
            Object.DestroyImmediate(hub.GetComponent<Collider>());
        }

        /// <summary>Gives every renderer under a root its own slight shade, so repeated pieces never look stamped out.</summary>
        static void Vary(GameObject root, float lo, float hi)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty("_BaseColor") || m.shader.name != "Dormant/SnowSurface") continue;
                float k = R(lo, hi);
                var c = m.GetColor("_BaseColor");
                mpb.Clear();
                mpb.SetColor("_BaseColor", new Color(c.r * k * R(0.96f, 1.04f), c.g * k, c.b * k * R(0.96f, 1.04f), c.a));
                r.SetPropertyBlock(mpb);
            }
        }

        static void Lantern(Transform parent, Vector3 pos)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PH}/Models/wooden_lantern_01/wooden_lantern_01.fbx");
            if (src == null) return;
            var go = (GameObject)Object.Instantiate(src);
            go.name = "Lantern";
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, R(0f, 360f), 0f));
            go.transform.localScale = Vector3.one * 1.3f;
            var body = ModelSurface("wooden_lantern_01", 0.3f);
            var glass = Mat("LanternGlass", new Color(1f, 0.7f, 0.35f), null, 1f, 0.8f, new Color(1.4f, 0.6f, 0.16f));
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mats[i] != null && mats[i].name.ToLower().Contains("glass") ? glass : body;
                r.sharedMaterials = mats;
            }
            SetupLods(go, go.GetComponentsInChildren<MeshRenderer>(), false);
            var lg = new GameObject("LanternLight");
            lg.transform.SetParent(go.transform, false);
            lg.transform.position = pos + Vector3.up * 0.35f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.66f, 0.32f);
            l.intensity = 3f;
            l.range = 8f;
            l.shadows = LightShadows.None;
            AddFlicker(lg, 3f);
        }

        static void Tent(Transform parent, Vector2 p, float yaw)
        {
            var canvas = CanvasMat(false);
            var wood = WoodMat;
            var root = new GameObject("Tent").transform;
            root.SetParent(parent);
            root.SetPositionAndRotation(OnGround(p.x, p.y, -0.05f), Quaternion.Euler(0f, yaw, 0f));
            foreach (float s in new[] { -1f, 1f })
            {
                var side = Local(PrimitiveType.Cube, "Side", root, new Vector3(s * 0.78f, 0.95f, 0f), new Vector3(0.05f, 2.15f, 3.2f), Quaternion.Euler(0f, 0f, s * 36f), canvas);
                Object.DestroyImmediate(side.GetComponent<Collider>());
            }
            Local(PrimitiveType.Cylinder, "Ridge", root, new Vector3(0f, 1.85f, 0f), new Vector3(0.08f, 1.75f, 0.08f), Quaternion.Euler(90f, 0f, 0f), wood);
            foreach (float z in new[] { -1.62f, 1.62f })
                Local(PrimitiveType.Cylinder, "Pole", root, new Vector3(0f, 0.93f, z), new Vector3(0.07f, 0.93f, 0.07f), Quaternion.identity, wood);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.9f, 0f);
            box.size = new Vector3(2.4f, 1.8f, 3.2f);
        }

        static void ChainLine(Transform parent, Vector2 a, Vector2 b)
        {
            var wood = WoodMat;
            var iron = Mat("Iron", new Color(0.12f, 0.12f, 0.13f), null, 1f, 0.5f, null);
            var root = new GameObject("ChainLine").transform;
            root.SetParent(parent);
            const int posts = 6;
            Vector3 prev = Vector3.zero;
            for (int i = 0; i < posts; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)(posts - 1));
                var top = OnGround(p.x, p.y, 1.3f);
                Prim(PrimitiveType.Cylinder, "Stake", root, OnGround(p.x, p.y, 0.6f), new Vector3(0.18f, 0.75f, 0.18f), wood)
                    .transform.rotation = Quaternion.Euler(R(-6f, 6f), 0f, R(-6f, 6f));
                if (i > 0)
                {
                    var mid = (prev + top) * 0.5f + Vector3.down * 0.25f;
                    foreach (var (s, e) in new[] { (prev, mid), (mid, top) })
                    {
                        var ch = Prim(PrimitiveType.Cylinder, "Chain", root, (s + e) * 0.5f, new Vector3(0.05f, (e - s).magnitude * 0.5f, 0.05f), iron);
                        ch.transform.up = (e - s).normalized;
                        Object.DestroyImmediate(ch.GetComponent<Collider>());
                    }
                }
                prev = top;
            }
        }

        // ---------------------------------------------------------------------
        // Road props: torches on alternating sides, marker stones
        // ---------------------------------------------------------------------

        static void BuildRoadProps(Transform parent)
        {
            var root = new GameObject("MountainRoad").transform;
            root.SetParent(parent);
            var wood = WoodMat;
            var iron = Mat("Iron", new Color(0.12f, 0.12f, 0.13f), null, 1f, 0.5f, null);
            var stoneMat = RockMat;

            var pts = new List<Vector3>(Roads[0].Pts);
            if (Roads.Count > 1) pts.AddRange(Roads[1].Pts.GetRange(1, Roads[1].Pts.Count - 1));
            float travelled = 0f, nextTorch = 30f, nextStone = 14f;
            int side = 1;
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1];
                var b = pts[i];
                float seg = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                travelled += seg;
                var dir = new Vector2(b.x - a.x, b.z - a.z).normalized;
                var perp = new Vector2(-dir.y, dir.x);

                if (travelled >= nextTorch)
                {
                    nextTorch += 38f;
                    side = -side;
                    var p = new Vector2(b.x, b.z) + perp * side * (RoadHalf + 1.2f);
                    var basePos = OnGround(p.x, p.y);
                    Prim(PrimitiveType.Cylinder, "TorchPost", root, basePos + Vector3.up * 1.2f, new Vector3(0.14f, 1.2f, 0.14f), wood);
                    Prim(PrimitiveType.Cylinder, "TorchCup", root, basePos + Vector3.up * 2.42f, new Vector3(0.3f, 0.07f, 0.3f), iron);
                    var fx = new GameObject("TorchFire");
                    fx.transform.SetParent(root, false);
                    fx.transform.position = basePos + Vector3.up * 2.45f;
                    fx.AddComponent<CampfireFX>().Configure(0.28f, false);
                    var lg = new GameObject("TorchLight");
                    lg.transform.SetParent(root, false);
                    lg.transform.position = basePos + Vector3.up * 2.9f;
                    var l = lg.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.58f, 0.28f);
                    l.intensity = 4f;
                    l.range = 13f;
                    l.shadows = LightShadows.None;
                    AddFlicker(lg, 4f);
                }
                if (travelled >= nextStone)
                {
                    nextStone += R(16f, 26f);
                    float s = R(-1f, 1f) > 0f ? 1f : -1f;
                    var p = new Vector2(b.x, b.z) + perp * s * (RoadHalf + R(0.8f, 2f));
                    PlaceRock(root, p.x, p.y, R(0.7f, 1.4f), stoneMat);
                }
            }
        }


        // ---------------------------------------------------------------------
        // The summit cave: a dark tunnel into the peak and a chamber with a dying fire
        // ---------------------------------------------------------------------

        static void BuildCave(Transform parent)
        {
            var root = new GameObject("SummitCave").transform;
            root.SetParent(parent);
            var crystal = Mat("ShadowCrystal", new Color(0.08f, 0.02f, 0.14f), null, 1f, 0.9f, new Color(0.45f, 0.12f, 0.9f));
            var summitRock = TexSetSurface("Rock_Summit", "rock_face_03", new Color(0.6f, 0.66f, 0.82f), true, 12f, 0.55f);     // the same rock as the terrain's slopes
            var caveWall = TexSetSurface("Rock_CaveWall", "rock_face_03", new Color(0.58f, 0.58f, 0.68f), true, 5f, 0f);
            caveWall.SetFloat("_Cull", 0f);       // the passage's lip is seen from outside too
            var caveRock = CaveMat;

            var end = new Vector2(_caveMouth.x, _caveMouth.z);
            float floor = _caveMouth.y;
            var dir = new Vector3(_caveIn.x, 0f, _caveIn.y);
            var side = new Vector3(-_caveIn.y, 0f, _caveIn.x);
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var mouth = new Vector3(end.x, floor, end.y);
            var chamber = mouth + dir * CaveLen;
            Claim(end.x, end.y, 12f);
            Claim(chamber.x, chamber.z, ChamberR + 4f);

            // the summit: the mountain goes on up from the road's end to a jagged, snowy point.
            // Round the cave mouth its foot stands out as a short sheer cliff, scored with rock columns.
            var rockCentre = end + _caveIn * CaveLen;
            float baseR = CaveLen - 1.5f;
            const float sink = 8f;
            float outAngle = Mathf.Atan2(-_caveIn.y, -_caveIn.x);
            float rx0 = CaveHalfW * 1.3f, ry0 = CaveRoof * 1.15f;          // the passage flares at the mouth
            float holeHalfDeg = Mathf.Asin(Mathf.Clamp01(rx0 * 1.08f / baseR)) * Mathf.Rad2Deg;      // the opening is a little bigger than the passage: the passage's rough lip fills it
            var massifMesh = RidgeMesh("CaveOutcrop", 7, outAngle, holeHalfDeg, sink / MassifH, (sink + ry0 * 1.05f) / MassifH, 0.7f, 0.25f, 0.08f, 38f, (sink + 24f) / MassifH);
            var massif = MeshObj("CaveOutcrop", root, massifMesh, new Vector3(rockCentre.x, floor - sink, rockCentre.y), Quaternion.identity,
                new Vector3(baseR * 2f, MassifH, baseR * 2f), summitRock);
            massif.AddComponent<MeshCollider>().sharedMesh = massifMesh;
            summitRock.SetFloat("_Cull", 0f);      // rock on both sides: round the openings you see solid rock, never the sky
            Claim(rockCentre.x, rockCentre.y, baseR + 4f);

            // mist hanging round the summit
            var mist = new GameObject("SummitMist");
            mist.transform.SetParent(root, false);
            mist.transform.position = new Vector3(Peak.x, SummitY - 12f, Peak.y);
            var sm = mist.AddComponent<ShadowMist>();
            var mso = new SerializedObject(sm);
            mso.FindProperty("boxSize").vector3Value = new Vector3(MainRadiusAt(SummitY) * 2f + 90f, 26f, MainRadiusAt(SummitY) * 2f + 90f);
            mso.FindProperty("colour").colorValue = new Color(0.7f, 0.75f, 0.88f, 0.2f);
            mso.FindProperty("count").intValue = 70;
            mso.FindProperty("size").vector2Value = new Vector2(26f, 48f);
            mso.ApplyModifiedPropertiesWithoutUndo();

            // the way in: a short, wide passage of raw rock, then the cavern opens up
            float passStart = CaveLen - baseR - 0.8f;    // its lip just out of the rock face
            float passLen = CaveLen - ChamberR + 5f;
            var tube = CavePassageMesh(passLen - passStart, rx0, ry0, CaveHalfW, CaveRoof);
            var tubeGo = MeshObj("CavePassage", root, tube, mouth + dir * passStart, rot, Vector3.one, caveWall);
            tubeGo.AddComponent<MeshCollider>().sharedMesh = tube;
            var dome = CavernMesh(ChamberR, ChamberRoof, Mathf.Asin(Mathf.Clamp01((CaveHalfW * 1.25f) / ChamberR)) * Mathf.Rad2Deg, CaveRoof * 1.15f);
            var domeGo = MeshObj("Cavern", root, dome, chamber, rot, Vector3.one, caveWall);
            domeGo.AddComponent<MeshCollider>().sharedMesh = dome;

            // inside: hanging stone, broken pillars of rock rising from the floor, a few violet crystals in the cracks
            float RoofAt(float along, float across)
            {
                float dz = along - CaveLen;
                float d = Mathf.Sqrt(dz * dz + across * across);
                if (d < ChamberR * 0.92f && along > CaveLen - ChamberR) return floor + ChamberRoof * Mathf.Sqrt(Mathf.Max(0f, 1f - (d / ChamberR) * (d / ChamberR))) * 0.9f;
                return along < passLen - 1f && Mathf.Abs(across) < CaveHalfW * 0.6f ? floor + CaveRoof * 0.9f : -1f;
            }
            for (int i = 0; i < 70; i++)
            {
                float along = R(4f, CaveLen + ChamberR * 0.9f), across = R(-ChamberR, ChamberR);
                float roof = RoofAt(along, across);
                if (roof < floor + 4f) continue;
                var pos = mouth + dir * along + side * across + Vector3.up * (roof + 0.6f);
                MeshObj("Stalactite", root, ConeMesh(), pos, Quaternion.Euler(180f + R(-6f, 6f), R(0f, 360f), R(-6f, 6f)),
                    new Vector3(R(0.4f, 1.1f), R(1.2f, 4.5f), R(0.4f, 1.1f)), caveRock);
            }
            for (int i = 0; i < 18; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                var d = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) * dir;
                if (Vector3.Dot(d, -dir) > 0.7f) continue;               // keep the way in clear
                var pos = chamber + d * R(ChamberR - 6f, ChamberR - 1.5f);
                bool big = i % 3 == 0;
                var sg = MeshObj("Stalagmite", root, ConeMesh(), new Vector3(pos.x, floor - 0.3f, pos.z), Quaternion.Euler(R(-6f, 6f), R(0f, 360f), R(-6f, 6f)),
                    big ? new Vector3(R(1.8f, 2.8f), R(4f, 8f), R(1.8f, 2.8f)) : new Vector3(R(0.6f, 1.2f), R(1.2f, 3f), R(0.6f, 1.2f)), caveRock);
                if (big) sg.AddComponent<MeshCollider>().sharedMesh = ConeMesh();
            }
            for (int i = 0; i < 14; i++)
            {
                float a = R(0f, 360f);
                var d = Quaternion.Euler(0f, a, 0f) * dir;
                if (Vector3.Dot(d, -dir) > 0.6f) continue;
                var pos = chamber + d * R(ChamberR - 3f, ChamberR - 0.8f);
                for (int k = 0; k < 3; k++)
                    MeshObj("ShadowCrystal", root, ConeMesh(), new Vector3(pos.x + R(-0.6f, 0.6f), floor - 0.2f, pos.z + R(-0.6f, 0.6f)),
                        Quaternion.Euler(R(-30f, 30f), R(0f, 360f), R(-30f, 30f)), new Vector3(R(0.3f, 0.6f), R(0.8f, 2.2f), R(0.3f, 0.6f)), crystal);
            }

            var violet = new GameObject("ShadowGlow").AddComponent<Light>();
            violet.transform.SetParent(root, false);
            violet.transform.position = chamber + dir * (ChamberR - 4f) + Vector3.up * 4f;
            violet.type = LightType.Point;
            violet.color = new Color(0.5f, 0.2f, 1f);
            violet.intensity = 70f;
            violet.range = 28f;
            violet.shadows = LightShadows.None;
            var cold = new GameObject("CavernLight").AddComponent<Light>();
            cold.transform.SetParent(root, false);
            cold.transform.position = chamber + Vector3.up * (ChamberRoof - 4f);
            cold.type = LightType.Point;
            cold.color = new Color(0.55f, 0.62f, 0.85f);
            cold.intensity = 420f;
            cold.range = 46f;
            cold.shadows = LightShadows.Soft;

            for (int i = 0; i < 4; i++)
            {
                var d = Quaternion.Euler(0f, 45f + i * 90f, 0f) * dir;
                var lw = new GameObject("CavernFill").AddComponent<Light>();
                lw.transform.SetParent(root, false);
                lw.transform.position = chamber + d * (ChamberR * 0.55f) + Vector3.up * 7f;
                lw.type = LightType.Point;
                lw.color = i % 2 == 0 ? new Color(0.5f, 0.56f, 0.8f) : new Color(0.55f, 0.35f, 0.9f);
                lw.intensity = 110f;
                lw.range = 22f;
                lw.shadows = LightShadows.None;
            }
            var dust = new GameObject("CaveDust");
            dust.transform.SetParent(root, false);
            dust.transform.position = chamber + Vector3.up * 5f;
            var fd = dust.AddComponent<FloatingDust>();
            var so = new SerializedObject(fd);
            var box = so.FindProperty("boxSize"); if (box != null) box.vector3Value = new Vector3(ChamberR * 1.6f, ChamberRoof - 6f, ChamberR * 1.6f);
            var col = so.FindProperty("colour"); if (col != null) col.colorValue = new Color(0.6f, 0.5f, 0.9f, 0.12f);
            so.ApplyModifiedPropertiesWithoutUndo();
            CaveVolumeAt(root, "CaveDarkness", chamber - dir * (CaveLen * 0.5f - 6f) + Vector3.up * (ChamberRoof * 0.5f), rot,
                new Vector3(ChamberR * 2f + 2f, ChamberRoof, CaveLen + ChamberR - 6f), -0.15f);

            foreach (float s in new[] { -1f, 1f })
                Brazier(root, mouth - dir * 4f + side * s * (rx0 + 2f));
        }

        /// <summary>
        /// A rough, jagged mass of rock: radius 0.5 at the foot, a leaning point at y = 1, with ridges (spurs) running down it.
        /// Optionally an arched opening at the foot towards holeAngle (radians), open from holeFloorT up to holeTopT in its middle.
        /// </summary>
        static Mesh RidgeMesh(string name, int seed, float holeAngle, float holeHalfDeg, float holeFloorT, float holeTopT, float profileExp, float spurAmp, float footT = 0f, float cliffDeg = 0f, float cliffT = 0f)
        {
            string path = $"{MeshDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var rnd = new System.Random(900 + seed);
            float Rn(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            const int rings = 96, seg = 200;
            int spurs = 5 + rnd.Next(3);
            var spurA = new float[spurs];
            var spurW = new float[spurs];
            for (int i = 0; i < spurs; i++) { spurA[i] = Rn(0f, Mathf.PI * 2f); spurW[i] = Rn(0.07f, 0.16f); }
            float lx = Rn(-0.14f, 0.14f), lz = Rn(-0.14f, 0.14f);
            float ox = Rn(0f, 100f), oz = Rn(0f, 100f);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float rad = 0.5f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Max(0f, t - footT) / (1f - footT)), profileExp);     // a steep foot, then the taper
                for (int s2 = 0; s2 < seg; s2++)
                {
                    float a = s2 / (float)seg * Mathf.PI * 2f;
                    float calm = holeHalfDeg > 0f ? Smooth(holeHalfDeg + 4f, holeHalfDeg + 30f, Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, holeAngle * Mathf.Rad2Deg))) : 1f;
                    float spur = 0f;
                    for (int i = 0; i < spurs; i++)
                    {
                        float d = Mathf.DeltaAngle(a * Mathf.Rad2Deg, spurA[i] * Mathf.Rad2Deg) * Mathf.Deg2Rad / spurW[i];
                        spur += Mathf.Exp(-d * d);
                    }
                    spur *= spurAmp * Smooth(footT + 0.02f, footT + 0.25f, t) * (1f - t * 0.6f);
                    // broad lumps, then sharp ridged detail: the rock breaks in steps and fins
                    float n1 = Mathf.PerlinNoise(Mathf.Cos(a) * 2.2f + ox + t * 3f, Mathf.Sin(a) * 2.2f + oz + t * 5f) - 0.5f;
                    float n2 = 1f - Mathf.Abs(Mathf.PerlinNoise(Mathf.Cos(a) * 7f + ox * 2f + t * 9f, Mathf.Sin(a) * 7f + t * 14f) * 2f - 1f);
                    // vertical gullies and fins (fast round the mountain, slow up it), and ledges where the snow lies
                    float n3 = 1f - Mathf.Abs(Mathf.PerlinNoise(a * 6f + ox, t * 2.5f + oz) * 2f - 1f);   // gullies
                    float ledge = Smooth(0.55f, 1f, Mathf.Repeat(t * 13f + n1 * 1.6f, 1f));
                    float k = 1f + calm * (spur + n1 * 0.22f + (n2 - 0.5f) * 0.12f + (n3 - 0.5f) * 0.24f) + (1f - calm) * n1 * 0.05f;
                    if (t > 0.8f) k *= 1f + (n2 - 0.5f) * 0.6f;
                    if (holeHalfDeg > 0f && t < 0.5f) k = Mathf.Max(k, 0.94f);      // keep the cavern inside the rock
                    if (t < footT) k = Mathf.Min(k, 1.04f);        // the foot never reaches past the shelf
                    float rr = Mathf.Min(rad * k, 0.52f - t * 0.12f);      // never wider than the foot: no overhanging lip
                    if (cliffT > 0f)
                    {
                        // a sheer cliff round the cave mouth: the wall stands straight up, fluted, then gives way to the slope
                        float dA = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, holeAngle * Mathf.Rad2Deg));
                        float cw = (1f - Smooth(cliffDeg * 0.55f, cliffDeg, dA)) * (1f - Smooth(cliffT * 0.8f, cliffT * 1.2f, t));
                        float flute = (1f - Mathf.Abs(Mathf.PerlinNoise(a * 45f + ox, 2.2f) * 2f - 1f)) * 0.035f;
                        float cliffR = 0.5f * (1f - 0.08f * t / cliffT + flute + (Mathf.PerlinNoise(a * 9f, t * 6f + oz) - 0.5f) * 0.03f);
                        rr = Mathf.Lerp(rr, Mathf.Max(rr, cliffR), cw);
                    }
                    verts.Add(new Vector3(Mathf.Cos(a) * rr + lx * t * t, t, Mathf.Sin(a) * rr + lz * t * t));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s2 = 0; s2 < seg; s2++)
                {
                    if (holeHalfDeg > 0f)
                    {
                        float tq = (r + 0.5f) / rings;
                        float aq = (s2 + 0.5f) / seg * Mathf.PI * 2f;
                        float off = Mathf.Abs(Mathf.DeltaAngle(aq * Mathf.Rad2Deg, holeAngle * Mathf.Rad2Deg)) / holeHalfDeg;
                        off *= 1f + (Mathf.PerlinNoise(r * 0.6f + 3f, s2 * 0.4f + seed) - 0.5f) * 0.45f;      // a ragged edge
                        float rag = 1f + (Mathf.PerlinNoise(s2 * 0.5f, 7f + seed) - 0.5f) * 0.3f;
                        if (off < 1f && tq < holeFloorT + (holeTopT - holeFloorT) * rag * Mathf.Pow(1f - off * off, 0.5f)) continue;
                    }
                    int a0 = r * seg + s2, a1 = r * seg + (s2 + 1) % seg, b0 = a0 + seg, b1 = a1 + seg;
                    tris.Add(a0); tris.Add(b0); tris.Add(a1);
                    tris.Add(a1); tris.Add(b0); tris.Add(b1);
                }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// A great block of cliff: near-vertical walls (radius 0.5 at the foot) scored with vertical columns and buttresses,
        /// a flat top at y = 1 that steps down in lower ledges on some sides, and an arched opening at the foot towards holeAngle.
        /// </summary>
        static Mesh CliffBlockMesh(string name, int seed, float holeAngle, float holeHalfDeg, float holeFloorT, float holeTopT)
        {
            string path = $"{MeshDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var rnd = new System.Random(700 + seed);
            float ox = (float)rnd.NextDouble() * 100f, oz = (float)rnd.NextDouble() * 100f;
            const int rings = 48, seg = 240;
            var capF = new[] { 0.88f, 0.84f, 0.65f, 0.4f, 0.18f };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var kA = new float[seg];
            var topA = new float[seg];
            for (int s2 = 0; s2 < seg; s2++)
            {
                float a = s2 / (float)seg * Mathf.PI * 2f;
                float calm = Smooth(holeHalfDeg + 4f, holeHalfDeg + 25f, Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, holeAngle * Mathf.Rad2Deg)));
                float cols = 1f - Mathf.Abs(Mathf.PerlinNoise(a * 22f + ox, 3.3f) * 2f - 1f);       // fluted columns
                float fine = Mathf.PerlinNoise(a * 70f + oz, 7.7f) - 0.5f;
                float lumps = (Mathf.PerlinNoise(Mathf.Cos(a) * 1.6f + ox, Mathf.Sin(a) * 1.6f + oz) - 0.5f) * 0.36f
                            + (Mathf.PerlinNoise(Mathf.Cos(a) * 4.5f + oz, Mathf.Sin(a) * 4.5f + ox) - 0.5f) * 0.16f;   // buttresses and bays
                kA[s2] = 1f + calm * ((cols - 0.5f) * 0.09f + fine * 0.04f + lumps) + (1f - calm) * fine * 0.015f;
                // round the cave side the wall stays full, so the cavern is always inside the rock
                float nearMouth = 1f - Smooth(60f, 85f, Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, holeAngle * Mathf.Rad2Deg)));
                kA[s2] = Mathf.Lerp(kA[s2], Mathf.Max(kA[s2], 0.98f), nearMouth);
                // the top: flat, but some sides drop away in stepped towers
                float q = Mathf.PerlinNoise(Mathf.Cos(a) * 1.4f + oz, Mathf.Sin(a) * 1.4f + ox);
                float step = Mathf.Floor(Mathf.Clamp01((0.6f - q) * 3f) * 4f) / 4f;
                topA[s2] = 1f - step * 0.4f + (Mathf.PerlinNoise(a * 30f, 1.1f) - 0.5f) * 0.03f;
            }
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                for (int s2 = 0; s2 < seg; s2++)
                {
                    float a = s2 / (float)seg * Mathf.PI * 2f;
                    float y = t * topA[s2];
                    float wob = (Mathf.PerlinNoise(a * 12f + ox, y * 4f) - 0.5f) * 0.04f;           // the columns are not quite straight
                    float blocks = (Mathf.PerlinNoise(a * 9f + oz, Mathf.Floor(y * 7f) * 1.7f) - 0.5f) * 0.06f;   // the rock breaks in tiers
                    float k = kA[s2] + wob + blocks * Smooth(0.1f, 0.25f, t);
                    if (t < 0.12f) k = Mathf.Min(k, 1f);                                               // the foot stays off the road
                    float rr = 0.5f * k * (1f - 0.12f * y);
                    verts.Add(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr));
                }
            }
            // the top: a ledge at the wall's own height, a riser up to the main top, then the flat
            for (int c = 0; c < capF.Length; c++)
                for (int s2 = 0; s2 < seg; s2++)
                {
                    float a = s2 / (float)seg * Mathf.PI * 2f;
                    float y = c == 0 ? topA[s2] : 1f + (Mathf.PerlinNoise(Mathf.Cos(a) * 3f * capF[c] + ox, Mathf.Sin(a) * 3f * capF[c]) - 0.5f) * 0.02f;
                    float rr = 0.5f * kA[s2] * 0.86f * capF[c];
                    verts.Add(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr));
                }
            int centre = verts.Count;
            verts.Add(new Vector3(0f, 1f, 0f));
            int total = rings + capF.Length;
            for (int r = 0; r < total; r++)
                for (int s2 = 0; s2 < seg; s2++)
                {
                    if (r < rings && holeHalfDeg > 0f)
                    {
                        float tq = (r + 0.5f) / rings;
                        float off = Mathf.Abs(Mathf.DeltaAngle((s2 + 0.5f) / seg * 360f, holeAngle * Mathf.Rad2Deg)) / holeHalfDeg;
                        off *= 1f + (Mathf.PerlinNoise(r * 0.6f + 3f, s2 * 0.4f + seed) - 0.5f) * 0.45f;
                        float rag = 1f + (Mathf.PerlinNoise(s2 * 0.5f, 7f + seed) - 0.5f) * 0.3f;
                        if (off < 1f && tq < holeFloorT + (holeTopT - holeFloorT) * rag * Mathf.Pow(1f - off * off, 0.5f)) continue;
                    }
                    int a0 = r * seg + s2, a1 = r * seg + (s2 + 1) % seg, b0 = a0 + seg, b1 = a1 + seg;
                    tris.Add(a0); tris.Add(b0); tris.Add(a1);
                    tris.Add(a1); tris.Add(b0); tris.Add(b1);
                }
            int last = total * seg;
            for (int s2 = 0; s2 < seg; s2++)
            {
                tris.Add(last + s2); tris.Add(centre); tris.Add(last + (s2 + 1) % seg);
            }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// The cave's way in: an arched tube of rough rock along +z from 0 to len, seen from inside.
        /// The arch is rx0 by ry0 at the mouth, narrowing to rx1 by ry1 within the first few metres. Its feet sink under the floor.
        /// </summary>
        static Mesh CavePassageMesh(float len, float rx0, float ry0, float rx1, float ry1)
        {
            string path = $"{MeshDir}/CavePassage.asset";
            AssetDatabase.DeleteAsset(path);
            const int across = 28;
            int steps = Mathf.CeilToInt(len / 0.8f);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float z = len * i / steps;
                float f = Smooth(1f, 7f, z);
                float rx = Mathf.Lerp(rx0, rx1, f), ry = Mathf.Lerp(ry0, ry1, f);
                for (int j = 0; j <= across; j++)
                {
                    float th = Mathf.PI * j / across;
                    float n = Mathf.PerlinNoise(z * 0.22f + 3f, th * 1.7f + 11f) - 0.5f;
                    float n2 = Mathf.PerlinNoise(z * 0.7f + 40f, th * 5f) - 0.5f;
                    float k = 1f + n * 0.28f + n2 * 0.1f;
                    float x = Mathf.Cos(th) * rx * k;
                    float y = Mathf.Pow(Mathf.Sin(th), 0.7f) * ry * k;
                    if (j == 0 || j == across) y = -0.8f;
                    verts.Add(new Vector3(x, y, z));
                }
            }
            for (int i = 0; i < steps; i++)
                for (int j = 0; j < across; j++)
                {
                    int a0 = i * (across + 1) + j, a1 = a0 + 1, b0 = a0 + across + 1, b1 = b0 + 1;
                    tris.Add(a0); tris.Add(a1); tris.Add(b0);
                    tris.Add(a1); tris.Add(b1); tris.Add(b0);
                }
            var mesh = new Mesh { name = "CavePassage" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            FixInward(mesh, new Vector3(0f, ry1 * 0.4f, 0f), true);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>The cavern: a lumpy dome of radius r and height h, seen from inside, open towards -z where the passage comes in.</summary>
        static Mesh CavernMesh(float r, float h, float openHalfDeg, float openTop)
        {
            string path = $"{MeshDir}/Cavern.asset";
            AssetDatabase.DeleteAsset(path);
            const int rings = 44, seg = 160;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float phi = Mathf.PI * 0.5f * i / rings;
                for (int j = 0; j < seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2f;
                    float n = Mathf.PerlinNoise(Mathf.Cos(a) * 2.4f + phi * 2f + 7f, Mathf.Sin(a) * 2.4f + phi * 3f) - 0.5f;
                    float n2 = Mathf.PerlinNoise(Mathf.Cos(a) * 8f + phi * 6f + 30f, Mathf.Sin(a) * 8f + 2f) - 0.5f;
                    float k = 1f + n * 0.26f + n2 * 0.08f;
                    float y = i == 0 ? -0.8f : Mathf.Sin(phi) * h * (1f + n * 0.18f);
                    verts.Add(new Vector3(Mathf.Sin(a) * Mathf.Cos(phi) * r * k, y, Mathf.Cos(a) * Mathf.Cos(phi) * r * k));
                }
            }
            int top = verts.Count;
            verts.Add(new Vector3(0f, h * 1.02f, 0f));
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    float aq = (j + 0.5f) / seg * 360f;
                    float yq = Mathf.Sin(Mathf.PI * 0.5f * (i + 0.5f) / rings) * h;
                    float off = Mathf.Abs(Mathf.DeltaAngle(aq, 180f)) / openHalfDeg;
                    if (off < 1f && yq < openTop * Mathf.Pow(1f - off * off, 0.35f)) continue;
                    int a0 = i * seg + j, a1 = i * seg + (j + 1) % seg, b0 = a0 + seg, b1 = a1 + seg;
                    tris.Add(a0); tris.Add(a1); tris.Add(b0);
                    tris.Add(a1); tris.Add(b1); tris.Add(b0);
                }
            for (int j = 0; j < seg; j++)
            {
                int a0 = rings * seg + j, a1 = rings * seg + (j + 1) % seg;
                tris.Add(a0); tris.Add(a1); tris.Add(top);
            }
            var mesh = new Mesh { name = "Cavern" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            FixInward(mesh, new Vector3(0f, h * 0.3f, 0f), false);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Flips the winding if needed so the surface faces the given interior point (or, for a tube, its axis along z).</summary>
        static void FixInward(Mesh mesh, Vector3 inside, bool tubeAlongZ)
        {
            var v = mesh.vertices;
            var nrm = mesh.normals;
            float score = 0f;
            for (int i = 0; i < v.Length; i += 7)
            {
                var c = tubeAlongZ ? new Vector3(inside.x, inside.y, v[i].z) : inside;
                score += Vector3.Dot(nrm[i], c - v[i]);
            }
            if (score >= 0f) return;
            var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
            mesh.triangles = t;
            mesh.RecalculateNormals();
        }

        static void CaveVolume(Transform parent, Vector3 centre, Quaternion rot, Vector3 size) => CaveVolumeAt(parent, "CaveDarkness", centre, rot, size, -0.7f);

        static void CaveVolumeAt(Transform parent, string name, Vector3 centre, Quaternion rot, Vector3 size, float exposure)
        {
            string path = Dir + "/WinterMountain_" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var grade = profile.Add<ColorAdjustments>(true);
            grade.postExposure.Override(exposure);
            grade.saturation.Override(-25f);
            grade.colorFilter.Override(new Color(0.78f, 0.74f, 0.95f));
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.42f);
            vignette.smoothness.Override(0.6f);
            foreach (var comp in profile.components) AssetDatabase.AddObjectToAsset(comp, profile);
            EditorUtility.SetDirty(profile);

            var go = new GameObject(name, typeof(BoxCollider), typeof(Volume));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, rot);
            var bc = go.GetComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size;
            var vol = go.GetComponent<Volume>();
            vol.isGlobal = false;
            vol.blendDistance = 6f;
            vol.priority = 10f;
            vol.sharedProfile = profile;
        }

        static void Brazier(Transform parent, Vector3 pos)
        {
            var iron = Mat("Iron", new Color(0.12f, 0.12f, 0.13f), null, 1f, 0.5f, null);
            var b = new GameObject("Brazier").transform;
            b.SetParent(parent);
            b.position = pos;
            Prim(PrimitiveType.Cylinder, "Stand", b, pos + Vector3.up * 0.6f, new Vector3(0.22f, 0.6f, 0.22f), iron);
            Prim(PrimitiveType.Cylinder, "Bowl", b, pos + Vector3.up * 1.25f, new Vector3(0.9f, 0.12f, 0.9f), iron);
            var coals = Prim(PrimitiveType.Sphere, "Coals", b, pos + Vector3.up * 1.36f, new Vector3(0.75f, 0.14f, 0.75f),
                Mat("Coals", new Color(0.08f, 0.05f, 0.04f), null, 1f, 0.2f, new Color(2.4f, 0.55f, 0.08f)));
            Object.DestroyImmediate(coals.GetComponent<Collider>());
            var fx = new GameObject("BrazierFire");
            fx.transform.SetParent(b, false);
            fx.transform.position = pos + Vector3.up * 1.38f;
            fx.AddComponent<CampfireFX>().Configure(0.5f, true);
            var lg = new GameObject("BrazierLight");
            lg.transform.SetParent(b, false);
            lg.transform.position = pos + Vector3.up * 2.2f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.58f, 0.26f);
            l.intensity = 5f;
            l.range = 15f;
            l.shadows = LightShadows.None;
            AddFlicker(lg, 5f);
        }

        // ---------------------------------------------------------------------
        // The shadow mountain: black rock, obsidian spires, a stepped dark temple on the summit, violet mist
        // ---------------------------------------------------------------------

        static void BuildShadowMountain(Transform parent)
        {
            var root = new GameObject("Summit").transform;
            root.SetParent(parent);
            var obsidian = ObsidianMat;
            var crystal = Mat("ShadowCrystal", new Color(0.08f, 0.02f, 0.14f), null, 1f, 0.9f, new Color(0.45f, 0.12f, 0.9f));
            BuildShadowTemple(root, TempleDir);
            BuildTempleStairs(root);
            BuildTempleShadowlands(root, obsidian, crystal);
        }

        /// <summary>
        /// The blighted ground round the temple: black spires of rock and violet crystal grow out of dark ground,
        /// with dead trees and a low shadow mist. They screen the temple from every side but the one facing the mountain.
        /// </summary>
        static void BuildTempleShadowlands(Transform root, Material obsidian, Material crystal)
        {
            var lands = new GameObject("TempleShadowlands").transform;
            lands.SetParent(root);
            var front = TempleDir;
            int placed = 0;
            for (int i = 0; i < 3000 && placed < 95; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float dot = Vector2.Dot(d, front);
                if (dot > 0.8f) continue;
                bool inner = placed < 55;
                var p = TemplePos + d * (inner ? R(TempleTopR + 6f, TempleTopR + 16f) : R(TempleTopR + 14f, TempleTopR + 34f));
                if (StairDistance(p.x, p.y) < 6f || RoadDistance(p.x, p.y) < 4f || !Free(p.x, p.y, 2.5f)) continue;
                if (Mathf.Abs(p.x) > 236f || p.y > 316f) continue;
                placed++;
                Claim(p.x, p.y, 2.5f);
                float h = (inner ? R(14f, 28f) : R(7f, 18f)) * (dot > 0.4f ? 0.55f : 1f);       // lower near the open side
                float w = R(4.5f, 8f) * (h / 18f + 0.45f);
                var outward = new Vector3(d.x, 0f, d.y);
                var rot = Quaternion.LookRotation(outward) * Quaternion.Euler(R(4f, 14f), R(0f, 360f), R(-8f, 8f));
                var mesh = SpireMesh(i % 6);
                bool isCrystal = placed % 9 == 0;
                if (isCrystal) { h *= 0.55f; w *= 0.6f; }
                var go = MeshObj(isCrystal ? "ShadowCrystal" : "ObsidianSpire", lands, mesh, OnGround(p.x, p.y, -1.5f), rot,
                    new Vector3(w, h, w * R(0.7f, 1.1f)), isCrystal ? crystal : obsidian);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                // a few small shards at the foot
                for (int k = 0; k < 2; k++)
                {
                    var q = p + new Vector2(R(-3f, 3f), R(-3f, 3f));
                    MeshObj("Shard", lands, ConeMesh(), OnGround(q.x, q.y, -0.4f), Quaternion.Euler(R(-25f, 25f), R(0f, 360f), R(-25f, 25f)),
                        new Vector3(R(0.6f, 1.4f), R(1.5f, 4f), R(0.6f, 1.4f)), k == 0 && placed % 4 == 0 ? crystal : obsidian);
                }
            }

            // dead black trees among the spires
            var bark = Surface("DeadBark", PineBarkMat.GetTexture("_BaseMap") as Texture2D, PineBarkMat.GetTexture("_BumpMap") as Texture2D, null,
                new Color(0.18f, 0.15f, 0.2f), false, 1f, 0.3f);
            int trees = 0;
            for (int i = 0; i < 800 && trees < 26; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var p = TemplePos + d * R(TempleTopR + 5f, TempleTopR + 40f);
                if (StairDistance(p.x, p.y) < 4f || RoadDistance(p.x, p.y) < 3f || !Free(p.x, p.y, 2f) || Mathf.Abs(p.x) > 236f || p.y > 316f) continue;
                trees++;
                Claim(p.x, p.y, 2f);
                DeadTree(lands, p.x, p.y, bark);
            }

            var mist = new GameObject("TempleMist");
            mist.transform.SetParent(lands, false);
            mist.transform.position = new Vector3(TemplePos.x, Height(TemplePos.x, TemplePos.y) + 5f, TemplePos.y);
            var sm = mist.AddComponent<ShadowMist>();
            var so = new SerializedObject(sm);
            so.FindProperty("boxSize").vector3Value = new Vector3((TempleTopR + 36f) * 2f, 10f, (TempleTopR + 36f) * 2f);
            so.FindProperty("count").intValue = 60;
            so.FindProperty("size").vector2Value = new Vector2(12f, 24f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void DeadTree(Transform parent, float x, float z, Material bark)
        {
            var t = new GameObject("DeadTree").transform;
            t.SetParent(parent);
            float h = R(5f, 10f);
            Prim(PrimitiveType.Cylinder, "Trunk", t, OnGround(x, z, h * 0.5f - 0.3f), new Vector3(R(0.35f, 0.55f), h * 0.5f, R(0.35f, 0.55f)), bark)
                .transform.rotation = Quaternion.Euler(R(-8f, 8f), 0f, R(-8f, 8f));
            for (int b = 0; b < 6; b++)
            {
                var br = Prim(PrimitiveType.Cylinder, "Branch", t, OnGround(x, z, h * R(0.45f, 0.95f)), new Vector3(0.12f, R(0.8f, 2.2f), 0.12f), bark);
                br.transform.rotation = Quaternion.Euler(0f, R(0f, 360f), R(30f, 75f));
                br.transform.position += br.transform.up * 0.9f;
                Object.DestroyImmediate(br.GetComponent<Collider>());
            }
        }

        // ---------------------------------------------------------------------
        // Snowy pines and boulders
        // ---------------------------------------------------------------------

        static void BuildPines(Transform parent)
        {
            var root = new GameObject("Pines").transform;
            root.SetParent(parent);
            var meshes = new Mesh[8];
            for (int i = 0; i < meshes.Length; i++) meshes[i] = PineMesh(i);
            var mats = new[] { PineBarkMat, PineNeedleMat };

            bool Ok(float x, float z, float r)
            {
                if (Mathf.Abs(x) > 190f || z < -155f || z > 235f) return false;
                if (Vector2.Distance(new Vector2(x, z), ShadowPeak) < ShadowR * 1.1f) return false;
                if (Vector2.Distance(new Vector2(x, z), TemplePos) < TempleTopR + 40f) return false;
                if (InBattlefield(x, z, 6f)) return false;
                if (Height(x, z) > 48f || Slope(x, z) > 30f) return false;
                return RoadDistance(x, z) >= 3.5f && Free(x, z, r);
            }
            int placed = 0;
            void Tree(float x, float z, float scale)
            {
                placed++;
                Claim(x, z, 2.2f);
                var go = new GameObject("Pine", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root);
                go.transform.SetPositionAndRotation(OnGround(x, z, -0.3f), Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-4f, 4f)));
                float w = R(0.85f, 1.15f);
                go.transform.localScale = new Vector3(scale * w, scale, scale * R(0.85f, 1.15f));
                go.GetComponent<MeshFilter>().sharedMesh = meshes[(int)R(0f, meshes.Length - 0.01f)];
                go.GetComponent<MeshRenderer>().sharedMaterials = mats;
                var cap = go.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 2f, 0f);
                cap.height = 4f;
                cap.radius = 0.35f;
            }

            // stands of pines: an old tall tree or two in the middle, younger ones round the edge, gaps between stands
            int stands = 0;
            for (int tries = 0; tries < 600 && stands < 16; tries++)
            {
                float cx = R(-180f, 180f), cz = R(-150f, 225f);
                if (!Ok(cx, cz, 10f)) continue;
                stands++;
                int n = (int)R(4f, 11f);
                float spread = R(7f, 15f);
                for (int k = 0, t2 = 0; k < n && t2 < 40; t2++)
                {
                    float rr = Mathf.Abs(R(-1f, 1f) + R(-1f, 1f)) * 0.5f * spread;
                    float aa = R(0f, Mathf.PI * 2f);
                    float x = cx + Mathf.Cos(aa) * rr, z = cz + Mathf.Sin(aa) * rr;
                    if (!Ok(x, z, 2.2f)) continue;
                    k++;
                    float edge = rr / spread;
                    Tree(x, z, Mathf.Lerp(R(1.0f, 1.45f), R(0.45f, 0.85f), edge));
                }
            }
            // and a few lone trees
            for (int tries = 0, lone = 0; tries < 400 && lone < 22; tries++)
            {
                float x = R(-185f, 185f), z = R(-150f, 230f);
                if (!Ok(x, z, 6f)) continue;
                lone++;
                Tree(x, z, R(0.5f, 1.2f));
            }
            Debug.Log("[Dormant] pines placed: " + placed);
        }

        // the pine sprig in pine_tree_01_twig_diff (top-left of the atlas): base at the bottom, tip at the top
        const float TwigU0 = 0.0f, TwigU1 = 0.204f, TwigV0 = 0.561f, TwigV1 = 0.956f;

        static Material PineBarkMat => Surface("PineBark",
            PHTex($"{PH}/Trees/pine_tree_01/pine_tree_01_bark_diff_2k.png"),
            PHTex($"{PH}/Trees/pine_tree_01/pine_tree_01_bark_nor_gl_2k.png", normal: true),
            null, new Color(0.85f, 0.8f, 0.78f), false, 1f, 0.35f);

        static Material PineNeedleMat
        {
            get
            {
                var m = Surface("PineNeedles",
                    PHTex($"{PH}/Trees/pine_tree_01/pine_tree_01_twig_diff_2k.png", alpha: true),
                    PHTex($"{PH}/Trees/pine_tree_01/pine_tree_01_twig_nor_gl_2k.png", normal: true),
                    null, new Color(0.46f, 0.58f, 0.5f), false, 1f, 0.3f, 1f, alphaClip: true);
                m.SetFloat("_SnowSharpness", 5f);
                m.SetFloat("_Cutoff", 0.45f);
                return m;
            }
        }

        /// <summary>A conifer for games: a tapering bark trunk, whorls of drooping branches made of needle cards, a leader at the top.</summary>
        static Mesh PineMesh(int variant)
        {
            string path = $"{MeshDir}/Pine_{variant}.asset";
            AssetDatabase.DeleteAsset(path);
            var rnd = new System.Random(100 + variant * 7);
            float Rn(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var bark = new List<int>();
            var needles = new List<int>();
            float H = Rn(8f, 14f);
            // the trunk leans and bends a little; one side of the crown is thinner (weather side)
            var bend = new Vector3(Rn(-1f, 1f), 0f, Rn(-1f, 1f)) * Rn(0.2f, 0.7f);
            Vector3 Axis(float t) => Vector3.up * (t * H) + bend * (t * t);
            float windAz = Rn(0f, Mathf.PI * 2f);
            float bare = Rn(0.08f, 0.3f);              // lower trunk with no live branches
            bool sparse = variant % 4 == 3;            // an older, thinner tree

            const int sides = 8, rings = 12;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings, rad = 0.32f * Mathf.Pow(1f - t, 1.1f) + 0.025f;
                var c = Axis(t);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v.Add(c + d * rad * (s % 2 == 0 ? 1.06f : 0.95f));
                    n.Add(d);
                    uv.Add(new Vector2(s / (float)sides, t * H / 1.6f));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a0 = r * (sides + 1) + s, a1 = a0 + 1, b0 = a0 + sides + 1, b1 = b0 + 1;
                    bark.Add(a0); bark.Add(b0); bark.Add(a1);
                    bark.Add(a1); bark.Add(b0); bark.Add(b1);
                }

            // dead stubs on the bare lower trunk
            for (float y = 1.2f; y < bare * H; y += Rn(0.5f, 1.1f))
            {
                float az = Rn(0f, Mathf.PI * 2f);
                var hor = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                var p0 = Axis(y / H);
                AddStub(v, n, uv, bark, p0, (hor + Vector3.down * Rn(0.1f, 0.5f)).normalized, Rn(0.4f, 1.1f));
            }

            float yb = bare * H;
            while (yb < H - 0.8f)
            {
                float t = yb / H;
                int count = (sparse ? 3 : 4) + rnd.Next(3);
                float baseLen = 0.36f * H * Mathf.Pow(1f - t, 0.85f) + 0.4f;
                float az0 = Rn(0f, 360f);
                float trunkR = 0.32f * Mathf.Pow(1f - t, 1.1f);
                var c = Axis(t);
                for (int i = 0; i < count; i++)
                {
                    if (rnd.NextDouble() < (sparse ? 0.35 : 0.15)) continue;          // gaps in the crown
                    float az = (az0 + i * 360f / count + Rn(-25f, 25f)) * Mathf.Deg2Rad;
                    float wind = 1f - 0.3f * Mathf.Max(0f, Mathf.Cos(az - windAz));
                    float len = baseLen * Rn(0.65f, 1.3f) * wind;
                    float droop = (Mathf.Lerp(-34f, -6f, t) + Rn(-10f, 10f)) * Mathf.Deg2Rad;
                    var hor = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                    var dir = (hor * Mathf.Cos(droop) + Vector3.up * Mathf.Sin(droop)).normalized;
                    var b = c + hor * trunkR * 0.5f;
                    Card(v, n, uv, needles, b, dir, len, len * Rn(0.45f, 0.65f), Rn(-25f, 25f), rnd, false);
                    if (rnd.NextDouble() < 0.75)
                        Card(v, n, uv, needles, b + dir * len * 0.1f, dir, len * 0.85f, len * 0.45f, 70f + Rn(-20f, 20f), rnd, false);
                    var mid = b + dir * len * Rn(0.35f, 0.6f);
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        if (rnd.NextDouble() < 0.3) continue;
                        var d2 = Quaternion.AngleAxis(sd * Rn(30f, 60f), Vector3.up) * dir;
                        Card(v, n, uv, needles, mid, d2, len * Rn(0.35f, 0.6f), len * 0.3f, Rn(-25f, 25f), rnd, false);
                    }
                }
                yb += Mathf.Lerp(0.75f, 0.38f, t) * Rn(0.7f, 1.4f);
            }
            var top = Axis(1f);
            var leaderDir = (Vector3.up + bend * 0.3f + new Vector3(Rn(-0.15f, 0.15f), 0f, Rn(-0.15f, 0.15f))).normalized;
            for (int i = 0; i < 3; i++)
                Card(v, n, uv, needles, top - leaderDir * 1.5f, leaderDir, Rn(1.5f, 2.3f), 0.9f, i * 60f, rnd, true);

            var mesh = new Mesh { name = "Pine_" + variant };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(bark, 0);
            mesh.SetTriangles(needles, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>A short dead branch stub: a thin four-sided tapering stick of bark.</summary>
        static void AddStub(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 b, Vector3 dir, float len)
        {
            var s1 = Vector3.Cross(dir, Vector3.up).normalized;
            if (s1.sqrMagnitude < 1e-4f) s1 = Vector3.right;
            var s2 = Vector3.Cross(dir, s1).normalized;
            int i0 = v.Count;
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f;
                var o = s1 * Mathf.Cos(a) + s2 * Mathf.Sin(a);
                v.Add(b + o * 0.05f); n.Add(o); uv.Add(new Vector2(k * 0.25f, 0f));
                v.Add(b + dir * len + o * 0.012f); n.Add(o); uv.Add(new Vector2(k * 0.25f, len / 1.6f));
            }
            for (int k = 0; k < 4; k++)
            {
                int a0 = i0 + k * 2, a1 = a0 + 1, b0 = i0 + ((k + 1) % 4) * 2, b1 = b0 + 1;
                tris.Add(a0); tris.Add(a1); tris.Add(b0);
                tris.Add(b0); tris.Add(a1); tris.Add(b1);
            }
        }

        static void Card(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 b, Vector3 dir, float len, float width, float rollDeg, System.Random rnd, bool vertical)
        {
            var side = vertical ? Vector3.right : Vector3.Cross(Vector3.up, dir);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side = Quaternion.AngleAxis(rollDeg, dir) * side.normalized;
            var face = Vector3.Cross(dir, side).normalized;
            if (face.y < 0f) face = -face;
            var mid = b + dir * len * 0.5f;
            var outward = new Vector3(mid.x, 0f, mid.z);
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : face;
            var nrm = (face * 0.45f + outward * 0.7f + Vector3.up * (float)(rnd.NextDouble() * 0.55 - 0.1)).normalized;
            var tip = b + dir * len + Vector3.down * (vertical ? 0f : len * 0.12f);
            var hw = side * width * 0.5f;
            bool flip = rnd.NextDouble() < 0.5;
            float u0 = flip ? TwigU1 : TwigU0, u1 = flip ? TwigU0 : TwigU1;
            int i0 = v.Count;
            v.Add(b - hw); v.Add(b + hw); v.Add(tip - hw); v.Add(tip + hw);
            for (int k = 0; k < 4; k++) n.Add(nrm);
            uv.Add(new Vector2(u0, TwigV0)); uv.Add(new Vector2(u1, TwigV0)); uv.Add(new Vector2(u0, TwigV1)); uv.Add(new Vector2(u1, TwigV1));
            tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1);
            tris.Add(i0 + 1); tris.Add(i0 + 2); tris.Add(i0 + 3);
        }



        // ---------------------------------------------------------------------
        // Area names
        // ---------------------------------------------------------------------

        static void BuildAreaTitles(Transform parent)
        {
            var root = new GameObject("AreaTitles").transform;
            root.SetParent(parent);
            Zone(root, "The Resting Place", "Where the caravan stopped, and bled", CampMain.x, CampMain.y, 22f);
            Zone(root, "The Mountain Road", "The Empire's road over the pilgrims' way", 0f, -80f, 14f);
            var end = new Vector2(_caveMouth.x, _caveMouth.z);
            Zone(root, "The Cave", "Where the light dies", end.x, end.y, 10f);
            var tp = Roads[Roads.Count - 1].Pts;
            var top = tp[Mathf.Max(0, tp.Count - 12)];
            Zone(root, "The Summit", "A place that should have stayed forgotten", top.x, top.z, 8f);
            Zone(root, "The Ruined Temple", "Moonlight through a broken roof", TemplePos.x, TemplePos.y, 30f);
        }

        static void Zone(Transform parent, string title, string subtitle, float x, float z, float radius)
        {
            var go = new GameObject("Zone_" + title);
            go.transform.SetParent(parent);
            go.transform.position = OnGround(x, z);
            var t = go.AddComponent<AreaTitleTrigger>();
            t.title = title;
            t.subtitle = subtitle;
            t.radius = radius;
        }

        // ---------------------------------------------------------------------
        // Player, systems, lighting, sky
        // ---------------------------------------------------------------------

        static Vector2? _spawnXZ;
        static string _areaName = "The Winter Mountain", _areaSubtitle = "A caravan beneath the peak";

        static void BuildPlayerAndSystems()
        {
            var spawn = new GameObject("PlayerSpawn").transform;
            var sp = _spawnXZ ?? CampMain + new Vector2(2f, -6f);
            spawn.position = OnGround(sp.x, sp.y, 0.15f);
            spawn.rotation = Quaternion.identity;      // facing north: the mountain

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dormant/Prefabs/PlayerPaladin.prefab");
            if (prefab == null) prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dormant/Prefabs/Player.prefab");
            GameObject body = null;
            if (prefab != null)
            {
                var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var tpc = player.GetComponentInChildren<StarterAssets.ThirdPersonController>(true);
                body = tpc != null ? tpc.gameObject : player;
                body.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            }
            else Debug.LogWarning("[Dormant] No player prefab found.");

            var systems = new GameObject("_Systems");
            var hudGo = new GameObject("HUD", typeof(PlayerHUD));
            hudGo.transform.SetParent(systems.transform);
            var mgrGo = new GameObject("GameplayManager", typeof(GameplayManager));
            mgrGo.transform.SetParent(systems.transform);
            var so = new SerializedObject(mgrGo.GetComponent<GameplayManager>());
            SetString(so, "areaName", _areaName);
            SetString(so, "areaSubtitle", _areaSubtitle);
            SetRef(so, "playerSpawn", spawn);
            SetRef(so, "player", body);
            SetRef(so, "hud", hudGo.GetComponent<PlayerHUD>());
            so.ApplyModifiedPropertiesWithoutUndo();
            new GameObject("HotbarUI", typeof(HotbarUI)).transform.SetParent(systems.transform);
            new GameObject("InventoryUI", typeof(InventoryUI)).transform.SetParent(systems.transform);
            new GameObject("StatusRunesUI", typeof(StatusRunesUI)).transform.SetParent(systems.transform);
        }

        static void SetString(SerializedObject so, string prop, string value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.stringValue = value;
        }

        static void SetRef(SerializedObject so, string prop, Object value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.objectReferenceValue = value;
        }

        static void SetupLighting()
        {
            var moon = new GameObject("Moonlight", typeof(Light)).GetComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.56f, 0.66f, 1f);
            moon.intensity = 1.5f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.85f;
            moon.transform.rotation = Quaternion.Euler(34f, -28f, 0f);   // from the south-east: lights the road face, the shadow peak stays dark
            RenderSettings.sun = moon;
            RenderSettings.skybox = SkyMaterial();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.29f, 0.46f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.19f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.11f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0042f;
            RenderSettings.fogColor = new Color(0.10f, 0.13f, 0.24f);
        }

        /// <summary>A generated starry night sky with a glowing ring of cloud, after the first reference picture.</summary>
        static Material SkyMaterial()
        {
            string texPath = $"{TexDir}/night_sky.png";
            if (!File.Exists(Path.GetFullPath(texPath)))
            {
                const int W = 2048, H = 1024;
                var rnd = new System.Random(5);
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float v = (y + 0.5f) / H;                    // 0 = straight down, 1 = straight up
                        float elev = (v - 0.5f) * 2f;
                        Color c;
                        if (elev < 0f) c = Color.Lerp(new Color(0.11f, 0.13f, 0.24f), new Color(0.02f, 0.025f, 0.05f), Mathf.Clamp01(-elev * 4f));
                        else c = Color.Lerp(new Color(0.13f, 0.17f, 0.34f), new Color(0.015f, 0.025f, 0.08f), Mathf.Pow(Mathf.Clamp01(elev * 1.6f), 0.7f));
                        // the glowing swirl: a halo ring with a dark eye, north and high
                        float u = (x + 0.5f) / W;
                        float du = Mathf.DeltaAngle(u * 360f, 180f) / 360f * 2f, dv = v - 0.76f;
                        float rr = Mathf.Sqrt(du * du + dv * dv * 1.4f);
                        float swirl = Mathf.PerlinNoise(u * 18f + Mathf.Atan2(dv, du) * 1.5f, v * 9f + rr * 14f);
                        float halo = Mathf.Exp(-Mathf.Pow((rr - 0.035f) / 0.018f, 2f)) * 0.9f + Mathf.Exp(-rr * rr / 0.012f) * 0.45f * swirl;
                        float eye = Mathf.Exp(-rr * rr / 0.00006f);
                        c += new Color(0.55f, 0.62f, 0.85f) * halo;
                        c = Color.Lerp(c, Color.black, eye);
                        // milky band
                        float band = Mathf.Exp(-Mathf.Pow((v - 0.62f - 0.12f * Mathf.Sin(u * Mathf.PI * 2f)) / 0.08f, 2f)) * Mathf.PerlinNoise(u * 40f, v * 20f);
                        c += new Color(0.10f, 0.11f, 0.18f) * band * Mathf.Clamp01(elev * 5f);
                        px[y * W + x] = c;
                    }
                // stars
                for (int i = 0; i < 4200; i++)
                {
                    int x = rnd.Next(W), y = H / 2 + 6 + rnd.Next(H / 2 - 6);
                    float b = Mathf.Pow((float)rnd.NextDouble(), 3f);
                    var star = new Color(0.75f + 0.25f * b, 0.8f + 0.2f * b, 1f) * (0.35f + 1.2f * b);
                    var idx = y * W + x;
                    px[idx] = (Color)px[idx] + star;
                    if (b > 0.6f)
                        foreach (var o in new[] { 1, -1, W, -W })
                        {
                            int j = idx + o;
                            if (j >= 0 && j < px.Length) px[j] = (Color)px[j] + star * 0.35f;
                        }
                }
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                File.WriteAllBytes(Path.GetFullPath(texPath), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
                imp.mipmapEnabled = false;
                imp.wrapModeU = TextureWrapMode.Repeat;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.maxTextureSize = 4096;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }

            string path = $"{MatDir}/WinterMountain_Sky.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetFloat("_Mapping", 1f);
            mat.SetFloat("_Exposure", 1.15f);
            mat.SetFloat("_Rotation", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void AddVolume()
        {
            var source = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfile);
            if (source == null) return;
            string path = Dir + "/WinterMountain_Post.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(PostProfile, path);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) return;
            if (profile.TryGet(out ColorAdjustments grade))
            {
                grade.contrast.Override(12f);
                grade.postExposure.Override(0.55f);
            }
            if (!profile.TryGet(out Bloom bloom)) { bloom = profile.Add<Bloom>(true); AssetDatabase.AddObjectToAsset(bloom, profile); }
            bloom.active = true;
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.65f);
            EditorUtility.SetDirty(profile);
            var vol = new GameObject("Global Volume", typeof(Volume)).GetComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        static void AddAudioDirector(string musicFile)
        {
            var go = new GameObject("SceneAudioDirector");
            var director = go.AddComponent<SceneAudioDirector>();
            var so = new SerializedObject(director);
            SetRef(so, "musicLoop", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/" + musicFile));
            SetRef(so, "uiClick", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/SFX_PositiveSound01.ogg"));
            var amb = so.FindProperty("ambientVolume"); if (amb != null) amb.floatValue = 0.16f;
            var mus = so.FindProperty("musicVolume"); if (mus != null) mus.floatValue = 0.12f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void RegisterInBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == ScenePath)) list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ---------------------------------------------------------------------
        // Map shots: a top-down map and a few views, saved to <project>/MapShots
        // ---------------------------------------------------------------------

        [MenuItem("Dormant/Winter Mountain/Capture Map Shots")]
        public static void CaptureShots()
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            Directory.CreateDirectory(ShotDir);
            var terrain = Object.FindAnyObjectByType<Terrain>();
            float H(float x, float z) => terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 0f;

            // top-down: flat bright ambient and no fog so the layout reads like a map
            var fog = RenderSettings.fog;
            var mode = RenderSettings.ambientMode;
            var amb = RenderSettings.ambientLight;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.75f, 0.8f, 0.92f);
            Shot("WinterMountain_Map.png", new Vector3(0f, 400f, 60f), Quaternion.Euler(90f, 0f, 0f), 2048, 2048, ortho: 260f);
            RenderSettings.fog = fog;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = amb;

            var campCam = new Vector3(6f, H(6f, CampMain.y + 28f) + 5f, CampMain.y + 28f);
            Shot("WinterMountain_Camp.png", campCam, Quaternion.LookRotation(new Vector3(0f, H(0f, CampMain.y) + 1f, CampMain.y) - campCam), 1920, 1080);
            var bfCam = new Vector3(-48f, H(-48f, BattleMinZ - 8f) + 9f, BattleMinZ - 8f);
            Shot("WinterMountain_Battlefield.png", bfCam, Quaternion.LookRotation(new Vector3(10f, 2f, (BattleMinZ + BattleMaxZ) * 0.5f + 8f) - bfCam), 1920, 1080);
            var fireGo = GameObject.Find("Camp_Caravan/Campfire");
            if (fireGo != null)
            {
                var fp = fireGo.transform.position;
                Shot("WinterMountain_Fire.png", fp + new Vector3(2.2f, 1.7f, -4.2f), Quaternion.LookRotation(fp + Vector3.up * 0.8f - (fp + new Vector3(2.2f, 1.7f, -4.2f))), 1920, 1080);
            }
            Shot("WinterMountain_Overview.png", new Vector3(-150f, 95f, -150f), Quaternion.Euler(14f, 42f, 0f), 1920, 1080);

            var ledge = GameObject.Find("Zone_The Summit Cave");
            var view = GameObject.Find("Zone_The Shadow Peak");
            if (ledge != null && view != null)
            {
                var into = ledge.transform.position - view.transform.position;
                into.y = 0f;
                into.Normalize();
                var p = view.transform.position - into * 6f + Vector3.up * 3.5f;
                Shot("WinterMountain_CaveMouth.png", p, Quaternion.LookRotation(into) * Quaternion.Euler(8f, 0f, 0f), 1920, 1080);
                var p2 = ledge.transform.position + into * 4f + Vector3.up * 2.5f;
                Shot("WinterMountain_ToShadowPeak.png", p2, Quaternion.LookRotation(-into) * Quaternion.Euler(-6f, 0f, 0f), 1920, 1080);
                Shot("WinterMountain_CaveInside.png", ledge.transform.position + into * 12f + Vector3.up * 2f, Quaternion.LookRotation(into) * Quaternion.Euler(6f, 0f, 0f), 1920, 1080);
            }
            var templeZone = GameObject.Find("Zone_The Shadow Temple");
            var stairFoot = GameObject.Find("TempleStairFoot");
            if (templeZone != null && stairFoot != null)
            {
                var tc = templeZone.transform.position;
                var fwd = stairFoot.transform.position - tc;
                fwd.y = 0f;
                fwd.Normalize();
                var right = Vector3.Cross(Vector3.up, fwd);
                var outside = stairFoot.transform.position + fwd * 30f + right * 12f + Vector3.up * 16f;
                Shot("WinterMountain_Temple.png", outside, Quaternion.LookRotation(tc + Vector3.up * 8f - outside), 1920, 1080);
                var aerial = tc + fwd * 95f + right * 60f + Vector3.up * 60f;
                Shot("WinterMountain_TempleAerial.png", aerial, Quaternion.LookRotation(tc + fwd * 25f - aerial), 1920, 1080);
                var hall = tc + fwd * 12f + Vector3.up * 6.5f;
                var inside = tc - fwd * 9f + Vector3.up * 5.4f;
                Shot("WinterMountain_TempleHall.png", hall, Quaternion.LookRotation(inside - hall), 1920, 1080);
            }
            var caveZone = GameObject.Find("Zone_The Summit Cave");
            if (caveZone != null && ledge != null && view != null)
            {
                var into2 = ledge.transform.position - view.transform.position;
                into2.y = 0f;
                into2.Normalize();
                var deep = ledge.transform.position + into2 * 6f + Vector3.up * 3f;
                Shot("WinterMountain_CaveInside.png", deep, Quaternion.LookRotation(into2 + Vector3.down * 0.05f), 1920, 1080);
            }
            Debug.Log("[Dormant] Map shots saved to " + Path.GetFullPath(ShotDir));
        }

        static void Shot(string file, Vector3 pos, Quaternion rot, int w, int h, float ortho = 0f)
        {
            var go = new GameObject("_ShotCamera", typeof(Camera));
            try
            {
                var cam = go.GetComponent<Camera>();
                go.transform.SetPositionAndRotation(pos, rot);
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.farClipPlane = 1500f;
                cam.nearClipPlane = 0.2f;
                cam.fieldOfView = 55f;
                if (ortho > 0f) { cam.orthographic = true; cam.orthographicSize = ortho; }
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = ortho <= 0f;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(ShotDir, file), tex.EncodeToPNG());
                cam.targetTexture = null;
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ---------------------------------------------------------------------
        // The great stair: from the valley up the face of the temple's rock table
        // ---------------------------------------------------------------------

        /// <summary>
        /// The secret way up: a narrow, steep stair cut into the table's cliff on the mountain side, unlit and half-ruined.
        /// It starts just off the mountain road, screened by pines (see BuildPines).
        /// </summary>
        static void BuildTempleStairs(Transform parent)
        {
            var root = new GameObject("TempleStairs").transform;
            root.SetParent(parent);
            var stone = TexSetSurface("StairStone", "rock_face_03", new Color(0.46f, 0.45f, 0.52f), true, 2.5f, 0.45f, 1.2f);
            var dir = new Vector3(TempleDir.x, 0f, TempleDir.y);
            var right = new Vector3(dir.z, 0f, -dir.x);
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var edge = new Vector3(TemplePos.x, 0f, TemplePos.y) + dir * TempleTopR;
            float baseY = _stairFootY - 1.5f;

            var head = Prim(PrimitiveType.Cube, "StairHead", root, edge - dir * 2f + Vector3.up * ((TempleTopH + baseY) * 0.5f), new Vector3(StairWidth + 1f, TempleTopH - baseY, 4f), stone);
            head.transform.rotation = rot;

            float top = TempleTopH, d = 0f;
            int i = 0;
            Vector3 foot = edge;
            while (i < 200)
            {
                var c = edge + dir * (d + StairRun * 0.5f);
                if (d > 1f && (top <= Height(c.x, c.z) + 0.15f || RoadDistance(c.x, c.z) < 1f)) break;     // reached the ground (or the road)
                bool broken = i % 9 == 4 || i % 13 == 7;
                var step = Prim(PrimitiveType.Cube, broken ? "BrokenStep" : "Step", root,
                    c + Vector3.up * ((top - (broken ? 0.25f : 0f) + baseY) * 0.5f), new Vector3(StairWidth * (broken ? R(0.55f, 0.8f) : 1f), top - (broken ? 0.25f : 0f) - baseY, StairRun + 0.02f), stone);
                step.transform.rotation = rot * Quaternion.Euler(0f, 0f, broken ? R(-4f, 4f) : 0f);
                if (broken)
                    for (int k = 0; k < 2; k++)
                        Prim(PrimitiveType.Cube, "StepRubble", root, c + right * R(-StairWidth, StairWidth) * 0.6f + Vector3.up * (top - R(0.5f, 3f)),
                            Vector3.one * R(0.25f, 0.6f), stone).transform.rotation = Quaternion.Euler(R(0f, 90f), R(0f, 360f), R(0f, 90f));
                d += StairRun;
                top -= StairRise;
                foot = edge + dir * d;
                i++;
            }
            var marker = new GameObject("TempleStairFoot");
            marker.transform.SetParent(root, false);
            marker.transform.position = new Vector3(foot.x, Height(foot.x, foot.z), foot.z);
            _stairFoot = new Vector2(foot.x, foot.z);
            Vary(root.gameObject, 0.85f, 1.1f);
        }

        // ---------------------------------------------------------------------
        // The battlefield: churned snow between the camps and the mountain, littered with what the fight left
        // ---------------------------------------------------------------------

        static bool BattleSpot(float r, out float x, out float z)
        {
            for (int i = 0; i < 40; i++)
            {
                x = R(-BattleHalfX + 4f, BattleHalfX - 4f);
                z = R(BattleMinZ + 4f, BattleMaxZ - 4f);
                if (RoadDistance(x, z) < 2.5f || !Free(x, z, r)) continue;
                return true;
            }
            x = z = 0f;
            return false;
        }

        /// <summary>The fight area by the spawn: open snow, no trees, only old swords left standing in the ground.</summary>
        static void BuildBattlefield(Transform parent)
        {
            var root = new GameObject("FightArea").transform;
            root.SetParent(parent);
            var wood = WoodMat;
            var iron = TexSetSurface("RustyIron", "rock_face_03", new Color(0.3f, 0.27f, 0.25f), true, 0.6f, 0.15f, 1.6f);
            for (int i = 0; i < 32; i++)
            {
                if (!BattleSpot(0.8f, out float x, out float z)) continue;
                var t2 = Quaternion.Euler(R(-14f, 14f), R(0f, 360f), R(-14f, 14f));
                bool lying = i % 4 == 3;
                if (lying) t2 = Quaternion.Euler(0f, R(0f, 360f), 88f);
                var basePos = OnGround(x, z, lying ? 0.04f : -0.25f);
                var bl = Prim(PrimitiveType.Cube, "SwordBlade", root, basePos + t2 * Vector3.up * 0.45f, new Vector3(0.07f, 0.9f, 0.015f), iron);
                bl.transform.rotation = t2;
                Object.DestroyImmediate(bl.GetComponent<Collider>());
                var gd = Prim(PrimitiveType.Cube, "SwordGuard", root, basePos + t2 * Vector3.up * 0.92f, new Vector3(0.3f, 0.045f, 0.05f), iron);
                gd.transform.rotation = t2;
                Object.DestroyImmediate(gd.GetComponent<Collider>());
                var gr = Prim(PrimitiveType.Cylinder, "SwordGrip", root, basePos + t2 * Vector3.up * 1.05f, new Vector3(0.035f, 0.1f, 0.035f), wood);
                gr.transform.rotation = t2;
                Object.DestroyImmediate(gr.GetComponent<Collider>());
                var pm = Prim(PrimitiveType.Sphere, "Pommel", root, basePos + t2 * Vector3.up * 1.17f, Vector3.one * 0.06f, iron);
                Object.DestroyImmediate(pm.GetComponent<Collider>());
            }
        }

        /// <summary>
        /// The resting place tells its story: swords dropped in the snow, blood, Bloodbane bushes where it was spilled,
        /// a broken wagon, wagon tracks running on up the road, and big rocks and ice round the exposed ground.
        /// </summary>
        static void BuildRestingPlaceStory(Transform parent)
        {
            var root = new GameObject("RestingPlaceStory").transform;
            root.SetParent(parent);
            var wood = WoodMat;
            var iron = TexSetSurface("RustyIron", "rock_face_03", new Color(0.3f, 0.27f, 0.25f), true, 0.6f, 0.15f, 1.6f);
            var blood = Mat("BloodSnow", new Color(0.36f, 0.03f, 0.04f), null, 1f, 0.45f, null);
            var leaf = Mat("BloodbaneLeaf", new Color(0.06f, 0.1f, 0.07f), null, 1f, 0.2f, null);
            var berry = Mat("BloodbaneBerry", new Color(0.5f, 0.02f, 0.04f), null, 1f, 0.7f, new Color(0.12f, 0f, 0f));
            var ice = Mat("Ice", new Color(0.62f, 0.72f, 0.85f), null, 1f, 0.92f, null);
            var mud = Mat("WagonTrack", new Color(0.16f, 0.15f, 0.15f), null, 1f, 0.2f, null);
            var c = CampMain;

            Vector2 Spot(float r0, float r1)
            {
                for (int i = 0; i < 40; i++)
                {
                    float a = R(0f, Mathf.PI * 2f);
                    var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R(r0, r1);
                    if (RoadDistance(p.x, p.y) < 1.5f) continue;
                    return p;
                }
                return c + new Vector2(r1, 0f);
            }

            // swords where the fight was, most stuck upright, some lying
            for (int i = 0; i < 26; i++)
            {
                var p = Spot(6f, 34f);
                var t2 = Quaternion.Euler(R(-14f, 14f), R(0f, 360f), R(-14f, 14f));
                bool lying = i % 3 == 2;
                if (lying) t2 = Quaternion.Euler(0f, R(0f, 360f), 88f);
                var basePos = OnGround(p.x, p.y, lying ? 0.04f : -0.25f);
                var bl = Prim(PrimitiveType.Cube, "SwordBlade", root, basePos + t2 * Vector3.up * 0.45f, new Vector3(0.07f, 0.9f, 0.015f), iron);
                bl.transform.rotation = t2;
                Object.DestroyImmediate(bl.GetComponent<Collider>());
                var gd = Prim(PrimitiveType.Cube, "SwordGuard", root, basePos + t2 * Vector3.up * 0.92f, new Vector3(0.3f, 0.045f, 0.05f), iron);
                gd.transform.rotation = t2;
                Object.DestroyImmediate(gd.GetComponent<Collider>());
                var gr = Prim(PrimitiveType.Cylinder, "SwordGrip", root, basePos + t2 * Vector3.up * 1.05f, new Vector3(0.035f, 0.1f, 0.035f), wood);
                gr.transform.rotation = t2;
                Object.DestroyImmediate(gr.GetComponent<Collider>());
                var pm = Prim(PrimitiveType.Sphere, "Pommel", root, basePos + t2 * Vector3.up * 1.17f, Vector3.one * 0.06f, iron);
                Object.DestroyImmediate(pm.GetComponent<Collider>());
            }

            // blood in the snow, and Bloodbane growing out of it
            for (int i = 0; i < 16; i++)
            {
                var p = Spot(3f, 30f);
                for (int k = 0; k < 3; k++)
                {
                    var q = p + new Vector2(R(-1.4f, 1.4f), R(-1.4f, 1.4f));
                    var stain = Prim(PrimitiveType.Cylinder, "BloodStain", root, OnGround(q.x, q.y, 0.01f), new Vector3(R(0.25f, 1.1f), 0.01f, R(0.2f, 0.7f)), blood);
                    stain.transform.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
                    Object.DestroyImmediate(stain.GetComponent<Collider>());
                }
                if (i % 2 == 0) Bloodbane(root, p + new Vector2(R(-1f, 1f), R(-1f, 1f)), leaf, berry);
            }
            // and a few Bloodbane bushes along the road above, where others fell
            var pts = Roads[0].Pts;
            for (int i = 0; i < 10; i++)
            {
                var a = pts[(int)R(0f, pts.Count - 2)];
                var side = new Vector2(R(-1f, 1f), R(-1f, 1f)).normalized * (RoadHalf + R(1f, 3f));
                var q = new Vector2(a.x, a.z) + side;
                if (RoadDistance(q.x, q.y) < RoadHalf * 0.5f) continue;
                Bloodbane(root, q, leaf, berry);
                var st = Prim(PrimitiveType.Cylinder, "BloodStain", root, OnGround(q.x, q.y, 0.01f), new Vector3(R(0.8f, 1.6f), 0.01f, R(0.6f, 1.2f)), blood);
                Object.DestroyImmediate(st.GetComponent<Collider>());
            }

            // a wagon that will not leave: tipped on its side, a wheel off
            var wp = Spot(16f, 22f);
            var wreck = Wagon(root, wp, R(0f, 360f), lit: false, seed: 9);
            if (wreck != null)
            {
                wreck.transform.rotation = Quaternion.Euler(R(-6f, 6f), wreck.transform.eulerAngles.y, 78f);
                wreck.transform.position = OnGround(wp.x, wp.y, 0.9f);
            }

            // wagon tracks running from the resting place up the road
            for (int i = 1; i < pts.Count && i < 40; i++)
            {
                var a = pts[i - 1];
                var b = pts[i];
                var d = new Vector2(b.x - a.x, b.z - a.z);
                float len = d.magnitude;
                if (len < 0.1f) continue;
                d /= len;
                var n = new Vector2(-d.y, d.x);
                foreach (float s2 in new[] { -0.85f, 0.85f })
                {
                    var m = new Vector2((a.x + b.x) * 0.5f, (a.z + b.z) * 0.5f) + n * s2;
                    var tr = Prim(PrimitiveType.Cube, "WagonTrack", root, OnGround(m.x, m.y, 0.015f), new Vector3(0.22f, 0.02f, len + 0.2f), mud);
                    tr.transform.rotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
                    Object.DestroyImmediate(tr.GetComponent<Collider>());
                }
            }

            // big rocks and ice round the exposed ground
            for (int i = 0; i < 16; i++)
            {
                var p = Spot(26f, 40f);
                if (!Free(p.x, p.y, 3f)) continue;
                Claim(p.x, p.y, 3f);
                PlaceRock(root, p.x, p.y, R(2f, 4.5f), RockMat);
                if (i % 2 == 0)
                    for (int k = 0; k < 4; k++)
                    {
                        var q = p + new Vector2(R(-2.5f, 2.5f), R(-2.5f, 2.5f));
                        var ic = MeshObj("IceShard", root, ConeMesh(), OnGround(q.x, q.y, -0.3f), Quaternion.Euler(R(-25f, 25f), R(0f, 360f), R(-25f, 25f)),
                            new Vector3(R(0.4f, 0.9f), R(1.2f, 3.2f), R(0.4f, 0.9f)), ice);
                    }
            }
        }

        static void Bloodbane(Transform parent, Vector2 p, Material leaf, Material berry)
        {
            var b = new GameObject("Bloodbane").transform;
            b.SetParent(parent);
            b.position = OnGround(p.x, p.y);
            for (int k = 0; k < 4; k++)
            {
                var l = Prim(PrimitiveType.Sphere, "Leaves", b, OnGround(p.x + R(-0.35f, 0.35f), p.y + R(-0.35f, 0.35f), R(0.15f, 0.35f)), new Vector3(R(0.45f, 0.75f), R(0.3f, 0.5f), R(0.45f, 0.75f)), leaf);
                Object.DestroyImmediate(l.GetComponent<Collider>());
            }
            for (int k = 0; k < 12; k++)
            {
                var be = Prim(PrimitiveType.Sphere, "Berry", b, OnGround(p.x + R(-0.5f, 0.5f), p.y + R(-0.5f, 0.5f), R(0.25f, 0.6f)), Vector3.one * R(0.06f, 0.1f), berry);
                Object.DestroyImmediate(be.GetComponent<Collider>());
            }
        }

        // ---------------------------------------------------------------------
        // Rocks: grey granite boulders in clusters, sitting in the ground, and outcrops on the slopes
        // ---------------------------------------------------------------------

        static void BuildBoulders(Transform parent)
        {
            var root = new GameObject("Boulders").transform;
            root.SetParent(parent);
            var rock = RockMat;
            int clusters = 0, tries = 0;
            while (clusters < 28 && tries++ < 3000)
            {
                float x = R(-185f, 185f), z = R(-148f, 215f);
                if (InBattlefield(x, z, 4f) || NearTemple(x, z, 6f) || Vector2.Distance(new Vector2(x, z), ShadowPeak) < ShadowR) continue;
                if (RoadDistance(x, z) < 4f || Slope(x, z) > 32f) continue;
                float big = R(2.8f, 5.5f);
                if (!Free(x, z, big)) continue;
                clusters++;
                Claim(x, z, big);
                PlaceRock(root, x, z, big, rock);
                int smalls = 2 + (int)R(0f, 3f);
                for (int k = 0; k < smalls; k++)
                {
                    float a = R(0f, Mathf.PI * 2f), dd = big * R(0.75f, 1.3f);
                    PlaceRock(root, x + Mathf.Cos(a) * dd, z + Mathf.Sin(a) * dd, big * R(0.25f, 0.5f), rock);
                }
            }
            // outcrops of real rock faces on the lower slopes
            int outcrops = 0;
            tries = 0;
            while (outcrops < 12 && tries++ < 3000)
            {
                float x = R(-180f, 180f), z = R(-30f, 240f);
                float h = Height(x, z), sl = Slope(x, z);
                if (h > 60f || sl < 14f || sl > 40f) continue;
                if (InBattlefield(x, z, 6f) || NearTemple(x, z, 8f) || RoadDistance(x, z) < 7f || !Free(x, z, 5f)) continue;
                outcrops++;
                Claim(x, z, 5f);
                bool one = outcrops % 2 == 0;
                PlaceModel(one ? "rock_face_01" : "rock_face_02", root, new Vector3(x, h - 1.5f, z), Quaternion.Euler(R(-6f, 6f), R(0f, 360f), R(-6f, 6f)), R(1f, 1.7f), rock);
            }
            // a few fallen trunks in the forest
            var trunkMat = ModelSurface("dead_tree_trunk_02", 0.6f, new Color(0.75f, 0.72f, 0.7f));
            int placed = 0;
            tries = 0;
            while (placed < 5 && tries++ < 500)
            {
                float x = R(-170f, 170f), z = R(-140f, 60f);
                if (InBattlefield(x, z, 4f) || RoadDistance(x, z) < 4f || Slope(x, z) > 14f || !Free(x, z, 3f)) continue;
                placed++;
                Claim(x, z, 3f);
                PlaceModel("dead_tree_trunk_02", root, OnGround(x, z, 0.1f), Quaternion.Euler(0f, R(0f, 360f), 0f), R(1.1f, 1.5f), trunkMat);
            }
        }

        /// <summary>One boulder of about `size` metres, sunk a fifth of its height into the ground so it never floats.</summary>
        static void PlaceRock(Transform root, float x, float z, float size, Material mat)
        {
            bool round = R(0f, 1f) < 0.5f;
            string id = round ? "boulder_01" : "rock_07";
            float native = round ? 1.83f : 0.32f;
            float s = size / native;
            var go = PlaceModel(id, root, new Vector3(x, Height(x, z), z), Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)), s, mat);
            if (go == null) return;
            if (!round) go.transform.localScale = new Vector3(s, s * R(1.4f, 2f), s);
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float half = Mathf.Max(b.extents.x, b.extents.z) * 0.7f;
            float ground = Mathf.Min(Mathf.Min(Height(x - half, z), Height(x + half, z)), Mathf.Min(Height(x, z - half), Height(x, z + half)));
            go.transform.position += Vector3.up * (ground - b.size.y * 0.2f - b.min.y);
        }

        // ---------------------------------------------------------------------
        // The Shadow Temple: a ruined classical complex on the shadow mountain's flat summit.
        // Layout after the first reference (great hall, wings, front pavilions, four towers, grand stair),
        // detail after the second (columns, pediments, flat roof with balustrade, a domed cupola).
        // Its roof has partly fallen in: moonlight comes through the holes into the dark hall.
        // Local frame: x right, z towards the road (the front), y up from the plateau.
        // ---------------------------------------------------------------------

        static Transform _temple;
        static Quaternion _templeRot;
        static Vector3 _templeOrigin;
        static Material _wallMat, _marbleMat, _roofMat, _voidMat, _debrisMat;
        const float TB = 2.4f;       // podium top: the floor of the temple

        static Vector3 TW(Vector3 local) => _templeOrigin + _templeRot * local;

        static GameObject TBox(string name, Vector3 c, Vector3 size, Material m, float yaw = 0f, float pitch = 0f, float roll = 0f)
        {
            var g = Prim(PrimitiveType.Cube, name, _temple, TW(c), size, m);
            g.transform.rotation = _templeRot * Quaternion.Euler(pitch, yaw, roll);
            return g;
        }

        static GameObject TPrism(string name, Vector3 baseCentre, Vector3 size, Material m, float yaw = 0f)
        {
            var g = MeshObj(name, _temple, PrismMesh(), TW(baseCentre), _templeRot * Quaternion.Euler(0f, yaw, 0f), size, m);
            g.AddComponent<MeshCollider>().sharedMesh = PrismMesh();
            return g;
        }

        /// <summary>A column: plinth, shaft, capital. Broken columns stop short with a jagged top and drop pieces beside them.</summary>
        static void TColumn(Vector3 b, float height, float radius, bool broken = false)
        {
            TBox("Plinth", b + new Vector3(0f, 0.3f, 0f), new Vector3(radius * 2.5f, 0.6f, radius * 2.5f), _marbleMat);
            float shaft = height - (broken ? 0.6f : 1.3f);
            var s = Prim(PrimitiveType.Cylinder, "Shaft", _temple, TW(b + new Vector3(0f, 0.6f + shaft * 0.5f, 0f)), new Vector3(radius * 2f, shaft * 0.5f, radius * 2f), _marbleMat);
            s.transform.rotation = _templeRot;
            if (!broken)
                TBox("Capital", b + new Vector3(0f, height - 0.35f, 0f), new Vector3(radius * 2.7f, 0.7f, radius * 2.7f), _marbleMat);
            else
            {
                TBox("BrokenTop", b + new Vector3(R(-0.2f, 0.2f), 0.6f + shaft + 0.1f, R(-0.2f, 0.2f)), new Vector3(radius * 1.6f, 0.5f, radius * 1.3f), _marbleMat, R(0f, 90f), R(-20f, 20f), R(-20f, 20f));
                for (int i = 0; i < 3; i++)
                    TBox("Chunk", b + new Vector3(R(-2.5f, 2.5f), 0.3f, R(-2.5f, 2.5f)), Vector3.one * R(0.4f, 0.9f), _marbleMat, R(0f, 90f), R(-25f, 25f), R(-25f, 25f));
            }
        }

        static void TFallenColumn(Vector3 b, float length, float radius, float yaw)
        {
            var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float seg = length / 3f, t = 0f;
            for (int i = 0; i < 3; i++)
            {
                var c = b + dir * (t + seg * 0.5f) + new Vector3(0f, radius, 0f);
                var s = Prim(PrimitiveType.Cylinder, "FallenDrum", _temple, TW(c), new Vector3(radius * 2f, seg * 0.46f, radius * 2f), _marbleMat);
                s.transform.rotation = _templeRot * Quaternion.Euler(0f, yaw + R(-8f, 8f), 0f) * Quaternion.Euler(90f, 0f, 0f);
                t += seg + R(0.2f, 0.9f);
            }
        }

        /// <summary>Flat-roofed block with a cornice and a row of balusters on the roof edge; returns the roof top height.</summary>
        static float TBalustrade(Vector3 centre, float width, float depth, float y, int skipSide = -1)
        {
            for (int side = 0; side < 4; side++)
            {
                if (side == skipSide) continue;
                bool alongX = side < 2;
                float len = alongX ? width : depth;
                float off = (alongX ? depth : width) * 0.5f - 0.3f;
                var n = alongX ? new Vector3(0f, 0f, side == 0 ? off : -off) : new Vector3(side == 2 ? off : -off, 0f, 0f);
                var axis = alongX ? Vector3.right : Vector3.forward;
                TBox("Rail", centre + n + new Vector3(0f, y + 1.15f, 0f), alongX ? new Vector3(len, 0.25f, 0.5f) : new Vector3(0.5f, 0.25f, len), _marbleMat);
                int count = Mathf.FloorToInt(len / 0.9f);
                for (int i = 0; i <= count; i++)
                {
                    var p = centre + n + axis * (-len * 0.5f + i * len / count) + new Vector3(0f, y + 0.5f, 0f);
                    var b = Prim(PrimitiveType.Cylinder, "Baluster", _temple, TW(p), new Vector3(0.28f, 0.5f, 0.28f), _marbleMat);
                    b.transform.rotation = _templeRot;
                    Object.DestroyImmediate(b.GetComponent<Collider>());
                }
            }
            return y + 1.3f;
        }

        static void BuildShadowTemple(Transform parent, Vector2 frontDir, Vector3? origin = null)
        {
            _temple = new GameObject("ShadowTemple").transform;
            _temple.SetParent(parent);
            _templeOrigin = origin ?? OnGround(TemplePos.x, TemplePos.y);
            _templeRot = Quaternion.LookRotation(new Vector3(frontDir.x, 0f, frontDir.y), Vector3.up);
            _wallMat = TempleMat;
            _marbleMat = TexSetSurface("DarkMarble", "rock_face_03", new Color(0.44f, 0.42f, 0.5f), true, 2.5f, 0.14f, 1.5f);
            _roofMat = TexSetSurface("ShadowRoof", "roof_slates_02", new Color(0.52f, 0.52f, 0.6f), true, 2.2f, 0.3f);
            _debrisMat = TexSetSurface("ShadowRoofDebris", "roof_slates_02", new Color(0.5f, 0.5f, 0.58f), true, 2.2f, 0f);    // indoors: no snow
            _voidMat = Mat("TempleVoid", new Color(0.01f, 0.01f, 0.015f), null, 1f, 0f, null);

            // ---- podium and the grand stair
            TBox("Podium", new Vector3(0f, 0.3f, -1f), new Vector3(70f, 1.8f, 56f), _marbleMat);
            TBox("PodiumUpper", new Vector3(0f, 1.8f, -2f), new Vector3(64f, 1.2f, 50f), _marbleMat);
            for (int i = 0; i < 7; i++)
            {
                float top = TB - i * 0.34f;
                TBox("Step", new Vector3(0f, (top - 0.6f) * 0.5f, 23.4f + i * 0.85f), new Vector3(26f, top + 0.6f, 0.85f), _marbleMat);
            }
            foreach (float s in new[] { -1f, 1f })
                TBox("StairCheek", new Vector3(s * 13.6f, 1.3f, 25.8f), new Vector3(1.2f, 2.6f, 6.2f), _marbleMat);

            BuildGreatHall();
            foreach (float s in new[] { -1f, 1f })
            {
                BuildWing(s, collapsed: s > 0f);
                BuildPavilion(new Vector3(s * 22f, 0f, 15f));
                BuildTower(new Vector3(s * 31f, 0f, 6f), 8f, 24f, broken: false);
                BuildTower(new Vector3(s * 21f, 0f, -21f), 7f, 20f, broken: s < 0f);
            }

            // rubble outside: fallen blocks around the broken tower and the collapsed wing
            for (int i = 0; i < 26; i++)
            {
                var p = new Vector3(R(-34f, 34f), TB, R(-26f, 24f));
                if (Mathf.Abs(p.x) < 14f && p.z > -25f && p.z < 15f) continue;     // not inside the hall
                TBox("Rubble", p + new Vector3(0f, 0.2f, 0f), new Vector3(R(0.4f, 1.6f), R(0.3f, 1f), R(0.4f, 1.6f)), i % 3 == 0 ? _wallMat : _marbleMat, R(0f, 90f), R(-15f, 15f), R(-15f, 15f));
            }

            var dust = new GameObject("HallDust");
            dust.transform.SetParent(_temple, false);
            dust.transform.position = TW(new Vector3(0f, TB + 7f, -9f));
            var fd = dust.AddComponent<FloatingDust>();
            var so = new SerializedObject(fd);
            var box = so.FindProperty("boxSize"); if (box != null) box.vector3Value = new Vector3(24f, 13f, 28f);
            var col = so.FindProperty("colour"); if (col != null) col.colorValue = new Color(0.8f, 0.86f, 1f, 0.16f);
            var cnt = so.FindProperty("count"); if (cnt != null) cnt.intValue = 160;
            so.ApplyModifiedPropertiesWithoutUndo();

            // a faint cold glow round the cupola so the silhouette reads against the night
            var glow = new GameObject("TempleGlow").AddComponent<Light>();
            glow.transform.SetParent(_temple, false);
            glow.transform.position = TW(new Vector3(0f, TB + 28f, -11f));
            glow.type = LightType.Point;
            glow.color = new Color(0.5f, 0.45f, 0.85f);
            glow.intensity = 6f;
            glow.range = 45f;
            glow.shadows = LightShadows.None;
            Vary(_temple.gameObject, 0.82f, 1.15f);
        }

        static void BuildGreatHall()
        {
            const float hx = 13f, zBack = -24f, zFront = 6f, wallH = 15f;

            // side walls: piers with tall window openings between them, a sill below and a band above
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i <= 6; i++)
                {
                    float z = zBack + i * 5f;
                    bool broken = (s < 0f && i == 2) || (s > 0f && i == 4);
                    float h = broken ? R(6f, 9f) : wallH;
                    TBox("Pier", new Vector3(s * hx, TB + h * 0.5f, z), new Vector3(1.8f, h, 2.2f), _wallMat);
                    if (i < 6)
                    {
                        TBox("Sill", new Vector3(s * hx, TB + 1.75f, z + 2.5f), new Vector3(1.3f, 3.5f, 5f), _wallMat);
                        bool gap = (s < 0f && (i == 1 || i == 2)) || (s > 0f && i == 4);
                        if (!gap) TBox("Band", new Vector3(s * hx, TB + wallH - 1.5f, z + 2.5f), new Vector3(1.3f, 3f, 5f), _wallMat);
                    }
                }
            TBox("BackWall", new Vector3(0f, TB + wallH * 0.5f, zBack), new Vector3(2f * hx + 1.6f, wallH, 1.4f), _wallMat);
            foreach (float s in new[] { -1f, 1f })
                TBox("FrontWall", new Vector3(s * 8.25f, TB + wallH * 0.5f, zFront), new Vector3(9.5f, wallH, 1.4f), _wallMat);
            TBox("DoorLintel", new Vector3(0f, TB + 12.5f, zFront), new Vector3(7.2f, 5f, 1.4f), _wallMat);

            // the hall inside: tall statues of forgotten gods on plinths down both sides, facing the aisle,
            // a round dais under the dome, and a doorway of pale light in the back wall
            var statueMat = ModelSurface("gothic_statue", 0.32f, new Color(0.52f, 0.55f, 0.64f));
            for (int i = 0; i < 4; i++)
                foreach (float s in new[] { -1f, 1f })
                {
                    float z = -19f + i * 6f;
                    TBox("Plinth", new Vector3(s * 8.6f, TB + 0.7f, z), new Vector3(3.4f, 1.4f, 3.4f), _marbleMat);
                    TBox("PlinthCap", new Vector3(s * 8.6f, TB + 1.5f, z), new Vector3(3.8f, 0.2f, 3.8f), _marbleMat);
                    var st = PlaceModel("gothic_statue", _temple, TW(new Vector3(s * 8.6f, TB + 1.6f, z)), Quaternion.identity, 1f, statueMat);
                    if (st != null)
                    {
                        var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PH}/Models/gothic_statue/gothic_statue.fbx").transform;
                        st.transform.rotation = _templeRot * Quaternion.Euler(0f, s > 0f ? -90f : 90f, 0f) * src.localRotation;
                        st.transform.localScale = src.localScale;
                    }
                    if (st != null)
                    {
                        FitHeight(st, 6.6f, TW(new Vector3(0f, TB + 1.6f, 0f)).y);
                        Vary(st, 0.85f, 1.1f);
                    }
                }
            TFallenColumn(new Vector3(-3.5f, TB, 0f), 9f, 0.7f, R(20f, 50f));
            for (int i = 0; i < 4; i++)
                foreach (float s in new[] { -1f, 1f })
                {
                    var cb = new Vector3(s * 4.6f, TB, -22f + i * 6f);
                    if (s > 0f && i == 2) { TFallenColumn(cb + new Vector3(-0.4f, 0f, 0f), 11f, 0.62f, R(200f, 240f)); continue; }
                    bool broken = (s < 0f && i == 1) || (s > 0f && i == 3);
                    TColumn(cb, broken ? R(3f, 7f) : wallH - 1f, 0.62f, broken);
                }
            var groove = Mat("FloorGroove", new Color(0.05f, 0.05f, 0.08f), null, 1f, 0.3f, new Color(0.05f, 0.09f, 0.18f));
            foreach (float rr in new[] { 3.6f, 5.2f, 6.8f })
            {
                int n = Mathf.RoundToInt(rr * 6f);
                for (int k = 0; k < n; k++)
                {
                    float a = k / (float)n * 360f;
                    var c = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * rr, TB + 0.015f, -11f + Mathf.Cos(a * Mathf.Deg2Rad) * rr);
                    var g = TBox("FloorGroove", c, new Vector3(rr * 2f * Mathf.PI / n + 0.02f, 0.03f, 0.14f), groove, a);
                    Object.DestroyImmediate(g.GetComponent<Collider>());
                }
            }
            for (int k = 0; k < 8; k++)      // spokes
            {
                float a = k * 45f;
                var c = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 5.2f, TB + 0.016f, -11f + Mathf.Cos(a * Mathf.Deg2Rad) * 5.2f);
                var g = TBox("FloorGroove", c, new Vector3(0.12f, 0.03f, 3.2f), groove, a);
                Object.DestroyImmediate(g.GetComponent<Collider>());
            }
            foreach (float s in new[] { -1f, 1f })      // dark corridors leading off at the back corners
            {
                TBox("CorridorMouth", new Vector3(s * 9.5f, TB + 2.6f, zBack + 0.72f), new Vector3(2.8f, 5.2f, 0.06f), _voidMat);
                TBox("CorridorJamb", new Vector3(s * 9.5f - 1.8f, TB + 2.8f, zBack + 0.9f), new Vector3(0.8f, 5.6f, 0.8f), _marbleMat);
                TBox("CorridorJamb", new Vector3(s * 9.5f + 1.8f, TB + 2.8f, zBack + 0.9f), new Vector3(0.8f, 5.6f, 0.8f), _marbleMat);
                TBox("CorridorHead", new Vector3(s * 9.5f, TB + 5.9f, zBack + 0.9f), new Vector3(4.4f, 0.8f, 0.8f), _marbleMat);
            }
            TColumn(new Vector3(4.2f, TB, -2f), R(2.5f, 4f), 0.7f, true);
            var dais = Prim(PrimitiveType.Cylinder, "Dais", _temple, TW(new Vector3(0f, TB + 0.45f, -11f)), new Vector3(5f, 0.45f, 5f), _marbleMat);
            dais.transform.rotation = _templeRot;
            var daisTop = Prim(PrimitiveType.Cylinder, "DaisStone", _temple, TW(new Vector3(0f, TB + 1.2f, -11f)), new Vector3(2.2f, 0.3f, 1.4f), _wallMat);
            daisTop.transform.rotation = _templeRot;

            var glow = Mat("TempleDoorGlow", new Color(0.02f, 0.03f, 0.05f), null, 1f, 0f, new Color(2.4f, 3.1f, 4.2f));
            var door = TBox("DoorOfLight", new Vector3(0f, TB + 4.2f, zBack + 0.72f), new Vector3(4.2f, 8.4f, 0.06f), glow);
            Object.DestroyImmediate(door.GetComponent<Collider>());
            foreach (float s in new[] { -1f, 1f })
                TBox("DoorJamb", new Vector3(s * 2.75f, TB + 4.6f, zBack + 0.9f), new Vector3(1.1f, 9.2f, 1f), _marbleMat);
            TBox("DoorHead", new Vector3(0f, TB + 9.6f, zBack + 0.9f), new Vector3(6.6f, 1.2f, 1f), _marbleMat);
            var dl = new GameObject("DoorLight");
            dl.transform.SetParent(_temple, false);
            dl.transform.position = TW(new Vector3(0f, TB + 4f, zBack + 3f));
            var dlight = dl.AddComponent<Light>();
            dlight.type = LightType.Point;
            dlight.color = new Color(0.7f, 0.84f, 1f);
            dlight.intensity = 90f;
            dlight.range = 26f;
            dlight.shadows = LightShadows.Soft;

            // the roof: a grid of slabs, some fallen through. Under each hole: a moonbeam, and the slab lying broken on the floor
            float roofY = TB + wallH;
            var holes = new HashSet<int> { 1 * 6 + 4, 3 * 6 + 4, 0 * 6 + 2, 4 * 6 + 1, 2 * 6 + 5, 1 * 6 + 1 };
            for (int ix = 0; ix < 5; ix++)
                for (int iz = 0; iz < 6; iz++)
                {
                    var c = new Vector3(-11.2f + ix * 5.6f, roofY + 0.6f, zBack + 2.5f + iz * 5f);
                    if (holes.Contains(ix * 6 + iz))
                    {
                        Moonbeam(new Vector3(c.x, TB, c.z), roofY);
                        for (int k = 0; k < 2; k++)
                            TBox("FallenSlab", new Vector3(c.x + R(-1.8f, 1.8f), TB + 0.55f, c.z + R(-1.6f, 1.6f)), new Vector3(R(2f, 3.2f), 0.6f, R(1.6f, 2.6f)), _debrisMat, R(0f, 90f), R(-24f, 24f), R(-24f, 24f));
                        for (int k = 0; k < 8; k++)
                            TBox("Rubble", new Vector3(c.x + R(-3f, 3f), TB + 0.2f, c.z + R(-3f, 3f)), Vector3.one * R(0.25f, 0.9f), k % 2 == 0 ? _debrisMat : _marbleMat, R(0f, 90f), R(-30f, 30f), R(-30f, 30f));
                        if ((ix + iz) % 2 == 0)      // a beam still hangs across the hole
                            TBox("BrokenBeam", c + new Vector3(0f, -0.3f, 0f), new Vector3(0.6f, 0.6f, 5.4f), _debrisMat, R(-10f, 10f), R(-8f, 8f), 0f);
                        continue;
                    }
                    TBox("RoofSlab", c, new Vector3(5.62f, 1.2f, 5.02f), _roofMat);
                }
            // cornice round the roof and the balustrade on it
            TBox("CorniceFront", new Vector3(0f, roofY + 1.4f, zFront + 0.4f), new Vector3(2f * hx + 3f, 1f, 1.4f), _marbleMat);
            TBox("CorniceBack", new Vector3(0f, roofY + 1.4f, zBack - 0.4f), new Vector3(2f * hx + 3f, 1f, 1.4f), _marbleMat);
            foreach (float s in new[] { -1f, 1f })
                TBox("CorniceSide", new Vector3(s * (hx + 0.4f), roofY + 1.4f, (zBack + zFront) * 0.5f), new Vector3(1.4f, 1f, zFront - zBack + 2.2f), _marbleMat);
            TBalustrade(new Vector3(0f, 0f, (zBack + zFront) * 0.5f), 2f * hx + 2f, zFront - zBack + 2f, roofY + 1.9f);

            // the cupola: a ring of columns on a drum, a dome, a lantern with a spire
            var cc = new Vector3(0f, roofY + 1.2f, -11f);
            var drum = Prim(PrimitiveType.Cylinder, "Drum", _temple, TW(cc + new Vector3(0f, 0.6f, 0f)), new Vector3(13f, 0.6f, 13f), _marbleMat);
            drum.transform.rotation = _templeRot;
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f;
                var b = cc + new Vector3(Mathf.Cos(a) * 5.3f, 1.2f, Mathf.Sin(a) * 5.3f);
                if (i == 3) { TColumn(b, 2.5f, 0.42f, true); continue; }
                TColumn(b, 6f, 0.42f);
            }
            var ring = Prim(PrimitiveType.Cylinder, "RingBeam", _temple, TW(cc + new Vector3(0f, 7.6f, 0f)), new Vector3(12.4f, 0.4f, 12.4f), _marbleMat);
            ring.transform.rotation = _templeRot;
            var dome = Prim(PrimitiveType.Sphere, "Dome", _temple, TW(cc + new Vector3(0f, 8f, 0f)), new Vector3(11.6f, 9f, 11.6f), _roofMat);
            dome.transform.rotation = _templeRot;
            var lantern = Prim(PrimitiveType.Cylinder, "Lantern", _temple, TW(cc + new Vector3(0f, 13f, 0f)), new Vector3(2.2f, 1f, 2.2f), _marbleMat);
            lantern.transform.rotation = _templeRot;
            MeshObj("Spire", _temple, ConeMesh(), TW(cc + new Vector3(0f, 14f, 0f)), _templeRot, new Vector3(1.4f, 6f, 1.4f), _roofMat);

            // the portico: eight columns, an entablature and the pediment
            for (int i = 0; i < 8; i++)
                TColumn(new Vector3(-12.25f + i * 3.5f, TB, 12.6f), 13f, 0.8f, i == 6);
            TBox("PorticoBeam", new Vector3(-1.75f, TB + 14f, 10f), new Vector3(24.8f, 2f, 9.2f), _marbleMat);     // one end has dropped
            TBox("PorticoBeamFallen", new Vector3(12.2f, TB + 1.2f, 13.5f), new Vector3(4.5f, 1.6f, 2f), _marbleMat, R(10f, 30f), 0f, R(8f, 16f));
            TPrism("Pediment", new Vector3(0f, TB + 15f, 10f), new Vector3(28.4f, 6f, 9.2f), _roofMat);
            TBox("PedimentFace", new Vector3(0f, TB + 15.2f, 14.55f), new Vector3(26f, 0.4f, 0.1f), _marbleMat);

            CaveVolumeAt(_temple, "HallDarkness", TW(new Vector3(0f, TB + 7f, -9f)), _templeRot, new Vector3(2f * hx - 1f, 15f, zFront - zBack - 1f), -0.45f);
        }

        /// <summary>Scales a placed model so it stands `height` metres tall with its foot at baseY.</summary>
        static void FitHeight(GameObject go, float height, float baseY)
        {
            Bounds B()
            {
                var rs = go.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }
            var b0 = B();
            go.transform.localScale *= height / Mathf.Max(0.001f, b0.size.y);
            var b1 = B();
            go.transform.position += Vector3.up * (baseY - b1.min.y);
        }

        static void Moonbeam(Vector3 floor, float roofY)
        {
            // the light itself
            var lg = new GameObject("Moonlight_Spot");
            lg.transform.SetParent(_temple, false);
            lg.transform.position = TW(new Vector3(floor.x, roofY + 3f, floor.z));
            lg.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(0.74f, 0.81f, 1f);
            l.intensity = 420f;          // URP lights fall off with distance squared: ~18 m to the floor
            l.range = 30f;
            l.spotAngle = 30f;
            l.innerSpotAngle = 16f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 1f;

            // what the eye sees in the dust: three crossed soft planes
            var m = MoonbeamMaterial();
            float h = roofY - TB + 1.2f;
            for (int i = 0; i < 3; i++)
            {
                var q = MeshObj("Moonbeam", _temple, QuadMesh(), TW(new Vector3(floor.x, TB + h * 0.5f, floor.z)),
                    _templeRot * Quaternion.Euler(0f, i * 60f, 0f), new Vector3(4.6f, h, 1f), m);
                var r = q.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                q.isStatic = false;
            }
            // and where it lands
            var pool = MeshObj("MoonPool", _temple, QuadMesh(), TW(new Vector3(floor.x, TB + 0.03f, floor.z)),
                _templeRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(5.5f, 5.5f, 1f), MoonPoolMaterial());
            pool.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildWing(float s, bool collapsed)
        {
            float cx = s * 24f;
            const float w = 12f, zc = -7f, d = 18f, h = 10f;
            TBox("WingBody", new Vector3(cx, TB + h * 0.5f, zc), new Vector3(w, h, d), _wallMat);
            for (int i = 0; i < 3; i++)
                TBox("WingWindow", new Vector3(cx + s * (w * 0.5f + 0.05f), TB + 5.5f, zc - 5f + i * 5f), new Vector3(0.2f, 4.2f, 2.2f), _voidMat);
            TBox("WingDoor", new Vector3(cx, TB + 3f, zc + d * 0.5f + 0.05f), new Vector3(3f, 6f, 0.2f), _voidMat);
            // portico with a pediment
            for (int i = 0; i < 4; i++)
                TColumn(new Vector3(cx - 4.2f + i * 2.8f, TB, zc + d * 0.5f + 2.6f), 8.5f, 0.5f, collapsed && i == 3);
            TBox("WingBeam", new Vector3(cx, TB + 9.1f, zc + d * 0.5f + 1.6f), new Vector3(12.4f, 1.2f, 3.6f), _marbleMat);
            TPrism("WingPediment", new Vector3(cx, TB + 9.7f, zc + d * 0.5f + 1.6f), new Vector3(12.4f, 3.4f, 3.6f), _roofMat);
            // the gabled roof (the right wing's has fallen in at the back)
            if (!collapsed) TPrism("WingRoof", new Vector3(cx, TB + h, zc), new Vector3(w + 0.6f, 3.6f, d + 0.6f), _roofMat);
            else
            {
                TPrism("WingRoof", new Vector3(cx, TB + h, zc + 4.5f), new Vector3(w + 0.6f, 3.6f, 9.6f), _roofMat);
                for (int i = 0; i < 4; i++)
                    TBox("FallenRoof", new Vector3(cx + R(-4f, 4f), TB + h - R(1f, 4f), zc - R(2f, 8f)), new Vector3(R(2f, 4f), 0.5f, R(2f, 3f)), _roofMat, R(0f, 90f), R(-35f, 35f), R(-35f, 35f));
            }
            // gallery to the great hall: two columns and a roof slab
            float gx = s * 15.5f;
            foreach (float z in new[] { -10f, -4f })
                TColumn(new Vector3(gx, TB, z), 8f, 0.45f);
            TBox("GalleryRoof", new Vector3(gx, TB + 8.4f, -7f), new Vector3(5.6f, 0.8f, 8f), _marbleMat);
        }

        static void BuildPavilion(Vector3 c)
        {
            TBox("PavilionBody", c + new Vector3(0f, TB + 3.5f, 0f), new Vector3(10f, 7f, 8f), _wallMat);
            TBox("PavilionDoor", c + new Vector3(0f, TB + 2.5f, 4.05f), new Vector3(2.6f, 5f, 0.2f), _voidMat);
            foreach (float s in new[] { -1f, 1f })
                TColumn(c + new Vector3(s * 3.6f, TB, 5.2f), 7f, 0.45f);
            TPrism("PavilionRoof", c + new Vector3(0f, TB + 7f, 0.8f), new Vector3(10.6f, 3f, 9.8f), _roofMat);
        }

        static void BuildTower(Vector3 c, float size, float height, bool broken)
        {
            float body = broken ? height * 0.62f : height - 6f;
            TBox("TowerBody", c + new Vector3(0f, TB + body * 0.5f, 0f), new Vector3(size, body, size), _wallMat);
            for (int f = 0; f < 4; f++)
            {
                var n = Quaternion.Euler(0f, f * 90f, 0f) * Vector3.forward;
                var side = Quaternion.Euler(0f, f * 90f, 0f) * Vector3.right;
                for (int k = 0; k < 2; k++)
                {
                    float y = TB + body * (0.35f + k * 0.3f);
                    if (y > TB + body - 2f) continue;
                    var p = c + n * (size * 0.5f + 0.05f) + new Vector3(0f, y, 0f);
                    var win = TBox("TowerWindow", p, new Vector3(1.4f, 2.6f, 0.2f), _voidMat, f * 90f);
                }
                TBox("TowerBand", c + n * (size * 0.5f + 0.15f) + new Vector3(0f, TB + body - 0.4f, 0f), new Vector3(size + 0.6f, 0.8f, 0.3f), _marbleMat, f * 90f);
            }
            if (broken)
            {
                for (int i = 0; i < 7; i++)
                    TBox("TowerRuin", c + new Vector3(R(-size * 0.4f, size * 0.4f), TB + body + R(0f, 1.5f), R(-size * 0.4f, size * 0.4f)),
                        new Vector3(R(1f, 2.6f), R(1f, 3f), R(1f, 2.6f)), _wallMat, R(0f, 90f), R(-12f, 12f), R(-12f, 12f));
                for (int i = 0; i < 10; i++)
                    TBox("TowerRubble", c + new Vector3(R(-size, size), TB + 0.3f, R(-size, size)), Vector3.one * R(0.5f, 1.6f), _wallMat, R(0f, 90f), R(-20f, 20f), R(-20f, 20f));
                return;
            }
            // open belfry: four piers, a slab and a gabled roof
            float y0 = TB + body;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    TBox("BelfryPier", c + new Vector3(sx * (size * 0.5f - 0.8f), y0 + 2.5f, sz * (size * 0.5f - 0.8f)), new Vector3(1.6f, 5f, 1.6f), _wallMat);
            TBox("BelfrySlab", c + new Vector3(0f, y0 + 5.4f, 0f), new Vector3(size + 0.6f, 0.8f, size + 0.6f), _marbleMat);
            TPrism("TowerRoof", c + new Vector3(0f, y0 + 5.8f, 0f), new Vector3(size + 0.8f, 4.2f, size + 0.8f), _roofMat);
        }

        static Material MoonbeamMaterial()
        {
            string path = $"{MatDir}/Moonbeam.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetTexture("_BaseMap", BeamTexture());
            mat.SetColor("_BaseColor", new Color(1.2f, 1.35f, 1.85f, 0.42f));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material MoonPoolMaterial()
        {
            string path = $"{MatDir}/MoonPool.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetTexture("_BaseMap", PoolTexture());
            mat.SetColor("_BaseColor", new Color(0.9f, 1f, 1.4f, 0.3f));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D BeamTexture()
        {
            string dst = $"{TexDir}/moonbeam.png";
            if (!File.Exists(Path.GetFullPath(dst)))
            {
                const int W = 64, H = 256;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = (x + 0.5f) / W, v = (y + 0.5f) / H;          // v = 1 at the roof
                        float across = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2.2f);
                        float along = Mathf.Lerp(0.35f, 1f, v) * Mathf.SmoothStep(0f, 0.12f, v);
                        float streak = 0.75f + 0.25f * Mathf.PerlinNoise(u * 9f, 0.5f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, across * along * streak));
                    }
                File.WriteAllBytes(Path.GetFullPath(dst), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(dst);
                var imp = (TextureImporter)AssetImporter.GetAtPath(dst);
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        static Texture2D PoolTexture()
        {
            string dst = $"{TexDir}/moonpool.png";
            if (!File.Exists(Path.GetFullPath(dst)))
            {
                const int S = 128;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                        float a = Mathf.Clamp01(1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) * 0.9f - (u * u + v * v) * 0.15f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, a * 1.6f)));
                    }
                File.WriteAllBytes(Path.GetFullPath(dst), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(dst);
                var imp = (TextureImporter)AssetImporter.GetAtPath(dst);
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        /// <summary>Unit triangular prism: base 1 wide on y = 0, apex at y = 1, length 1 along Z. A gable roof or a pediment.</summary>
        static Mesh PrismMesh()
        {
            string path = $"{MeshDir}/Prism.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            var a = new Vector3(-0.5f, 0f, 0f); var b = new Vector3(0.5f, 0f, 0f); var t = new Vector3(0f, 1f, 0f);
            var f = new Vector3(0f, 0f, 0.5f); var k = new Vector3(0f, 0f, -0.5f);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Tri(Vector3 p0, Vector3 p1, Vector3 p2) { int i = verts.Count; verts.Add(p0); verts.Add(p1); verts.Add(p2); tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); }
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3) { Tri(p0, p1, p2); Tri(p0, p2, p3); }
            Tri(a + f, b + f, t + f);                     // front gable, facing +Z
            Tri(b + k, a + k, t + k);                     // back gable
            Quad(a + f, t + f, t + k, a + k);             // left slope
            Quad(b + k, t + k, t + f, b + f);             // right slope
            Quad(a + k, b + k, b + f, a + f);             // bottom
            mesh = new Mesh { name = "Prism" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            var uv = new List<Vector2>();
            foreach (var v in verts) uv.Add(new Vector2(v.x + v.z, v.y));
            mesh.SetUVs(0, uv);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Mesh QuadMesh()
        {
            string path = $"{MeshDir}/Quad.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = new Mesh { name = "Quad" };
            mesh.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) });
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// The flat summit: a rough, tapering drum of rock (radius 0.5 at the foot, 0.27 at the top) with a flat lid,
        /// and a narrow doorway cut into its foot towards openAngle (radians) for the cave.
        /// </summary>
        static Mesh SummitMesaMesh(float openAngle, float openHalfDeg, float openHeight)
        {
            string path = $"{MeshDir}/SummitMesa.asset";
            AssetDatabase.DeleteAsset(path);
            const int rings = 30, seg = 120;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float rad = 0.5f * (1f - 0.46f * t);
                for (int s2 = 0; s2 < seg; s2++)
                {
                    float a = s2 / (float)seg * Mathf.PI * 2f;
                    float n = Mathf.PerlinNoise(Mathf.Cos(a) * 2.2f + 31f + t * 3f, Mathf.Sin(a) * 2.2f + t * 5f);
                    float k = Mathf.Lerp(0.92f, 1.08f, n) * (s2 % 2 == 0 ? 1.02f : 0.99f);
                    verts.Add(new Vector3(Mathf.Cos(a) * rad * k, t, Mathf.Sin(a) * rad * k));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s2 = 0; s2 < seg; s2++)
                {
                    float t = (r + 0.5f) / rings;
                    float a = (s2 + 0.5f) / seg * Mathf.PI * 2f;
                    float off = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, openAngle * Mathf.Rad2Deg)) / openHalfDeg;
                    float rag = 0.8f + 0.4f * Mathf.PerlinNoise(s2 * 0.7f, r * 0.9f + 4f);
                    if (off < 1f && t < openHeight * rag * Mathf.Sqrt(1f - off * off)) continue;
                    int a0 = r * seg + s2, a1 = r * seg + (s2 + 1) % seg, b0 = a0 + seg, b1 = a1 + seg;
                    tris.Add(a0); tris.Add(b0); tris.Add(a1);
                    tris.Add(a1); tris.Add(b0); tris.Add(b1);
                }
            // the flat top: a fan over the last ring, slightly uneven
            int centre = verts.Count;
            verts.Add(new Vector3(0f, 1f, 0f));
            int top = rings * seg;
            for (int s2 = 0; s2 < seg; s2++)
            {
                tris.Add(centre); tris.Add(top + (s2 + 1) % seg); tris.Add(top + s2);
            }
            var mesh = new Mesh { name = "SummitMesa" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>The summit: a jagged spire like SpireMesh, with an opening cut into its foot towards openAngle (radians).</summary>
        static Mesh SummitHullMesh(float openAngle, float openHalfDeg, float openHeight)
        {
            string path = $"{MeshDir}/SummitHull.asset";
            AssetDatabase.DeleteAsset(path);
            const int rings = 16, seg = 28;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float rad = 0.5f * Mathf.Pow(1f - t, 1.05f);
                for (int s2 = 0; s2 < seg; s2++)
                {
                    float a = s2 / (float)seg * Mathf.PI * 2f;
                    float n = Mathf.PerlinNoise(Mathf.Cos(a) * 1.8f + 11f + t * 2.5f, Mathf.Sin(a) * 1.8f + t * 4f);
                    float k = Mathf.Lerp(0.8f, 1.22f, n) * (s2 % 3 == 0 ? 1.06f : 1f);
                    verts.Add(new Vector3(Mathf.Cos(a) * rad * k, t, Mathf.Sin(a) * rad * k));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s2 = 0; s2 < seg; s2++)
                {
                    float t = (r + 0.5f) / rings;
                    float a = (s2 + 0.5f) / seg * Mathf.PI * 2f;
                    if (t < openHeight && Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, openAngle * Mathf.Rad2Deg)) < openHalfDeg) continue;
                    int a0 = r * seg + s2, a1 = r * seg + (s2 + 1) % seg, b0 = a0 + seg, b1 = a1 + seg;
                    tris.Add(a0); tris.Add(b0); tris.Add(a1);
                    tris.Add(a1); tris.Add(b0); tris.Add(b1);
                }
            var mesh = new Mesh { name = "SummitHull" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>A jagged rock spire: base radius 0.5 at y = 0, a rough point at y = 1, lumpy and leaning.</summary>
        static Mesh SpireMesh(int seed)
        {
            string path = $"{MeshDir}/Spire_{seed}.asset";
            var cached = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (cached != null) return cached;
            var rnd = new System.Random(500 + seed);
            const int rings = 12, seg = 18;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float lx = (float)rnd.NextDouble() * 0.16f - 0.08f, lz = (float)rnd.NextDouble() * 0.16f - 0.08f;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float rad = 0.5f * Mathf.Pow(1f - t, 1.05f);
                for (int s = 0; s < seg; s++)
                {
                    float a = s / (float)seg * Mathf.PI * 2f;
                    float n = Mathf.PerlinNoise(Mathf.Cos(a) * 1.6f + seed * 3.1f + t * 2.5f, Mathf.Sin(a) * 1.6f + t * 4f);
                    float k = Mathf.Lerp(0.72f, 1.3f, n) * (s % 3 == 0 ? 1.08f : 1f);
                    verts.Add(new Vector3(Mathf.Cos(a) * rad * k + lx * t * t, t, Mathf.Sin(a) * rad * k + lz * t * t));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a0 = r * seg + s, a1 = r * seg + (s + 1) % seg, b0 = a0 + seg, b1 = a1 + seg;
                    tris.Add(a0); tris.Add(b0); tris.Add(a1);
                    tris.Add(a1); tris.Add(b0); tris.Add(b1);
                }
            var mesh = new Mesh { name = "Spire_" + seed };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ---------------------------------------------------------------------
        // Assets: folders, textures, layers, materials, meshes
        // ---------------------------------------------------------------------

        static void EnsureFolders()
        {
            foreach (var dir in new[] { Dir, TexDir, MatDir, LayerDir, MeshDir })
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
                    AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
                }
        }

        /// <summary>A tileable snow texture: soft blue-white with wind ripples and sparkle, built from sums of sines.</summary>
        static Texture2D SnowTexture()
        {
            string dst = $"{TexDir}/snow.png";
            if (!File.Exists(Path.GetFullPath(dst)))
            {
                const int S = 512;
                var rnd = new System.Random(3);
                var waves = new List<Vector4>();   // (fx, fy, phase, amplitude), integer frequencies tile
                for (int i = 0; i < 24; i++)
                    waves.Add(new Vector4(rnd.Next(-9, 10), rnd.Next(-9, 10), (float)rnd.NextDouble() * 6.283f, 1f / (1f + i * 0.35f)));
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)S, v = y / (float)S, n = 0f;
                        foreach (var w in waves) n += Mathf.Sin((u * w.x + v * w.y) * 6.283f + w.z) * w.w;
                        n = n * 0.12f;
                        float ripple = Mathf.Sin((u * 3f + v * 14f) * 6.283f + n * 4f) * 0.03f;
                        float k = 0.86f + n * 0.5f + ripple;
                        var c = new Color(0.86f, 0.90f, 0.98f) * k;
                        if (rnd.NextDouble() < 0.004) c = Color.white;
                        px[y * S + x] = c;
                    }
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                File.WriteAllBytes(Path.GetFullPath(dst), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(dst);
                var imp = (TextureImporter)AssetImporter.GetAtPath(dst);
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        static Texture2D Tint(string sourceName, string outName, Color tint)
        {
            string dst = $"{TexDir}/{outName}.png";
            if (!File.Exists(Path.GetFullPath(dst)))
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                ImageConversion.LoadImage(tex, File.ReadAllBytes(Path.GetFullPath($"{SrcDir}/{sourceName}.jpg")));
                var px = tex.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    px[i].r = (byte)Mathf.Clamp(px[i].r * tint.r, 0f, 255f);
                    px[i].g = (byte)Mathf.Clamp(px[i].g * tint.g, 0f, 255f);
                    px[i].b = (byte)Mathf.Clamp(px[i].b * tint.b, 0f, 255f);
                }
                tex.SetPixels32(px);
                File.WriteAllBytes(Path.GetFullPath(dst), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(dst);
                var imp = (TextureImporter)AssetImporter.GetAtPath(dst);
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        static TerrainLayer Layer(string name, Texture2D diffuse, Texture2D normal, float tile, float smoothness, Color tint)
        {
            string path = $"{LayerDir}/{name}.terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (l == null)
            {
                l = new TerrainLayer();
                AssetDatabase.CreateAsset(l, path);
            }
            l.diffuseTexture = diffuse;
            l.normalMapTexture = normal;
            l.normalScale = 1f;
            l.tileSize = new Vector2(tile, tile);
            l.smoothness = smoothness;
            l.metallic = 0f;
            l.diffuseRemapMin = Vector4.zero;
            l.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
            EditorUtility.SetDirty(l);
            return l;
        }

        // ---------------------------------------------------------------------
        // Poly Haven assets (CC0) and the snow surface materials built from them
        // ---------------------------------------------------------------------

        const string PH = EnvDir + "/PolyHaven";

        static Texture2D PHTex(string path, bool normal = false, bool linear = false, bool alpha = false)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { Debug.LogWarning("[Dormant] Missing texture " + path); return null; }
            bool dirty = false;
            if (normal && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; dirty = true; }
            if (linear && imp.sRGBTexture) { imp.sRGBTexture = false; dirty = true; }
            if (alpha && !imp.mipMapsPreserveCoverage) { imp.alphaIsTransparency = true; imp.mipMapsPreserveCoverage = true; imp.alphaTestReferenceValue = 0.45f; dirty = true; }
            if (imp.anisoLevel < 8) { imp.anisoLevel = 8; dirty = true; }
            if (dirty) imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static string TexSet(string id, string map) => $"{PH}/Textures/{id}/{id}_{map}_2k.jpg";
        static string ModelTex(string id, string map)
        {
            string p = $"{PH}/Models/{id}/textures/{id}_{map}_1k.jpg";
            return File.Exists(Path.GetFullPath(p)) ? p : p.Replace("_1k.jpg", "_2k.jpg");
        }

        static Material Surface(string name, Texture2D albedo, Texture2D normal, Texture2D arm, Color tint, bool triplanar, float tiling,
            float snow, float smoothness = 1f, bool alphaClip = false, Color? emission = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Dormant/SnowSurface");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_BumpMap", normal);
            mat.SetTexture("_ARMMap", arm);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Triplanar", triplanar ? 1f : 0f);
            if (triplanar) mat.EnableKeyword("_TRIPLANAR"); else mat.DisableKeyword("_TRIPLANAR");
            mat.SetFloat("_TriTiling", tiling);
            mat.SetTexture("_SnowMap", PHTex(TexSet("snow_02", "diff")));
            mat.SetTexture("_SnowBump", PHTex(TexSet("snow_02", "nor_gl"), normal: true));
            mat.SetFloat("_SnowAmount", snow);
            mat.SetFloat("_SnowSharpness", 8f);
            mat.SetFloat("_BumpScale", triplanar ? 1.5f : 1.15f);
            mat.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
            if (alphaClip) mat.EnableKeyword("_ALPHATEST_ON"); else mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", alphaClip ? 0f : 2f);
            mat.SetColor("_EmissionColor", emission ?? Color.black);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material TexSetSurface(string name, string id, Color tint, bool triplanar, float tiling, float snow, float smoothness = 1f)
            => Surface(name, PHTex(TexSet(id, "diff")), PHTex(TexSet(id, "nor_gl"), normal: true), PHTex(TexSet(id, "arm"), linear: true),
                tint, triplanar, tiling, snow, smoothness);

        static Material ModelSurface(string id, float snow, Color? tint = null)
            => Surface("PH_" + id, PHTex(ModelTex(id, "diff")), PHTex(ModelTex(id, "nor_gl"), normal: true), PHTex(ModelTex(id, "arm"), linear: true),
                tint ?? Color.white, false, 1f, snow);

        static Material WoodMat => TexSetSurface("Wood_Weathered", "weathered_planks", new Color(0.8f, 0.72f, 0.64f), true, 1.6f, 0.5f);
        static Material RockMat => TexSetSurface("Rock_Cliff", "rock_face_03", new Color(0.66f, 0.72f, 0.86f), true, 6f, 0.55f);
        static Material CaveMat => TexSetSurface("Rock_Cave", "rock_face_03", new Color(0.36f, 0.37f, 0.45f), true, 5f, 0f);
        static Material ObsidianMat => TexSetSurface("Obsidian", "rock_face_03", new Color(0.1f, 0.085f, 0.14f), true, 4f, 0.18f, 1.8f);
        static Material TempleMat => TexSetSurface("ShadowTempleStone", "stone_block_wall", new Color(0.6f, 0.57f, 0.68f), true, 3f, 0.28f);

        static Material CanvasMat(bool lit) => Surface(lit ? "WagonCanvasLit" : "WagonCanvas", CanvasTexture(), null, null,
            lit ? new Color(0.95f, 0.88f, 0.75f) : new Color(0.85f, 0.8f, 0.7f), false, 1f, 0.15f, 0.2f, false,
            lit ? new Color(0.2f, 0.085f, 0.02f) : (Color?)null);

        /// <summary>Heavy woven canvas with weathering stains, generated once.</summary>
        static Texture2D CanvasTexture()
        {
            string dst = $"{TexDir}/canvas.png";
            if (!File.Exists(Path.GetFullPath(dst)))
            {
                const int S = 512;
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float weave = 0.5f + 0.5f * Mathf.Sin(x * Mathf.PI * 0.5f) * Mathf.Sin(y * Mathf.PI * 0.5f);
                        float thread = Mathf.PerlinNoise(x * 0.35f, y * 0.02f) * 0.5f + Mathf.PerlinNoise(x * 0.02f, y * 0.35f) * 0.5f;
                        float n = Mathf.PerlinNoise(x * 0.015f + 3f, y * 0.015f + 7f);
                        float stain = Mathf.SmoothStep(0.55f, 0.8f, Mathf.PerlinNoise(x * 0.006f + 30f, y * 0.006f + 30f));
                        var c = new Color(0.80f, 0.74f, 0.62f) * (0.86f + 0.1f * weave) * (0.8f + 0.25f * thread) * (0.88f + 0.2f * n);
                        c = Color.Lerp(c, c * new Color(0.72f, 0.66f, 0.58f), stain);
                        px[y * S + x] = c;
                    }
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                File.WriteAllBytes(Path.GetFullPath(dst), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(dst);
            }
            return PHTex(dst);
        }

        /// <summary>
        /// Poly Haven models carry _LOD0/_LOD1/_LOD2 meshes side by side. Without a LODGroup all of them draw at once,
        /// so group them (full detail close, lighter further away) and collide with the lightest one.
        /// </summary>
        static void SetupLods(GameObject go, MeshRenderer[] renderers, bool collider)
        {
            var levels = new List<Renderer>[3] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
            var other = new List<Renderer>();
            foreach (var r in renderers)
            {
                string n = r.name.ToUpperInvariant();
                if (n.EndsWith("_LOD0")) levels[0].Add(r);
                else if (n.EndsWith("_LOD1")) levels[1].Add(r);
                else if (n.EndsWith("_LOD2")) levels[2].Add(r);
                else other.Add(r);
            }
            var colliderSource = new List<Renderer>();
            var existing = go.GetComponent<LODGroup>();
            if (existing != null)
            {
                var have = existing.GetLODs();      // the model importer already grouped them
                if (have.Length > 0) colliderSource.AddRange(have[have.Length - 1].renderers);
            }
            else if (levels[0].Count == 0) colliderSource.AddRange(other);
            else
            {
                levels[0].AddRange(other);
                int last = levels[2].Count > 0 ? 2 : levels[1].Count > 0 ? 1 : 0;
                var lods = new List<LOD>();
                float[] cut = { 0.22f, 0.07f, 0.008f };
                for (int i = 0; i <= last; i++) lods.Add(new LOD(i == last ? cut[2] : cut[i], levels[i].ToArray()));
                var group = go.AddComponent<LODGroup>();
                group.SetLODs(lods.ToArray());
                group.RecalculateBounds();
                colliderSource.AddRange(levels[last]);
            }
            if (!collider) return;
            foreach (var r in colliderSource)
            {
                if (r == null) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) r.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
        }

        static GameObject PlaceModel(string id, Transform parent, Vector3 pos, Quaternion rot, float scale, Material mat, bool collider = true)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PH}/Models/{id}/{id}.fbx");
            if (src == null) { Debug.LogWarning("[Dormant] Missing model " + id); return null; }
            var go = (GameObject)Object.Instantiate(src);
            go.name = id;
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * scale;
            var renderers = go.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            SetupLods(go, renderers, collider);
            foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return go;
        }

        static Material Mat(string name, Color color, Texture2D tex, float tiling, float smooth, Color? emission)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            }
            mat.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        static GameObject Local(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Quaternion localRot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        static GameObject MeshObj(string name, Transform parent, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        /// <summary>Unit cone: base radius 0.5 at y = 0, apex at y = 1.</summary>
        static Mesh ConeMesh()
        {
            string path = $"{MeshDir}/Cone.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            const int seg = 14;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f, am = (a0 + a1) * 0.5f;
                int b = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f));
                verts.Add(new Vector3(0f, 1f, 0f));
                verts.Add(new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f));
                normals.Add(new Vector3(Mathf.Cos(a0), 0.5f, Mathf.Sin(a0)).normalized);
                normals.Add(new Vector3(Mathf.Cos(am), 0.5f, Mathf.Sin(am)).normalized);
                normals.Add(new Vector3(Mathf.Cos(a1), 0.5f, Mathf.Sin(a1)).normalized);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            }
            int centre = verts.Count;
            verts.Add(Vector3.zero);
            normals.Add(Vector3.down);
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f));
                normals.Add(Vector3.down);
            }
            for (int i = 0; i < seg; i++) { tris.Add(centre); tris.Add(centre + 1 + i); tris.Add(centre + 2 + i); }
            mesh = new Mesh { name = "Cone" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Half tube (a wagon cover): radius 1, the arc over the top, length 1 along Z, both sides rendered, UVs across and along.</summary>
        static Mesh HalfTubeMesh()
        {
            string path = $"{MeshDir}/HalfTube2.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            const int seg = 14;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                int b = verts.Count;
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI;
                    var nn = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    verts.Add(new Vector3(nn.x, nn.y, -0.5f));
                    verts.Add(new Vector3(nn.x, nn.y, 0.5f));
                    normals.Add(side == 0 ? nn : -nn);
                    normals.Add(side == 0 ? nn : -nn);
                    uvs.Add(new Vector2(i / (float)seg, 0f));
                    uvs.Add(new Vector2(i / (float)seg, 1.4f));
                }
                for (int i = 0; i < seg; i++)
                {
                    int v0 = b + i * 2, v1 = v0 + 1, v2 = v0 + 2, v3 = v0 + 3;
                    if (side == 1) { tris.Add(v0); tris.Add(v1); tris.Add(v2); tris.Add(v2); tris.Add(v1); tris.Add(v3); }
                    else { tris.Add(v0); tris.Add(v2); tris.Add(v1); tris.Add(v2); tris.Add(v3); tris.Add(v1); }
                }
            }
            mesh = new Mesh { name = "HalfTube" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
