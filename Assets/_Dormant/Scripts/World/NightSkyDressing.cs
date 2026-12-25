using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.World
{
    /// <summary>
    /// Runtime sky dressing for the Black Mountain (WinterMountain): a big full moon with a halo ring, drifting layered clouds and a
    /// denser star field. Everything is built at runtime and follows the camera (infinitely far away), so the map scene itself is untouched.
    /// </summary>
    public sealed class NightSkyDressing : MonoBehaviour
    {
        const float Dist = 900f;
        Transform _root; Camera _cam;
        Transform[] _clouds; float[] _speed;
        Transform _stars;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }
        static void OnLoaded(Scene s, LoadSceneMode m)
        {
            if ((s.name != "WinterMountain" && s.name != "ForgottenShore") || FindAnyObjectByType<NightSkyDressing>() != null) return;
            new GameObject("NightSkyDressing").AddComponent<NightSkyDressing>();
        }

        void Start()
        {
            _root = new GameObject("SkyRoot").transform; _root.SetParent(transform, false);
            // the moon sits where the scene's light comes from when that is a high enough angle, else north-west
            Vector3 toMoon = new Vector3(-0.50f, 0.50f, 0.70f).normalized;
            var sun = RenderSettings.sun;
            if (sun != null) { var d = -sun.transform.forward; if (d.y > 0.25f) toMoon = d.normalized; }

            var sprite = Shader.Find("Sprites/Default");
            // --- stars: an inside-out sphere with a sparse star texture
            var starMat = new Material(sprite) { mainTexture = StarTexture(), color = Color.white };
            _stars = Sphere("Stars", starMat, Dist * 1.15f);
            // --- the moon + its halo ring
            var moonMat = new Material(sprite) { mainTexture = MoonTexture(), color = Color.white };
            var moon = Quad("Moon", moonMat, toMoon, Dist, 4.6f * Mathf.Deg2Rad * 2f * 3.2f);   // quad is 3.2x the disc (halo room)
            // --- clouds: a few banks at different heights, drifting slowly round the camera
            var cloudTex = CloudTexture();
            int n = 9; _clouds = new Transform[n]; _speed = new float[n];
            var rnd = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float az = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float el = Mathf.Lerp(4f, 34f, (float)rnd.NextDouble()) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                var mat = new Material(sprite) { mainTexture = cloudTex };
                // clouds near the moon catch its light
                float near = Mathf.Clamp01(Vector3.Dot(dir, toMoon) * 1.6f - 0.3f);
                mat.color = Color.Lerp(new Color(0.12f, 0.14f, 0.2f, 0.75f), new Color(0.55f, 0.6f, 0.72f, 0.8f), near);
                float size = Dist * Mathf.Lerp(0.5f, 0.95f, (float)rnd.NextDouble());
                var q = Quad("Cloud" + i, mat, dir, Dist * 0.9f, size / Dist);
                q.localScale = new Vector3(q.localScale.x * 2.2f, q.localScale.y * 0.7f, 1f);
                _clouds[i] = q; _speed[i] = Mathf.Lerp(0.15f, 0.5f, (float)rnd.NextDouble());
            }
        }

        void LateUpdate()
        {
            if (_cam == null || !_cam.isActiveAndEnabled) _cam = Camera.main;
            if (_cam == null || _root == null) return;
            _root.position = _cam.transform.position;
            foreach (var c0 in Camera.allCameras) if (c0.farClipPlane < Dist * 1.4f) c0.farClipPlane = Dist * 1.4f;
            for (int i = 0; i < _clouds.Length; i++)
            {
                // slow drift: rotate each bank round the vertical axis, keeping it facing the camera
                var c = _clouds[i];
                var v = c.position - _root.position;
                v = Quaternion.AngleAxis(_speed[i] * Time.deltaTime, Vector3.up) * v;
                c.position = _root.position + v;
                c.rotation = Quaternion.LookRotation(-v.normalized, Vector3.up);
            }
            if (_stars != null) _stars.rotation = Quaternion.Euler(0f, Time.time * 0.15f, 0f);
        }

        Transform Quad(string name, Material mat, Vector3 dir, float dist, float angularSize)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); g.name = name;
            Destroy(g.GetComponent<Collider>());
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            g.transform.SetParent(_root, false);
            g.transform.localPosition = dir * dist;
            g.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
            float size = angularSize * dist;                      // small-angle: width ~ angle * distance
            g.transform.localScale = new Vector3(size, size, 1f);
            return g.transform;
        }

        Transform Sphere(string name, Material mat, float radius)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); g.name = name;
            Destroy(g.GetComponent<Collider>());
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            g.transform.SetParent(_root, false); g.transform.localScale = Vector3.one * radius * 2f;
            return g.transform;
        }

        static Texture2D MoonTexture()
        {
            const int N = 512;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            float discR = 0.5f / 3.2f;                      // the disc is 1/3.2 of the quad
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N - 0.5f, v = (y + 0.5f) / N - 0.5f; float d = Mathf.Sqrt(u * u + v * v);
                    float a = 0f; Vector3 rgb = Vector3.zero;
                    // soft glow
                    float glow = Mathf.Exp(-Mathf.Pow(d / (discR * 2.2f), 2f)) * 0.35f; a += glow; rgb += new Vector3(0.55f, 0.62f, 0.8f) * glow;
                    // halo ring (a thin pale circle around the moon, like the reference)
                    float ring = Mathf.Exp(-Mathf.Pow((d - discR * 2.45f) / (discR * 0.12f), 2f)) * 0.28f; a += ring; rgb += new Vector3(0.65f, 0.72f, 0.9f) * ring;
                    // the disc with maria and a little limb darkening
                    float edge = Mathf.Clamp01((discR - d) / (discR * 0.015f));
                    if (edge > 0f)
                    {
                        float m = Mathf.PerlinNoise(u * 14f + 5f, v * 14f + 2f) * 0.6f + Mathf.PerlinNoise(u * 40f, v * 40f) * 0.25f;
                        float tone = 0.93f - 0.28f * Mathf.Clamp01(m - 0.25f) - 0.1f * Mathf.Pow(d / discR, 3f);
                        a = Mathf.Lerp(a, 1f, edge); rgb = Vector3.Lerp(rgb, new Vector3(0.93f, 0.95f, 1f) * tone, edge);
                    }
                    a = Mathf.Clamp01(a) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.34f) / 0.16f)));   // fade to nothing before the quad edge
                    px[y * N + x] = new Color(a > 0.001f ? Mathf.Clamp01(rgb.x / Mathf.Max(a, 0.001f)) : 0f, a > 0.001f ? Mathf.Clamp01(rgb.y / Mathf.Max(a, 0.001f)) : 0f, a > 0.001f ? Mathf.Clamp01(rgb.z / Mathf.Max(a, 0.001f)) : 0f, a);
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        static Texture2D CloudTexture()
        {
            const int W = 512, H = 256;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float nx = (u - 0.5f) * 2f, ny = (v - 0.5f) * 2f;
                    float fall = Mathf.Clamp01(1f - (nx * nx + ny * ny * 1.8f));          // soft elliptical envelope
                    float f = Mathf.PerlinNoise(u * 5f, v * 3f) * 0.55f + Mathf.PerlinNoise(u * 12f + 9f, v * 7f) * 0.3f + Mathf.PerlinNoise(u * 28f, v * 18f) * 0.15f;
                    float a = Mathf.Clamp01((f - 0.35f) * 2.2f) * fall * fall;
                    px[y * W + x] = new Color(1f, 1f, 1f, a * 0.85f);
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        static Texture2D StarTexture()
        {
            const int W = 2048, H = 1024;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color[W * H];
            var rnd = new System.Random(99);
            for (int i = 0; i < 2600; i++)
            {
                int x = rnd.Next(W), y = rnd.Next(H / 2, H - 10);   // upper hemisphere only (sphere v>0.5 is up)
                float b = Mathf.Pow((float)rnd.NextDouble(), 3f);
                float s = 0.35f + 0.65f * b;
                var tint = Color.Lerp(new Color(0.8f, 0.85f, 1f), new Color(1f, 0.92f, 0.8f), (float)rnd.NextDouble());
                px[y * W + x] = new Color(tint.r, tint.g, tint.b, s);
                if (b > 0.7f) { px[y * W + x + 1 < px.Length ? y * W + x + 1 : y * W + x] = new Color(tint.r, tint.g, tint.b, s * 0.5f); }
            }
            t.SetPixels(px); t.Apply(); return t;
        }
    }
}
