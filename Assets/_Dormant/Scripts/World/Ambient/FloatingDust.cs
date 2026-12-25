using UnityEngine;
using UnityEngine.Rendering;
namespace Dormant.World
{
    /// <summary>Creates a soft, slow-moving dust field around its transform.</summary>
    [DisallowMultipleComponent]
    public sealed class FloatingDust : MonoBehaviour
    {
        [SerializeField] Vector3 boxSize = new Vector3(30f, 12f, 30f);
        [SerializeField] Color colour = new Color(0.72f, 0.86f, 1f, 0.08f);
        [SerializeField, Min(1)] int count = 60;
        GameObject _particleObject;
        ParticleSystem _particles;
        Material _material;
        Texture2D _softTexture;
        void Awake()
        {
            _particleObject = new GameObject("FloatingDustParticles");
            _particleObject.transform.SetParent(transform, false);
            _particles = _particleObject.AddComponent<ParticleSystem>();
            var particleRenderer = _particleObject.GetComponent<ParticleSystemRenderer>();
            _softTexture = CreateSoftTexture();
            _material = CreateParticleMaterial();
            particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            if (_material != null) particleRenderer.material = _material;
            ConfigureParticles();
        }
        void ConfigureParticles()
        {
            var main = _particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.prewarm = true;
            main.maxParticles = Mathf.Max(1, count);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            main.startColor = colour;
            main.gravityModifier = 0f;
            var emission = _particles.emission;
            emission.rateOverTime = Mathf.Max(1, count) / 11f;
            var shape = _particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Mathf.Abs(boxSize.x), Mathf.Abs(boxSize.y), Mathf.Abs(boxSize.z));
            var velocity = _particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.025f, 0.025f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.015f, 0.02f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.025f, 0.025f);
        }
        Material CreateParticleMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogWarning("[FloatingDust] No supported particle shader was found.", this);
                return null;
            }

            var material = new Material(shader);
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", _softTexture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", _softTexture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 2f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.One);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }
        static Texture2D CreateSoftTexture()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            texture.name = "RuntimeSoftDust";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), 2f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }
        void OnEnable()
        {
            if (_particles != null) _particles.Play();
        }
        void OnDisable()
        {
            if (_particles != null) _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        void OnDestroy()
        {
            if (_particleObject != null) Destroy(_particleObject);
            if (_material != null) Destroy(_material);
            if (_softTexture != null) Destroy(_softTexture);
        }
    }
}
