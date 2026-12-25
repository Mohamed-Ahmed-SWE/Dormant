using StarterAssets;
using UnityEngine;

namespace Dormant.World
{
    /// <summary>
    /// Puts the sea to work. Put it on the sea plane (the plane's height is the water level).
    ///  - Wading: the deeper the player stands, the slower they move and the lower they jump.
    ///  - Past maxDepth the sea pushes the player back toward the land (there is no swim animation yet).
    ///  - Ripple rings and splash droplets while moving in water, plus a splash sound when entering and on every wading step.
    ///  - A procedural wave loop whose volume grows as the player nears the sea.
    /// All sounds are generated in code, no audio files needed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WaterSurface : MonoBehaviour
    {
        [SerializeField] float waistDepth = 1.0f;
        [SerializeField] float maxDepth = 1.45f;
        [SerializeField] Vector3 landDirection = Vector3.forward;
        [SerializeField, Range(0.2f, 1f)] float slowestSpeed = 0.5f;
        [SerializeField, Range(0f, 1f)] float waveVolume = 0.62f;
        [SerializeField, Range(0f, 1f)] float windVolume = 0.16f;
        [SerializeField] float hearDistance = 110f;

        ThirdPersonController _player;
        CharacterController _cc;
        Renderer _renderer;
        float _baseMove, _baseSprint, _baseJump, _wet, _nextStep, _waveVol;
        bool _inWater;
        Vector3 _lastPos;
        ParticleSystem _ripples, _spray;
        AudioSource _waves, _wind, _sfx;
        AudioClip _splash, _wade;
        float _surfaceY;

        void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _surfaceY = transform.position.y;

            _splash = MakeSplash();
            _wade = MakeWade();
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;

            _waves = gameObject.AddComponent<AudioSource>();
            _waves.clip = MakeWaves();
            _waves.loop = true;
            _waves.spatialBlend = 0f;
            _waves.volume = 0f;
            _waves.Play();

            _wind = gameObject.AddComponent<AudioSource>();
            _wind.clip = MakeWind();
            _wind.loop = true;
            _wind.spatialBlend = 0f;
            _wind.volume = windVolume;
            _wind.Play();

            _ripples = MakeRipples();
            _spray = MakeSpray();
        }

        void Update()
        {
            if (_player == null)
            {
                _player = FindAnyObjectByType<ThirdPersonController>();
                if (_player == null) return;
                _cc = _player.GetComponent<CharacterController>();
                _baseMove = _player.MoveSpeed;
                _baseSprint = _player.SprintSpeed;
                _baseJump = _player.JumpHeight;
                _lastPos = _player.transform.position;
            }

            float dt = Time.deltaTime;
            Vector3 pos = _player.transform.position;
            float depth = _surfaceY - pos.y;
            bool inWater = depth > 0.12f;
            float target = inWater ? Mathf.Clamp01(depth / waistDepth) : 0f;
            _wet = Mathf.Lerp(_wet, target, 1f - Mathf.Exp(-8f * dt));

            // wading slows you down and shortens the jump
            float k = Mathf.Lerp(1f, slowestSpeed, _wet);
            _player.MoveSpeed = _baseMove * k;
            _player.SprintSpeed = _baseSprint * k;
            _player.JumpHeight = _baseJump * Mathf.Lerp(1f, 0.45f, _wet);

            // too deep: the swell shoves you back
            if (depth > maxDepth && _cc != null && _cc.enabled)
                _cc.Move(landDirection.normalized * (3f + (depth - maxDepth) * 5f) * dt);

            // sounds and effects
            float speed = new Vector2(pos.x - _lastPos.x, pos.z - _lastPos.z).magnitude / Mathf.Max(dt, 0.0001f);
            _lastPos = pos;
            Vector3 surfacePoint = new Vector3(pos.x, _surfaceY + 0.03f, pos.z);

            if (inWater && !_inWater) { Splash(surfacePoint, 1f, 14); }
            _inWater = inWater;

            if (inWater && speed > 0.4f && Time.time >= _nextStep)
            {
                _nextStep = Time.time + Mathf.Lerp(0.65f, 0.40f, Mathf.Clamp01(speed / 6f)) + Random.Range(0f, 0.08f);   // uneven, so it never sounds like a drum beat
                Splash(surfacePoint, 0.45f + 0.35f * _wet, 5);
            }

            float distance = _renderer != null ? Mathf.Sqrt(_renderer.bounds.SqrDistance(pos)) : 0f;
            // the sea is always audible on the beach and swells as you walk toward it; deep in the dunes it fades to a far rumble
            float prox = Mathf.Pow(1f - Mathf.Clamp01(distance / hearDistance), 1.3f);
            float want = waveVolume * (0.25f + 0.75f * prox + 0.4f * _wet);
            _waveVol = Mathf.Lerp(_waveVol, Mathf.Clamp01(want), 1f - Mathf.Exp(-2f * dt));
            _waves.volume = _waveVol;
            _wind.volume = windVolume * (0.6f + 0.4f * (1f - prox));
        }

