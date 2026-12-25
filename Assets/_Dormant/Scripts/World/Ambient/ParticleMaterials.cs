using UnityEngine;
using UnityEngine.Rendering;

namespace Dormant.World
{
    /// <summary>Shared runtime particle materials with a generated soft round texture.</summary>
    public static class ParticleMaterials
    {
        static Material _alpha, _additive;
        static Texture2D _tex;

        public static Material Soft(bool additive)
        {
            if (additive && _additive != null) return _additive;
            if (!additive && _alpha != null) return _alpha;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader);
            var tex = SoftTexture();
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;

            if (additive) _additive = m; else _alpha = m;
            return m;
        }

        static Material _flame, _smoke;
        static Texture2D _flameTex, _smokeTex;

        /// <summary>Additive flame: a teardrop of turbulent light.</summary>
        public static Material Flame()
        {
            if (_flame != null) return _flame;
            _flame = Make(FlameTexture(), true);
            if (_flame.HasProperty("_BaseColor")) _flame.SetColor("_BaseColor", new Color(2.6f, 2.2f, 2f, 1f));   // HDR: the fire blooms
            return _flame;
        }

        /// <summary>Alpha-blended smoke: a lumpy, soft puff.</summary>
        public static Material Smoke()
        {
            if (_smoke != null) return _smoke;
            _smoke = Make(SmokeTexture(), false);
            return _smoke;
        }

        static Material Make(Texture2D tex, bool additive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_SoftParticlesEnabled")) { m.SetFloat("_SoftParticlesEnabled", 1f); m.EnableKeyword("_SOFTPARTICLES_ON"); }
            if (m.HasProperty("_SoftParticlesFarFadeDistance")) m.SetFloat("_SoftParticlesFarFadeDistance", 0.6f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        static float Fbm(float x, float y, int oct)
        {
            float v = 0f, a = 0.5f, f = 1f;
            for (int i = 0; i < oct; i++) { v += a * Mathf.PerlinNoise(x * f + 17.3f * i, y * f + 9.1f * i); a *= 0.5f; f *= 2f; }
            return v;
        }

        static Texture2D FlameTexture()
        {
            if (_flameTex != null) return _flameTex;
            const int size = 128;
            _flameTex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FlameParticle" };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;    // v = -1 bottom, +1 top
                    float width = Mathf.Lerp(0.75f, 0.18f, Mathf.Clamp01((v + 1f) * 0.5f));     // narrows to a tip
                    float n = Fbm(x * 0.06f, y * 0.045f, 4);
                    float d = Mathf.Sqrt((u / width) * (u / width) + (v < 0f ? v * v * 1.6f : v * v * 0.55f));
                    float a = Mathf.Clamp01(1f - d) * Mathf.Lerp(0.55f, 1.25f, n);
                    a = Mathf.Clamp01(a * a * 1.6f);
                    _flameTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            _flameTex.Apply(true);
            return _flameTex;
        }

        static Texture2D SmokeTexture()
        {
            if (_smokeTex != null) return _smokeTex;
            const int size = 128;
            _smokeTex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "SmokeParticle" };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float n = Fbm(x * 0.05f + 40f, y * 0.05f + 40f, 5);
                    float a = Mathf.Clamp01((1f - d) * 1.4f) * Mathf.Clamp01(n * 1.8f - 0.35f);
                    _smokeTex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            _smokeTex.Apply(true);
            return _smokeTex;
        }

        static Texture2D SoftTexture()
        {
            if (_tex != null) return _tex;
            const int size = 32;
            _tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftParticle" };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    _tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            _tex.Apply();
            return _tex;
        }
    }
}
