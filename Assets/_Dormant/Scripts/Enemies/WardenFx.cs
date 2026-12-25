using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dormant.Enemies
{
    /// <summary>
    /// Pale Warden visual effects: claw-tip slash trails (four thin strands per hand), speed lines, telegraph glints,
    /// eye flare, ice shards, hit gashes and sparks, snow puffs on footsteps, claw furrows / cracks / frost rings on the
    /// ground, and a few generated sound cues. Everything is built in code (no texture files) and pooled.
    /// Palette: core #E9E2F5, edge Lilac #A580CA, haze Violet #4A1985.
    /// </summary>
    public sealed class WardenFx
    {
        public static readonly Color Core = new Color(0.914f, 0.886f, 0.961f);
        public static readonly Color Lilac = new Color(0.647f, 0.502f, 0.792f);
        public static readonly Color Violet = new Color(0.290f, 0.098f, 0.522f);

        readonly Transform _root;
        readonly Dictionary<string, List<TrailRenderer>> _trails = new Dictionary<string, List<TrailRenderer>>();
        readonly Dictionary<string, Transform[]> _tips = new Dictionary<string, Transform[]>();
        readonly Dictionary<string, Transform> _limbs = new Dictionary<string, Transform>();
        readonly SkinnedMeshRenderer _body;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        readonly Color _baseEmission;
        readonly int _emissiveSlot = -1;   // material slot that carries the eyes (Warden_Parts)
        float _eyeFlare;   // 0..1

        // shared world-space systems (one set per scene)
        static ParticleSystem _shards, _sparks, _puffs, _glints, _gashes, _plume;
        static readonly List<Decal> Decals = new List<Decal>();
        static Mesh _decalMesh;
        static Material _strandMat, _lineMat, _glintMat, _gashMat, _furrowMat, _crackMat, _ringMat;
        static AudioClip _hiss, _inhale;
        const int MaxDecals = 8;

        sealed class Decal { public GameObject go; public Material mat; public float born, life, grow; public Color col; public Vector3 baseScale; }

        public WardenFx(Transform modelRoot, Transform fingersL, Transform fingersR, Transform handL, Transform handR,
                        Vector3[] tipsLocalL, Vector3[] tipsLocalR, Transform tail5, Dictionary<string, Transform> limbs)
        {
            _root = modelRoot;
            _body = modelRoot.GetComponentInChildren<SkinnedMeshRenderer>();
            if (_body != null)
            {
                var mats = _body.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].IsKeywordEnabled("_EMISSION") && mats[i].HasProperty("_EmissionColor"))
                    { _emissiveSlot = i; _baseEmission = mats[i].GetColor("_EmissionColor"); break; }
            }
            foreach (var kv in limbs) _limbs[kv.Key] = kv.Value;
            EnsureShared();

            _tips["L"] = MakeTips(fingersL, tipsLocalL, "ClawTipL");
            _tips["R"] = MakeTips(fingersR, tipsLocalR, "ClawTipR");
            _trails["L"] = MakeClawTrails(_tips["L"], handL);
            _trails["R"] = MakeClawTrails(_tips["R"], handR);
            _trails["Tail"] = new List<TrailRenderer> { MakeTailTrail(tail5) };
        }

        public Transform[] Tips(string side) => _tips[side];

        // ------------------------------------------------------------------ trails
        /// <param name="localTips">claw tip positions in the bone's local space (from the mesh bind pose)</param>
        static Transform[] MakeTips(Transform bone, Vector3[] localTips, string name)
        {
            var arr = new Transform[localTips.Length];
            for (int i = 0; i < localTips.Length; i++)
            {
                var t = new GameObject(name + i).transform;
                t.SetParent(bone, false);
                t.localPosition = localTips[i];
                arr[i] = t;
            }
            return arr;
        }

        List<TrailRenderer> MakeClawTrails(Transform[] tips, Transform hand)
        {
            var list = new List<TrailRenderer>();
            foreach (var tip in tips) list.Add(Trail(tip.gameObject, _strandMat, 0.15f, 0.06f, 1f));
            // two faint speed lines from the knuckles, slightly behind the strands
            for (int i = 0; i < 2; i++)
            {
                var o = new GameObject("SpeedLine" + i).transform;
                o.SetParent(hand, false);
                o.position = Vector3.Lerp(hand.position, tips[1 + i].position, 0.55f);
                list.Add(Trail(o.gameObject, _lineMat, 0.10f, 0.02f, 0.35f));
            }
            return list;
        }

        TrailRenderer MakeTailTrail(Transform tail5)
        {
            var o = new GameObject("TailSweepTrail").transform;
            o.SetParent(tail5, false);
            o.localPosition = Vector3.zero;
            var tr = Trail(o.gameObject, _strandMat, 0.2f, 0.18f, 0.8f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.93f, 0.92f, 0.88f), 0f), new GradientColorKey(new Color(0.75f, 0.78f, 0.86f), 1f) },
                      new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            return tr;
        }

        static TrailRenderer Trail(GameObject host, Material mat, float time, float width, float alpha)
        {
            var tr = host.AddComponent<TrailRenderer>();
            tr.sharedMaterial = mat;
            tr.time = time;
            tr.minVertexDistance = 0.015f;
            tr.widthMultiplier = width;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.33f, 1f), new Keyframe(1f, 0f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Core, 0f), new GradientColorKey(Lilac, 0.45f), new GradientColorKey(Violet, 1f) },
                      new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.8f, 0.45f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            tr.textureMode = LineTextureMode.Stretch;
            tr.alignment = LineAlignment.View;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.emitting = false;
            tr.numCapVertices = 0;
            return tr;
        }

        public void TrailsOn(string ids) { foreach (var tr in TrailsFor(ids)) { tr.Clear(); tr.emitting = true; } }
        public void TrailsOff(string ids) { foreach (var tr in TrailsFor(ids)) tr.emitting = false; }
        public void AllTrailsOff() { foreach (var l in _trails.Values) foreach (var tr in l) tr.emitting = false; }

        IEnumerable<TrailRenderer> TrailsFor(string ids)
        {
            if (ids == "LR" || ids == "L,R") { foreach (var t in _trails["L"]) yield return t; foreach (var t in _trails["R"]) yield return t; yield break; }
            if (_trails.TryGetValue(ids, out var l)) foreach (var t in l) yield return t;
        }

        // ------------------------------------------------------------------ telegraph
        public void Glint(string ids)
        {
            foreach (var side in ids == "LR" ? new[] { "L", "R" } : new[] { ids })
            {
                if (!_tips.ContainsKey(side)) continue;
                foreach (var tip in _tips[side])
                {
                    var p = new ParticleSystem.EmitParams { position = tip.position, startSize = 0.32f, startLifetime = 0.16f, startColor = new Color(1f, 0.95f, 1f, 1f), rotation = Random.Range(0f, 90f) };
                    _glints.Emit(p, 1);
                }
            }
        }

        public void SetEyeFlare(float target01, float dt) => _eyeFlare = Mathf.MoveTowards(_eyeFlare, target01, dt * 8f);

        public void ApplyEyeFlare()
        {
            if (_body == null || _emissiveSlot < 0) return;
            _body.GetPropertyBlock(_block, _emissiveSlot);
            _block.SetColor("_EmissionColor", _baseEmission * Mathf.Lerp(1f, 2.5f, _eyeFlare));
            _body.SetPropertyBlock(_block, _emissiveSlot);
        }

        // ------------------------------------------------------------------ hits and impacts
        public void Shards(string side)
        {
            if (!_tips.ContainsKey(side)) return;
            foreach (var tip in _tips[side])
                for (int i = 0; i < 3; i++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = tip.position,
                        velocity = Random.insideUnitSphere * 1.6f + Vector3.up * 0.8f,
                        startSize = Random.Range(0.03f, 0.07f),
                        startLifetime = Random.Range(0.25f, 0.45f),
                        startColor = Color.Lerp(Core, Lilac, Random.value * 0.6f)
                    };
                    _shards.Emit(p, 1);
                }
        }

        public void HitGash(Vector3 point, Vector3 swipeDir)
        {
            Vector3 toCam = Camera.main != null ? (Camera.main.transform.position - point).normalized : Vector3.back;
            Vector3 d = Vector3.ProjectOnPlane(swipeDir.sqrMagnitude > 1e-4f ? swipeDir : Vector3.right, toCam).normalized;
            Vector3 side = Vector3.Cross(toCam, d).normalized;
            float angle = Camera.main != null ? Vector3.SignedAngle(Camera.main.transform.right, d, toCam) : 0f;
            for (int i = -1; i <= 1; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = point + side * (i * 0.09f) + toCam * 0.15f,
                    startSize = 0.55f, startLifetime = 0.18f, rotation = -angle,
                    startColor = new Color(1f, 1f, 1f, 1f)
                };
                _gashes.Emit(p, 1);
            }
            for (int i = 0; i < 12; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = (Random.insideUnitSphere + d * 1.2f) * 3f,
                    startSize = Random.Range(0.04f, 0.09f),
                    startLifetime = Random.Range(0.15f, 0.3f),
                    startColor = Color.Lerp(Lilac, Core, Random.value * 0.5f)
                };
                _sparks.Emit(p, 1);
            }
        }

        public void Footstep(string limb)
        {
            if (!_limbs.TryGetValue(limb, out var t) || t == null) return;
            for (int i = 0; i < 4; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = t.position + Random.insideUnitSphere * 0.08f,
                    velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.3f, 0.8f), Random.Range(-0.5f, 0.5f)),
                    startSize = Random.Range(0.12f, 0.22f), startLifetime = Random.Range(0.35f, 0.6f),
                    startColor = new Color(0.92f, 0.94f, 1f, 0.55f)
                };
                _puffs.Emit(p, 1);
            }
        }

        public void SnowPlume(Vector3 at, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                var dir = Random.insideUnitSphere; dir.y = Mathf.Abs(dir.y) + 0.4f;
                var p = new ParticleSystem.EmitParams
                {
                    position = at + Vector3.up * 0.05f, velocity = dir.normalized * speed * Random.Range(0.5f, 1f),
                    startSize = Random.Range(0.25f, 0.5f), startLifetime = Random.Range(0.5f, 0.9f),
                    startColor = new Color(0.9f, 0.93f, 1f, 0.5f)
                };
                _plume.Emit(p, 1);
            }
        }

        /// <summary>Three claw furrows in the snow along the swing direction.</summary>
        public void Furrows(Vector3 at, Vector3 dir, float length = 0.9f) =>
            SpawnDecal(at, dir, _furrowMat, new Vector3(0.45f, 1f, length), 6f, 0f, new Color(1f, 1f, 1f, 0.85f));

        public void Crack(Vector3 at, float size) =>
            SpawnDecal(at, _root.forward, _crackMat, new Vector3(size, 1f, size), 6f, 0f, new Color(1f, 1f, 1f, 0.9f));

        public void FrostRing(Vector3 at, float radius) =>
            SpawnDecal(at, _root.forward, _ringMat, new Vector3(0.3f, 1f, 0.3f), 0.45f, radius * 2f, new Color(Core.r * 2f, Core.g * 2f, Core.b * 2.2f, 1f));

        public static void PlayClip(AudioClip c, Vector3 at, float vol) { if (c != null) AudioSource.PlayClipAtPoint(c, at, vol); }
        public void Hiss() => PlayClip(_hiss, _root.position + Vector3.up * 2f, 0.55f);
        public void Inhale() => PlayClip(_inhale, _root.position + Vector3.up * 2f, 0.5f);

        // ------------------------------------------------------------------ decals (flat quads on the ground, pooled)
        static void SpawnDecal(Vector3 at, Vector3 forward, Material mat, Vector3 scale, float life, float grow, Color col)
        {
            Decals.RemoveAll(x => x.go == null);   // a scene change destroyed them
            Vector3 n = Vector3.up;
            if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            { at = hit.point; n = hit.normal; }
            Decal d = null;
            if (Decals.Count < MaxDecals)
            {
                d = new Decal { go = new GameObject("WardenDecal"), mat = new Material(mat) };
                d.go.AddComponent<MeshFilter>().sharedMesh = _decalMesh;
                var mr = d.go.AddComponent<MeshRenderer>(); mr.sharedMaterial = d.mat;
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                Decals.Add(d);
            }
            else
            {
                float oldest = float.MaxValue;
                foreach (var x in Decals) if (x.go != null && x.born < oldest) { oldest = x.born; d = x; }
                if (d == null) return;
                d.mat.CopyPropertiesFromMaterial(mat);
                d.mat.shader = mat.shader;
            }
            d.go.SetActive(true);
            Vector3 f = Vector3.ProjectOnPlane(forward, n); if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(Vector3.forward, n);
            d.go.transform.SetPositionAndRotation(at + n * 0.025f, Quaternion.LookRotation(f.normalized, n));
            d.baseScale = scale; d.go.transform.localScale = scale;
            d.born = Time.time; d.life = life; d.grow = grow; d.col = col;
            d.mat.SetColor("_BaseColor", col);
            DecalTicker.Ensure();
        }

        sealed class DecalTicker : MonoBehaviour
        {
            static DecalTicker _inst;
            public static void Ensure()
            {
                if (_inst != null) return;
                _inst = new GameObject("WardenFxTicker").AddComponent<DecalTicker>();
            }
            void Update()
            {
                foreach (var d in Decals)
                {
                    if (d.go == null || !d.go.activeSelf) continue;
                    float t = (Time.time - d.born) / d.life;
                    if (t >= 1f) { d.go.SetActive(false); continue; }
                    if (d.grow > 0f) { float s = Mathf.Lerp(0.3f, d.grow, 1f - (1f - t) * (1f - t)); d.go.transform.localScale = new Vector3(s, 1f, s); }
                    var c = d.col; c.a *= d.grow > 0f ? (1f - t) : Mathf.Clamp01((1f - t) * 3f);
                    d.mat.SetColor("_BaseColor", c);
                }
            }
        }

        // ------------------------------------------------------------------ shared resources
        static void EnsureShared()
        {
            if (_strandMat != null && _shards != null) return;
            _strandMat = Mat(StrandTexture(), true, 2.6f);
            _lineMat = Mat(StrandTexture(), true, 1.4f);
            _glintMat = Mat(StarTexture(), true, 3f);
            _gashMat = Mat(GashTexture(), true, 2.4f);
            _furrowMat = Mat(FurrowTexture(), false, 1f);
            _crackMat = Mat(CrackTexture(), false, 1f);
            _ringMat = Mat(RingTexture(), true, 1f);
            var soft = Dormant.World.ParticleMaterials.Soft(true);
            var softA = Dormant.World.ParticleMaterials.Soft(false);
            var host = new GameObject("WardenFxShared");
            _shards = System(host, "Shards", soft, 0.5f, 60);
            _sparks = System(host, "Sparks", soft, 0.2f, 40);
            _puffs = System(host, "SnowPuffs", softA, -0.05f, 60);
            _plume = System(host, "SnowPlume", softA, 0.25f, 40);
            _glints = System(host, "Glints", _glintMat, 0f, 16);
            _gashes = System(host, "Gashes", _gashMat, 0f, 12);
            _decalMesh = FlatQuad();
            _hiss = Noise("WardenHiss", 0.7f, 0.5f, 0.55f, false);
            _inhale = Noise("WardenInhale", 0.65f, 0.45f, 0.12f, true);
        }

        static ParticleSystem System(GameObject host, string name, Material mat, float gravity, int max)
        {
            var go = new GameObject(name); go.transform.SetParent(host.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity; main.maxParticles = max; main.startSpeed = 0f;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                                              new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        static Material Mat(Texture2D tex, bool additive, float intensity)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(intensity, intensity, intensity, 1f));
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        static Mesh FlatQuad()
        {
            var m = new Mesh { name = "WardenDecalQuad" };
            m.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        // ---- procedural textures ----
        static float Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return (h & 0xFFFFFF) / 16777215f; } }
        static float Noise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float xf = x - xi, yf = y - yi;
            float a = Hash(xi, yi), b = Hash(xi + 1, yi), c = Hash(xi, yi + 1), d = Hash(xi + 1, yi + 1);
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
        static Texture2D Tex(int w, int h, System.Func<float, float, Color> f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            t.SetPixels(px); t.Apply(); return t;
        }
        // strand: thin bright core across v, ragged noise-eroded edges, broken toward the tail (u -> 1)
        static Texture2D StrandTexture() => Tex(128, 32, (u, v) =>
        {
            float across = 1f - Mathf.Abs(v - 0.5f) * 2f;
            float core = Mathf.Pow(Mathf.Clamp01(across), 3f);
            float n = Noise(u * 22f, v * 5f) * 0.6f + Noise(u * 60f, v * 12f) * 0.4f;
            float erode = Mathf.SmoothStep(0f, 1f, u);
            float a = core * Mathf.Clamp01((n - erode * 0.75f) * 2.2f + 0.25f);
            a *= Mathf.Clamp01(u * 8f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(a * 1.3f));
        });
        static Texture2D StarTexture() => Tex(64, 64, (u, v) =>
        {
            float x = Mathf.Abs(u - 0.5f) * 2f, y = Mathf.Abs(v - 0.5f) * 2f;
            float r = Mathf.Sqrt(x * x + y * y);
            float spikes = Mathf.Max(Mathf.Clamp01(1f - x * 9f) * (1f - y), Mathf.Clamp01(1f - y * 9f) * (1f - x));
            float a = Mathf.Clamp01(spikes * 1.4f + Mathf.Clamp01(1f - r * 3.5f));
            return new Color(1f, 1f, 1f, a);
        });
        static Texture2D GashTexture() => Tex(128, 32, (u, v) =>
        {
            float t = Mathf.Sin(u * Mathf.PI);
            float w = 0.08f + 0.35f * t;
            float a = Mathf.Clamp01(1f - Mathf.Abs(v - 0.5f) * 2f / w) * t;
            return new Color(1f, 1f, 1f, a);
        });
        static Texture2D FurrowTexture() => Tex(64, 128, (u, v) =>
        {
            float a = 0f;
            for (int i = 0; i < 3; i++)
            {
                float cx = 0.25f + i * 0.25f + (Noise(v * 6f, i * 3f) - 0.5f) * 0.05f;
                float w = 0.045f * Mathf.Sin(v * Mathf.PI);
                a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(u - cx) / Mathf.Max(0.001f, w)));
            }
            float n = 0.75f + Noise(u * 20f, v * 30f) * 0.25f;
            return new Color(0.42f * n, 0.46f * n, 0.6f * n, a * 0.9f);
        });
        static Texture2D CrackTexture() => Tex(128, 128, (u, v) =>
        {
            float x = u - 0.5f, y = v - 0.5f; float r = Mathf.Sqrt(x * x + y * y) * 2f;
            float ang = Mathf.Atan2(y, x);
            float a = 0f;
            for (int i = 0; i < 7; i++)
            {
                float target = i * Mathf.PI * 2f / 7f + (Noise(i * 7f, r * 4f) - 0.5f) * 0.6f;
                float d = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, target * Mathf.Rad2Deg)) * Mathf.Deg2Rad * r;
                a = Mathf.Max(a, Mathf.Clamp01(1f - d / (0.03f * (1.2f - r))));
            }
            a *= Mathf.Clamp01((1f - r) * 3f);
            a = Mathf.Max(a, Mathf.Clamp01(1f - r * 4f) * 0.6f);
            return new Color(0.28f, 0.3f, 0.42f, a);
        });
        static Texture2D RingTexture() => Tex(128, 128, (u, v) =>
        {
            float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
            float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.85f) / 0.12f) * (0.7f + 0.3f * Noise(u * 30f, v * 30f));
            return new Color(1f, 1f, 1f, a);
        });

        static AudioClip Noise(string name, float duration, float volume, float lowPass, bool rising)
        {
            const int rate = 22050; int n = Mathf.CeilToInt(rate * duration);
            var s = new float[n]; float f = 0f; uint seed = 0x9E3779B9u;
            for (int i = 0; i < n; i++)
            {
                seed = 1664525u * seed + 1013904223u;
                float nz = ((seed >> 8) / 8388607.5f) - 1f;
                float t = i / (float)(n - 1);
                float lp = rising ? Mathf.Lerp(lowPass * 0.4f, lowPass * 2.5f, t) : lowPass;
                f = Mathf.Lerp(f, nz, lp);
                float env = rising ? Mathf.SmoothStep(0f, 1f, t) * (1f - Mathf.Pow(t, 8f)) : Mathf.Sin(Mathf.PI * Mathf.Sqrt(t));
                s[i] = f * env * volume;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(s, 0);
            return clip;
        }
    }
}