        void OnDisable()
        {
            if (_player != null)
            {
                _player.MoveSpeed = _baseMove;
                _player.SprintSpeed = _baseSprint;
                _player.JumpHeight = _baseJump;
            }
        }

        void Splash(Vector3 at, float strength, int drops)
        {
            _sfx.pitch = Random.Range(0.92f, 1.08f);
            _sfx.PlayOneShot(strength > 0.8f ? _splash : _wade, Mathf.Clamp01((strength > 0.8f ? 0.55f : 0.4f) * strength));

            var emit = new ParticleSystem.EmitParams { position = at };
            _ripples.Emit(emit, 1);
            if (strength > 0.8f) _ripples.Emit(emit, 1);

            _spray.transform.position = at;
            _spray.Emit(drops);
        }

        // ---------------------------------------------------------------------------------------------
        // Effects
        // ---------------------------------------------------------------------------------------------

        ParticleSystem MakeRipples()
        {
            var go = new GameObject("WaterRipples");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.3f;
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.maxParticles = 80;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(3.4f, AnimationCurve.EaseInOut(0f, 0.12f, 1f, 1f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.75f, 0.88f, 0.95f), 0f), new GradientColorKey(new Color(0.6f, 0.75f, 0.85f), 1f) },
                      new[] { new GradientAlphaKey(0.0f, 0f), new GradientAlphaKey(0.55f, 0.12f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.sharedMaterial = SpriteMaterial(RingTexture());
            ps.Play();
            return ps;
        }

        ParticleSystem MakeSpray()
        {
            var go = new GameObject("WaterSpray");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // cone shoots up
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.gravityModifier = 1.4f;
            main.maxParticles = 120;
            main.startColor = new Color(0.85f, 0.93f, 1f, 0.8f);
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.35f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = SpriteMaterial(SoftTexture());
            ps.Play();
            return ps;
        }

        static Material SpriteMaterial(Texture2D tex)
        {
            var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
            return m;
        }

        static Texture2D RingTexture()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Exp(-Mathf.Pow((d - 0.82f) / 0.07f, 2f)) * Mathf.Clamp01((1f - d) * 8f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return t;
        }

        static Texture2D SoftTexture()
        {
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 1.6f));
                }
            t.Apply();
            return t;
        }

        // ---------------------------------------------------------------------------------------------
        // Procedural sound
        // ---------------------------------------------------------------------------------------------

        /// <summary>
        /// 8 second loop of heavy surf: a steady low rumble (always audible, so there is never silence or a lone "tick")
        /// plus a washing "sshhh" that builds, crashes and drains away once per wave.
        /// </summary>
        static AudioClip MakeWaves()
        {
            const int sr = 22050, n = sr * 8, fade = sr / 2;
            var rng = new System.Random(11);
            int total = n + fade;
            var rumble = new float[total];
            var wash = new float[total];
            float r1 = 0f, r2 = 0f, w1 = 0f, w2 = 0f;
            for (int i = 0; i < total; i++)
            {
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                float v = (float)(rng.NextDouble() * 2.0 - 1.0);
                r1 += (w - r1) * 0.05f;  r2 += (r1 - r2) * 0.05f;      // body of the sea, roughly 50-250 Hz
                w1 += (v - w1) * 0.30f;  w2 += (w1 - w2) * 0.035f;     // foam wash, roughly 150 Hz - 1.5 kHz
                rumble[i] = r2;
                wash[i] = w1 - w2;
            }
            float rr = 0.0001f, wr = 0.0001f;
            for (int i = 0; i < total; i++) { rr += rumble[i] * rumble[i]; wr += wash[i] * wash[i]; }
            rr = Mathf.Sqrt(rr / total); wr = Mathf.Sqrt(wr / total);

            var data = new float[n];
            var mix = new float[total];
            for (int i = 0; i < total; i++)
            {
                float tt = i / (float)sr;
                float s1 = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * tt / 8f - 1.2f);       // big wave every 8 s
                float s2 = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * tt / 4f + 0.7f);       // smaller one in between
                float s = Mathf.Clamp01(s1 * 0.7f + s2 * 0.3f);
                mix[i] = rumble[i] / rr * (0.45f + 0.35f * s) + wash[i] / wr * (0.10f + 0.85f * s * s);
            }
            float peak = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                float v = i < fade ? Mathf.Lerp(mix[n + i], mix[i], i / (float)fade) : mix[i];
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.85f;
            var clip = AudioClip.Create("ProceduralSurf", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>12 second loop of low wind: soft noise that gusts and settles.</summary>
        static AudioClip MakeWind()
        {
            const int sr = 22050, n = sr * 12, fade = sr / 2;
            var rng = new System.Random(23);
            var raw = new float[n + fade];
            float a1 = 0f, a2 = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float tt = i / (float)sr;
                float gust = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * tt / 12f + 0.4f);
                float gust2 = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * tt / 3f + 2.1f);
                float g = Mathf.Clamp01(gust * 0.75f + gust2 * 0.25f);
                float a = Mathf.Lerp(0.02f, 0.09f, g);
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                a1 += (w - a1) * a;
                a2 += (a1 - a2) * a;
                raw[i] = a2 * (0.35f + 0.65f * g);
            }
            var data = new float[n];
            float peak = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                float v = i < fade ? Mathf.Lerp(raw[n + i], raw[i], i / (float)fade) : raw[i];
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.8f;
            var clip = AudioClip.Create("ProceduralWind", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Soft water: low-passed noise that swells in (no sharp attack, which is what made the old version sound like a gunshot),
        /// a slow churn, and a few rising "bloop" bubbles.
        /// </summary>
        static AudioClip MakeWaterClip(string clipName, float seconds, float attack, float decay, float hiAlpha, float loAlpha,
                                       float noiseGain, int bubbles, float bubbleGain, int seed)
        {
            const int sr = 22050;
            int n = (int)(sr * seconds);
            var rng = new System.Random(seed);
            var data = new float[n];
            float a1 = 0f, a2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / attack)) * Mathf.Exp(-t * decay);
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                a1 += (w - a1) * hiAlpha;                     // everything below ~2 kHz ...
                a2 += (w - a2) * loAlpha;                     // ... minus everything below ~500 Hz: a watery band with no low "thump"
                float churn = 1f + 0.35f * Mathf.Sin(2f * Mathf.PI * 13f * t + 1.3f);
                data[i] = (a1 - a2) * env * churn * noiseGain;
            }

            for (int b = 0; b < bubbles; b++)
            {
                float t0 = attack * 0.5f + (float)rng.NextDouble() * seconds * 0.55f;
                float f0 = 520f + (float)rng.NextDouble() * 900f;
                float gain = bubbleGain * (0.5f + 0.5f * (float)rng.NextDouble());
                int s0 = (int)(t0 * sr), len = (int)(0.09f * sr);
                float phase = 0f;
                for (int j = 0; j < len && s0 + j < n; j++)
                {
                    float tj = j / (float)sr;
                    phase += 2f * Mathf.PI * f0 * (1f + 5f * tj) / sr;          // pitch climbs ~45% like a bubble rising
                    float benv = Mathf.Exp(-tj * 38f) * (1f - Mathf.Exp(-tj * 500f));
                    data[s0 + j] += Mathf.Sin(phase) * benv * gain;
                }
            }

            float peak = 0.0001f;
            for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            int tail = (int)(0.03f * sr);
            for (int i = 0; i < n; i++)
            {
                float v = data[i] / peak * 0.8f;
                if (i > n - tail) v *= (n - i) / (float)tail;                    // fade out, no click at the end
                data[i] = v;
            }
            var clip = AudioClip.Create(clipName, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Stepping into the water: a full, gentle splash.</summary>
        static AudioClip MakeSplash() => MakeWaterClip("WaterEnter", 0.9f, 0.012f, 4.2f, 0.60f, 0.15f, 2.6f, 10, 0.45f, 5);

        /// <summary>One wading step: a short, soft slosh with a couple of bubbles.</summary>
        static AudioClip MakeWade() => MakeWaterClip("WaterWade", 0.45f, 0.02f, 8f, 0.55f, 0.16f, 2.0f, 3, 0.35f, 9);
    }
}
