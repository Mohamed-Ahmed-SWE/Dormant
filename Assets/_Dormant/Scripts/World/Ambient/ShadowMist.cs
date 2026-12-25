using UnityEngine;
using UnityEngine.Rendering;

namespace Dormant.World
{
    /// <summary>Slow, huge, dark billboards that drift around a mountain: the shadow side's mist.</summary>
    [DisallowMultipleComponent]
    public sealed class ShadowMist : MonoBehaviour
    {
        [SerializeField] Vector3 boxSize = new Vector3(160f, 50f, 160f);
        [SerializeField] Color colour = new Color(0.10f, 0.04f, 0.16f, 0.35f);
        [SerializeField, Min(1)] int count = 70;
        [SerializeField] Vector2 size = new Vector2(16f, 34f);

        void Awake()
        {
            var go = new GameObject("MistParticles");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(18f, 26f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = colour;

            var emission = ps.emission;
            emission.rateOverTime = count / 22f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.3f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.material = ParticleMaterials.Soft(false);
            ps.Play();
        }
    }
}
