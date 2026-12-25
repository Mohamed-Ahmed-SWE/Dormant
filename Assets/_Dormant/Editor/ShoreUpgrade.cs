using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Art pass over the grey-box Forgotten Shore and the light of the Dark City. The original objects (and their colliders) stay where they
    /// are, only their renderers are switched off; everything new sits under one "ShoreArt" root, so running it again rebuilds it cleanly.
    /// </summary>
    public static class ShoreUpgrade
    {
        const string Env = "Assets/_Dormant/Environment/", Out = Env + "ForgottenShore/", PH = Env + "PolyHaven/";
        static System.Random _r; static Transform _art; static readonly List<Object> _meshes = new List<Object>();
        static float R(float a, float b) => a + (float)_r.NextDouble() * (b - a);

        [MenuItem("Dormant/Upgrade Forgotten Shore Art")]
        public static string Run()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Dormant/Scenes/ForgottenShore.unity");
            _r = new System.Random(11); _meshes.Clear();
            if (!AssetDatabase.IsValidFolder(Out.TrimEnd('/'))) AssetDatabase.CreateFolder(Env.TrimEnd('/'), "ForgottenShore");
            var old = GameObject.Find("ShoreArt"); if (old != null) Object.DestroyImmediate(old);
            _art = new GameObject("ShoreArt").transform;
            var level = GameObject.Find("Level_ForgottenShore").transform;

            var stone = Pbr("Shore_Masonry", "castle_wall_slates", 1f, new Color(0.62f, 0.66f, 0.74f), 0.55f);
            var cliff = Pbr("Shore_Cliff", "rock_face_03", 1f, new Color(0.46f, 0.44f, 0.48f), 0.6f);
            var coral = Lit("Shore_Coral", m => { m.SetColor("_BaseColor", new Color(0.44f, 0.035f, 0.05f)); m.SetFloat("_Smoothness", 0.42f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.16f, 0.008f, 0.014f)); });
            var bark = Pbr("Shore_Bark", "weathered_planks", 1f, new Color(0.20f, 0.18f, 0.18f), 0.2f);
            var leaf = Lit("Shore_Leaf", m => { m.SetTexture("_BaseMap", LeafTexture()); m.SetColor("_BaseColor", new Color(0.50f, 0.035f, 0.045f)); m.SetFloat("_Smoothness", 0.15f); m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cutoff", 0.45f); m.SetFloat("_Cull", 0f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.10f, 0.008f, 0.01f)); m.renderQueue = 2450; });

            Boulders(level.Find("Boulders"));
            Corals(level.Find("CoralPillars"), coral);
            Masonry(level, stone);
            SoulTree(level.Find("SoulTree"), bark, leaf);
            Scatter(cliff);
            TerrainLook();
            Mood();
            SaveMeshes();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return "shore ok: " + _art.GetComponentsInChildren<Renderer>().Length + " renderers, verts " + _art.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh != null ? f.sharedMesh.vertexCount : 0);
        }

        // ------------------------------------------------------------------ materials
        static Material Lit(string name, System.Action<Material> set)
        {
            string p = Out + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            set(m); EditorUtility.SetDirty(m); return m;
        }
        static Texture2D Tex(string set, string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>(PH + "Textures/" + set + "/" + set + "_" + kind + "_2k.jpg");
        static Material Pbr(string name, string set, float tile, Color tint, float smooth) => Lit(name, m =>
        {
            m.SetTexture("_BaseMap", Tex(set, "diff")); m.SetTextureScale("_BaseMap", Vector2.one * tile);
            m.SetTexture("_BumpMap", Tex(set, "nor_gl")); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1.2f);
            m.SetTexture("_OcclusionMap", Tex(set, "arm")); m.EnableKeyword("_OCCLUSIONMAP"); m.SetColor("_BaseColor", tint); m.SetFloat("_Smoothness", smooth * 0.5f);
        });
        static Texture2D LeafTexture()
        {
            string p = Out + "leaf_cluster.png";
            if (!System.IO.File.Exists(p))
            {
                const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, false); var px = new Color[N * N]; for (int i = 0; i < px.Length; i++) px[i] = new Color(0.5f, 0.45f, 0.45f, 0f);
                var r = new System.Random(5);
                for (int k = 0; k < 46; k++)
                {
                    float cx = 0.5f + ((float)r.NextDouble() - 0.5f) * 0.72f, cy = 0.5f + ((float)r.NextDouble() - 0.5f) * 0.72f, an = (float)r.NextDouble() * 6.28f, L = 0.09f + (float)r.NextDouble() * 0.05f, sh = 0.55f + (float)r.NextDouble() * 0.45f;
                    for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    {
                        float dx = x / (float)N - cx, dy = y / (float)N - cy, u = (dx * Mathf.Cos(an) + dy * Mathf.Sin(an)) / L, v = (-dx * Mathf.Sin(an) + dy * Mathf.Cos(an)) / L;
                        if (Mathf.Abs(u) > 1f) continue; float w = 0.42f * (1f - u * u) * (1f + 0.25f * Mathf.Sin(u * 14f));
                        if (Mathf.Abs(v) < w) { float s = sh * (Mathf.Abs(v) < 0.03f ? 0.7f : 1f); px[y * N + x] = new Color(s, s, s, 1f); }
                    }
                }
                t.SetPixels(px); System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(p);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.45f; ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        // ------------------------------------------------------------------ mesh building
        sealed class MB
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uvScale)
            {
                var nn = Vector3.Cross(b - a, c - a).normalized; int i = v.Count; Vector3 ab = new Vector3(Mathf.Abs(nn.x), Mathf.Abs(nn.y), Mathf.Abs(nn.z));
                foreach (var p in new[] { a, b, c, d }) { v.Add(p); n.Add(nn); uv.Add((ab.y > ab.x && ab.y > ab.z ? new Vector2(p.x, p.z) : ab.x > ab.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) * uvScale); }
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            public void Tri(Vector3 a, Vector3 b, Vector3 c) { var nn = Vector3.Cross(b - a, c - a).normalized; int i = v.Count; v.Add(a); v.Add(b); v.Add(c); for (int k = 0; k < 3; k++) { n.Add(nn); uv.Add(new Vector2(v[i + k].x + v[i + k].z, v[i + k].y) * 0.5f); } t.Add(i); t.Add(i + 1); t.Add(i + 2); }
            public Mesh Build(string name) { var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateTangents(); m.RecalculateBounds(); _meshes.Add(m); return m; }
        }
        static GameObject Put(string name, Mesh m, Material mat, Transform parent, bool shadows = true)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.GetComponent<MeshFilter>().sharedMesh = m; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic); return g;
        }
        static void SaveMeshes()
        {
            string p = Out + "ShoreKit.asset"; AssetDatabase.DeleteAsset(p); if (_meshes.Count == 0) return;
            AssetDatabase.CreateAsset(_meshes[0], p); for (int i = 1; i < _meshes.Count; i++) AssetDatabase.AddObjectToAsset(_meshes[i], p);
        }
        static float Ground(float x, float z) { var t = Object.FindFirstObjectByType<Terrain>(); return t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y; }
        static void Hide(Transform t) { foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false; }

        // ------------------------------------------------------------------ rocks
        static Mesh _rockLow; 
        /// <summary>A light version of a scanned rock (the scans are 120k vertices): a displaced icosphere sampled from the scan's bounds would lose the look, so small scans are used as they are and the big one only as hero pieces.</summary>
        static GameObject Rock(string scan, Vector3 at, Vector3 size, float yaw, Transform parent, Material over = null)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PH + "Models/" + scan + "/" + scan + ".fbx"), parent);
            foreach (var c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var b = new Bounds(); bool f = true; foreach (var r in g.GetComponentsInChildren<Renderer>()) { if (f) { b = r.bounds; f = false; } else b.Encapsulate(r.bounds); if (over != null) r.sharedMaterials = r.sharedMaterials.Select(_ => over).ToArray(); }
            var pivot = new GameObject(scan).transform; pivot.SetParent(parent, false); g.transform.SetParent(pivot, true); g.transform.position -= b.center;
            pivot.localScale = new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z); pivot.SetPositionAndRotation(at, Quaternion.Euler(R(-8, 8), yaw, R(-8, 8)));
            foreach (var t in pivot.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.OccludeeStatic);
            return pivot.gameObject;
        }
        static void Boulders(Transform src)
        {
            var root = new GameObject("Rocks").transform; root.SetParent(_art, false); int i = 0;
            foreach (Transform b in src) { var r = b.GetComponent<MeshRenderer>(); var s = r.bounds.size; r.enabled = false; Rock(i++ % 2 == 0 ? "rock_07" : "rock_09", b.position, new Vector3(s.x * 1.12f, s.y * 1.15f, s.z * 1.12f), 0f, root); }
        }

        // ------------------------------------------------------------------ coral: branching blood-red crystal
        static void Blade(MB m, Vector3 a, Vector3 dir, float len, float rad, int depth, System.Random r)
        {
            dir.Normalize(); var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var up = Vector3.Cross(side, dir); int S = depth == 0 ? 7 : 5; float tw = (float)r.NextDouble() * 6f;
            float[] ts = { -0.05f, 0.35f, 0.78f, 1f }, rs = { 1f, 0.92f, 0.62f, 0f }; var bend = (side * ((float)r.NextDouble() - 0.5f) + up * ((float)r.NextDouble() - 0.5f)) * len * 0.22f; var ring = new Vector3[4, 8];
            var jag = new float[8]; for (int j = 0; j < S; j++) jag[j] = 0.72f + 0.5f * (float)r.NextDouble();
            for (int i = 0; i < 4; i++) for (int j = 0; j <= S; j++) { float an = tw + (j % S) * Mathf.PI * 2f / S; ring[i, j] = a + dir * (len * ts[i]) + bend * (ts[i] * ts[i]) + (side * Mathf.Cos(an) + up * Mathf.Sin(an)) * rad * rs[i] * jag[j % S]; }
            for (int i = 0; i < 3; i++) for (int j = 0; j < S; j++) if (i == 2) m.Tri(ring[2, j], ring[3, j], ring[2, j + 1]); else { m.Tri(ring[i, j], ring[i + 1, j], ring[i + 1, j + 1]); m.Tri(ring[i, j], ring[i + 1, j + 1], ring[i, j + 1]); }
            if (depth >= 2) return; int kids = depth == 0 ? 6 : 3;
            for (int k = 0; k < kids; k++) { float t = 0.22f + 0.6f * (k + (float)r.NextDouble() * 0.6f) / kids; float an = (float)r.NextDouble() * 6.28f; var d = dir * 0.75f + (side * Mathf.Cos(an) + up * Mathf.Sin(an)) * 0.85f + Vector3.up * 0.25f; Blade(m, a + dir * (len * t) + bend * (t * t), d, len * (0.52f - 0.28f * t) * (0.8f + 0.5f * (float)r.NextDouble()), rad * 0.52f, depth + 1, r); }
        }
        static void Corals(Transform src, Material mat)
        {
            var root = new GameObject("Coral").transform; root.SetParent(_art, false); var kit = new Mesh[6];
            for (int i = 0; i < 6; i++) { var r = new System.Random(40 + i); var m = new MB(); int n = 3 + i % 3; for (int k = 0; k < n; k++) { float an = k * 6.28f / n + (float)r.NextDouble(); float lean = k == 0 ? 0.1f : 0.55f; Blade(m, new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an)) * 0.10f, new Vector3(Mathf.Cos(an) * lean, 1f, Mathf.Sin(an) * lean), (k == 0 ? 1f : 0.55f + 0.3f * (float)r.NextDouble()), 0.085f, 0, r); } kit[i] = m.Build("Coral" + i); }
            // the cubes came in clumps: one coral per clump, as tall as its tallest blade
            var left = src.Cast<Transform>().ToList(); int c = 0;
            while (left.Count > 0)
            {
                var a = left[0]; var clump = left.Where(o => Vector2.Distance(new Vector2(o.position.x, o.position.z), new Vector2(a.position.x, a.position.z)) < 3.2f).ToList(); left.RemoveAll(clump.Contains);
                var b = clump[0].GetComponent<Renderer>().bounds; foreach (var o in clump) { b.Encapsulate(o.GetComponent<Renderer>().bounds); o.GetComponent<Renderer>().enabled = false; }
                var g = Put("CoralTree", kit[c++ % 6], mat, root); float h = b.size.y * 1.15f; g.transform.position = new Vector3(b.center.x, b.min.y - 0.1f, b.center.z); g.transform.rotation = Quaternion.Euler(0f, R(0, 360), 0f); float w = Mathf.Max(h * 0.9f, Mathf.Max(b.size.x, b.size.z) * 1.1f); g.transform.localScale = new Vector3(w, h, w);
            }
        }

        // ------------------------------------------------------------------ broken masonry instead of stretched cubes
        static void Masonry(Transform level, Material mat)
        {
            var root = new GameObject("Masonry").transform; root.SetParent(_art, false); int id = 0;
            foreach (var r in level.GetComponentsInChildren<MeshRenderer>(true).Where(x => x.sharedMaterial != null && x.sharedMaterial.name == "CastleStone").ToList())
            {
                var t = r.transform; var s = t.lossyScale; var mf = t.GetComponent<MeshFilter>(); r.enabled = false; bool round = mf.sharedMesh.name.StartsWith("Cyl"); if (round) s.y *= 2f;
                var g = Put(t.name, Blocks(new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)), round, t.name.Contains("Lintel") || s.y < 3f, 100 + id++), mat, root); g.transform.SetPositionAndRotation(t.position, t.rotation);
            }
        }
        static Mesh Blocks(Vector3 s, bool round, bool whole, int seed)
        {
            var m = new MB(); var r = new System.Random(seed); float ch = 0.62f; int rows = Mathf.Max(1, Mathf.RoundToInt(s.y / ch)); ch = s.y / rows; float o1 = (float)r.NextDouble() * 50f;
            float Rr(float k) => ((float)r.NextDouble() - 0.5f) * k;
            void Box(Vector3 c, Vector3 e, Quaternion q)
            {
                Vector3 P(float x, float y, float z) => c + q * new Vector3(x * e.x, y * e.y, z * e.z);
                m.Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), 0.4f); m.Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), 0.4f); m.Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), 0.4f); m.Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), 0.4f); m.Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), 0.4f); m.Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), 0.4f);
            }
            if (round) Box(new Vector3(0f, -s.y * 0.17f, 0f), new Vector3(s.x * 0.33f, s.y * 0.33f, s.z * 0.33f), Quaternion.identity);      // solid core, so no light shows through the joints
            else Box(new Vector3(0f, whole ? 0f : -s.y * 0.18f, 0f), new Vector3(s.x * 0.5f - 0.13f, whole ? s.y * 0.5f - 0.05f : s.y * 0.315f, s.z * 0.5f - 0.13f), Quaternion.identity);
            for (int y = 0; y < rows; y++)
            {
                float cy = -s.y * 0.5f + (y + 0.5f) * ch, top = (y + 1f) / rows;
                if (round) { float rad = s.x * 0.5f; int n = Mathf.Max(8, Mathf.RoundToInt(rad * 6.28f / 1.2f)); for (int k = 0; k < n; k++) { float an = (k + (y % 2) * 0.5f) * 6.2832f / n; if (top > 0.72f + 0.3f * Mathf.PerlinNoise(o1 + Mathf.Cos(an), o1 + Mathf.Sin(an))) continue; var q = Quaternion.Euler(0f, 90f - an * Mathf.Rad2Deg, 0f); Box(new Vector3(Mathf.Cos(an) * (rad - 0.35f + Rr(0.10f)), cy, Mathf.Sin(an) * (rad - 0.35f)), new Vector3(3.1416f * rad / n * 0.985f, ch * 0.4985f, 0.4f), q); } continue; }
                bool alongX = s.x >= s.z; float L = alongX ? s.x : s.z, D = alongX ? s.z : s.x; int nb = Mathf.Max(1, Mathf.RoundToInt(L / 1.25f)); float bw = L / nb;
                for (int k = 0; k <= nb; k++)
                {
                    float x0 = Mathf.Max(-L * 0.5f, -L * 0.5f + (k - (y % 2) * 0.5f) * bw), x1 = Mathf.Min(L * 0.5f, -L * 0.5f + (k + 1 - (y % 2) * 0.5f) * bw); if (x1 - x0 < 0.12f) continue; float cx = (x0 + x1) * 0.5f;
                    if (!whole && top > 0.66f + 0.46f * Mathf.PerlinNoise(o1 + cx * 0.22f, o1)) continue;      // the broken top edge
                    var c = alongX ? new Vector3(cx, cy, Rr(0.09f)) : new Vector3(Rr(0.09f), cy, cx); float hw = (x1 - x0) * 0.5f - 0.012f, hd = D * 0.5f + Rr(0.06f);
                    Box(c, alongX ? new Vector3(hw, ch * 0.4985f, hd) : new Vector3(hd, ch * 0.4985f, hw), Quaternion.Euler(Rr(0.8f), Rr(1.2f), 0f));
                }
            }
            return m.Build("Masonry" + seed);
        }

        // ------------------------------------------------------------------ the great crimson tree
        static void SoulTree(Transform src, Material bark, Material leaf)
        {
            var root = new GameObject("CrimsonTree").transform; root.SetParent(_art, false); var trunk = src.Find("Trunk"); Hide(src); var at = new Vector3(trunk.position.x, Ground(trunk.position.x, trunk.position.z) - 0.5f, trunk.position.z); var wood = new MB(); var leaves = new MB(); var r = new System.Random(21); float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
            void Tube(Vector3[] p, float[] rad, int seg)
            {
                int b0 = wood.v.Count; float run = 0f;
                for (int i = 0; i < p.Length; i++) { var d = (p[Mathf.Min(i + 1, p.Length - 1)] - p[Mathf.Max(i - 1, 0)]).normalized; var sd = Vector3.Cross(d, Mathf.Abs(d.y) > 0.95f ? Vector3.right : Vector3.up).normalized; var u = Vector3.Cross(sd, d); if (i > 0) run += (p[i] - p[i - 1]).magnitude; for (int j = 0; j <= seg; j++) { float an = j * 6.2832f / seg; var nn = sd * Mathf.Cos(an) + u * Mathf.Sin(an); float lump = seg > 8 ? 1f + 0.16f * Mathf.Sin(an * 5f + i * 0.5f) : 1f; wood.v.Add(p[i] + nn * rad[i] * lump); wood.n.Add(nn); wood.uv.Add(new Vector2(run * 0.35f, j / (float)seg * (seg > 8 ? 3f : 1f))); } }
                for (int i = 0; i < p.Length - 1; i++) for (int j = 0; j < seg; j++) { int a = b0 + i * (seg + 1) + j, c = a + seg + 1; wood.t.AddRange(new[] { a, a + 1, c, a + 1, c + 1, c }); }
            }
            void Leaves(Vector3 c, float size, int n)
            {
                for (int k = 0; k < n; k++) { var off = new Vector3(F(-1, 1), F(-0.55f, 0.6f), F(-1, 1)) * size; var p = c + off; var q = Quaternion.Euler(F(-60, 60), F(0, 360), F(-40, 40)); float s = F(0.55f, 1.05f); int i = leaves.v.Count; var nn = (off.normalized + Vector3.up * 0.7f).normalized; foreach (var e in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) }) { leaves.v.Add(p + q * new Vector3(e.x * s, e.y * s, 0f)); leaves.n.Add(nn); leaves.uv.Add(e * 0.5f + Vector2.one * 0.5f); } leaves.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            }
            void Branch(Vector3 a, Vector3 d, float len, float rad, int depth)
            {
                int N = 6; var p = new Vector3[N]; var rr = new float[N]; p[0] = a; rr[0] = rad; d.Normalize();
                for (int i = 1; i < N; i++) { d = (d + new Vector3(F(-1, 1), F(-0.5f, 0.75f), F(-1, 1)) * 0.24f).normalized; p[i] = p[i - 1] + d * len / (N - 1); rr[i] = Mathf.Lerp(rad, rad * 0.42f, i / (N - 1f)); }
                Tube(p, rr, depth == 0 ? 10 : depth == 1 ? 7 : 5); if (depth >= 2) Leaves(p[N - 1], len * 0.55f, 11); if (depth >= 2) Leaves(p[3], len * 0.4f, 5); if (depth >= 3) return;
                int kids = depth == 0 ? 5 : 4; for (int k = 0; k < kids; k++) { int i = Mathf.Min(N - 1, 2 + k); var dir = (p[i] - p[i - 1]).normalized; float an = F(0, 6.28f); var sd = Vector3.Cross(dir, Vector3.up).normalized; var u = Vector3.Cross(sd, dir); Branch(p[i], dir * 0.8f + (sd * Mathf.Cos(an) + u * Mathf.Sin(an)) * 0.8f + Vector3.up * 0.12f, len * F(0.52f, 0.72f), rr[i] * 0.66f, depth + 1); }
            }
            var tp = new Vector3[9]; var tr = new float[9]; for (int i = 0; i < 9; i++) { float t = i / 8f; tp[i] = new Vector3(Mathf.Sin(t * 3f) * 1.1f, t * 11f, Mathf.Sin(t * 2.2f + 1f) * 0.9f - 0.75f); tr[i] = Mathf.Lerp(2.6f, 1.25f, Mathf.Pow(t, 0.45f)); } Tube(tp, tr, 18);
            for (int k = 0; k < 7; k++) { float an = k * 0.9f; var o = new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an)); Tube(new[] { o * 0.8f + Vector3.up * 2.6f, o * 2.6f + Vector3.up * 0.9f, o * 4.6f + Vector3.up * 0.1f, o * 6.6f - Vector3.up * 1.2f }, new[] { 0.9f, 0.7f, 0.42f, 0.12f }, 8); }
            for (int k = 0; k < 6; k++) { float an = k * 1.047f + F(-0.2f, 0.2f); Branch(tp[6 + k % 3], new Vector3(Mathf.Cos(an), F(0.45f, 0.95f), Mathf.Sin(an)), F(7f, 9.5f), 0.85f, 0); }
            var w = Put("Wood", wood.Build("TreeWood"), bark, root); var l = Put("Leaves", leaves.Build("TreeLeaves"), leaf, root); w.transform.position = l.transform.position = at;
        }

        // ------------------------------------------------------------------ dressing
        static void Scatter(Material cliff)
        {
            var root = new GameObject("Dressing").transform; root.SetParent(_art, false); bool Clear(float x, float z) => Mathf.Abs(x) > 9f;
            float[][] faces = { new[] { -34f, 47f, 9f }, new[] { 34f, 47f, 9f }, new[] { -24f, 40f, 6f }, new[] { 25f, 41f, 6f }, new[] { -48f, 52f, 11f }, new[] { 50f, 54f, 11f }, new[] { -22f, 70f, 7f }, new[] { 22f, 76f, 7f }, new[] { -20f, 104f, 7f }, new[] { -66f, 44f, 10f }, new[] { 70f, 46f, 10f }, new[] { 30f, 104f, 6f } };
            int i = 0; foreach (var f in faces) { float y = Mathf.Min(Mathf.Min(Ground(f[0] - f[2] * 0.6f, f[1]), Ground(f[0] + f[2] * 0.6f, f[1])), Mathf.Min(Ground(f[0], f[1] - f[2] * 0.5f), Ground(f[0], f[1] + f[2] * 0.5f))); Rock(i++ % 2 == 0 ? "rock_07" : "rock_09", new Vector3(f[0], y + f[2] * 0.16f, f[1]), new Vector3(f[2] * 1.5f, f[2] * 0.85f, f[2] * 1.2f), R(0, 360), root); }
            for (int k = 0; k < 5; k++) { float x = R(-60, 60), z = R(-52, 30); if (!Clear(x, z)) continue; var g = Rock("dead_tree_trunk", new Vector3(x, Ground(x, z) + 0.25f, z), new Vector3(5.5f, 0.6f, 0.6f), R(0, 360), root); g.name = "Driftwood"; }
            foreach (var p in new[] { new Vector3(-16f, 0f, 36f), new Vector3(16f, 0f, 36f), new Vector3(-13f, 0f, 136f), new Vector3(13f, 0f, 136f) }) Rock("gothic_statue", new Vector3(p.x, Ground(p.x, p.z) + 1.5f, p.z), new Vector3(2.8f, 3.2f, 3f), p.x < 0 ? 60f : -60f, root).name = "DrownedSaint";
        }

        static void TerrainLook()
        {
            var t = Object.FindFirstObjectByType<Terrain>(); Material _ = null;
            void L(int i, string set, string nrm, float tile, Color tint, float smooth) { var l = t.terrainData.terrainLayers[i]; if (set != null) l.diffuseTexture = Tex(set, "diff"); l.normalMapTexture = Tex(nrm, "nor_gl"); l.normalScale = 1f; l.tileSize = Vector2.one * tile; l.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f); l.smoothness = smooth; l.metallic = 0f; EditorUtility.SetDirty(l); }
            L(0, null, "snow_02", 7f, new Color(0.62f, 0.60f, 0.66f), 0.12f); L(1, null, "snow_02", 7f, new Color(0.55f, 0.58f, 0.66f), 0.62f);
            L(2, "dark_rock", "dark_rock", 7f, new Color(0.62f, 0.60f, 0.66f), 0.25f); L(3, "cliff_side", "cliff_side", 14f, new Color(0.48f, 0.46f, 0.52f), 0.2f); t.Flush();
        }

        static void Mood()
        {
            var sun = GameObject.Find("Moonlight").GetComponent<Light>(); sun.color = new Color(0.62f, 0.76f, 1f); sun.intensity = 2.3f; sun.transform.rotation = Quaternion.Euler(33f, 232f, 0f); RenderSettings.sun = sun;      // the moon hangs over the sea, behind and to the right of the castle
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.60f, 0.76f); RenderSettings.ambientEquatorColor = new Color(0.40f, 0.44f, 0.54f); RenderSettings.ambientGroundColor = new Color(0.24f, 0.20f, 0.21f);
            RenderSettings.fogColor = new Color(0.135f, 0.19f, 0.245f); RenderSettings.fogDensity = 0.0085f;
            var sky = AssetDatabase.LoadAssetAtPath<Material>(Env + "Materials/ForgottenShore_Sky.mat"); sky.SetFloat("_Exposure", 0.42f); sky.SetFloat("_AtmosphereThickness", 0.75f); sky.SetColor("_SkyTint", new Color(0.36f, 0.5f, 0.6f)); sky.SetColor("_GroundColor", new Color(0.10f, 0.13f, 0.17f)); EditorUtility.SetDirty(sky);
            Grade("ForgottenShore_Post", 1.0f, 10f, -4f, 0.30f, new Color(0.93f, 0.99f, 1f)); 
        }
        static void Grade(string asset, float exposure, float contrast, float sat, float vig, Color filter)
        {
            var v = Object.FindFirstObjectByType<Volume>(); var p = v.sharedProfile;
            T Get<T>() where T : VolumeComponent { if (!p.TryGet(out T c)) { c = p.Add<T>(true); AssetDatabase.AddObjectToAsset(c, p); } c.active = true; return c; }
            var ca = Get<ColorAdjustments>(); ca.postExposure.Override(exposure); ca.contrast.Override(contrast); ca.saturation.Override(sat); ca.colorFilter.Override(filter);
            var vg = Get<Vignette>(); vg.intensity.Override(vig); vg.smoothness.Override(0.5f); var tm = Get<Tonemapping>(); tm.mode.Override(TonemappingMode.Neutral); var b = Get<Bloom>(); b.threshold.Override(0.95f); b.intensity.Override(0.55f); b.scatter.Override(0.65f);
            EditorUtility.SetDirty(p);
        }

        [MenuItem("Dormant/Upgrade Dark City Light")]
        public static string DarkCity()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Dormant/Scenes/DarkCity.unity");
            var moon = GameObject.Find("BloodMoon").GetComponent<Light>(); moon.color = new Color(1f, 0.34f, 0.26f); moon.intensity = 1.15f;
            var fill = GameObject.Find("ColdFill").GetComponent<Light>(); fill.color = new Color(0.46f, 0.52f, 0.92f); fill.intensity = 0.55f;
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.41f, 0.62f); RenderSettings.ambientEquatorColor = new Color(0.38f, 0.33f, 0.47f); RenderSettings.ambientGroundColor = new Color(0.18f, 0.15f, 0.20f);
            RenderSettings.fogColor = new Color(0.165f, 0.095f, 0.165f); RenderSettings.fogDensity = 0.0115f;
            var t = Object.FindFirstObjectByType<Terrain>(); foreach (var l in t.terrainData.terrainLayers) { l.diffuseRemapMax = new Vector4(0.60f, 0.60f, 0.64f, 1f); l.smoothness = 0.42f; EditorUtility.SetDirty(l); }
            Grade("DarkCity_Post", 1.05f, 12f, -6f, 0.34f, Color.white);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets(); return "city ok";
        }
    }
}
