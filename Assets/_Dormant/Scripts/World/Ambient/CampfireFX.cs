using UnityEngine;
using UnityEngine.Rendering;

namespace Dormant.World
{
    /// <summary>
    /// A particle fire: a core of bright licking flames, a softer outer flame, rising smoke and sparks.
    /// Built at runtime so it needs no assets; scale 1 = a camp fire, 0.25 = a torch.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampfireFX : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] float scale = 1f;
        [SerializeField] bool smoke = true;

        public void Configure(float s, bool withSmoke) { scale = s; smoke = withSmoke; }

        void Awake()
        {
            Flames("OuterFlame", 42f, new Vector2(0.6f, 1.05f), new Vector2(0.45f, 0.8f), new Vector2(0.9f, 1.5f), 0.26f,
                new Color(1f, 0.5f, 0.14f), new Color(0.7f, 0.1f, 0.02f));
            Flames("CoreFlame", 55f, new Vector2(0.35f, 0.6f), new Vector2(0.3f, 0.55f), new Vector2(1.0f, 1.6f), 0.13f,
                new Color(1f, 0.9f, 0.62f), new Color(1f, 0.42f, 0.08f));
            if (smoke) Smoke();
            var embers = new GameObject("Embers");
            embers.transform.SetParent(transform, false);
            embers.transform.localPosition = new Vector3(0f, 0.3f * scale, 0f);
            embers.AddComponent<FireEmbers>();
        }

        void Flames(string name, float rate, Vector2 size, Vector2 life, Vector2 rise, float radius, Color hot, Color cool)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x * scale, size.y * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            main.startColor = Color.white;

            var emission = ps.emission;
            emission.rateOverTime = rate * Mathf.Max(0.35f, scale);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.1f * scale, 0.1f * scale);
            vel.y = new ParticleSystem.MinMaxCurve(rise.x * scale, rise.y * scale);
            vel.z = new ParticleSystem.MinMaxCurve(-0.1f * scale, 0.1f * scale);

            // pull everything towards the middle as it rises: a flame shape, not a column
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.1f;
            limit.limit = 3f * scale;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f * scale;
            noise.frequency = 1.6f;
            noise.scrollSpeed = 1.2f;
            noise.octaveCount = 2;

            var sizeOver = ps.sizeOverLifetime;
            sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.1f)));

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(hot, 0f), new GradientColorKey(Color.Lerp(hot, cool, 0.5f), 0.45f), new GradientColorKey(cool, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.75f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = -10f;
            r.material = ParticleMaterials.Flame();
            ps.Play();
        }

        void Smoke()
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.9f * scale, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f * scale, 0.9f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.16f, 0.16f, 0.18f, 1f);

            var emission = ps.emission;
            emission.rateOverTime = 5f * Mathf.Max(0.4f, scale);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.25f * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);     // the wind takes it
            vel.y = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.3f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.5f;

            var sizeOver = ps.sizeOverLifetime;
            sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 3.2f)));

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.15f), new GradientAlphaKey(0.12f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.material = ParticleMaterials.Smoke();
            ps.Play();
        }
    }
}
