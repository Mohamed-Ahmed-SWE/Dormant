using UnityEngine;
using UnityEngine.Rendering;

namespace Dormant.World
{
    /// <summary>
    /// Snow that falls in a box around the main camera. It fades out when something is overhead
    /// (the summit cave roof, a wagon cover) so it never snows indoors.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SnowFall : MonoBehaviour
    {
        [SerializeField] float areaSize = 70f;
        [SerializeField] float heightAbove = 14f;
        [SerializeField, Min(1)] int rate = 900;
        [SerializeField] Color colour = new Color(0.92f, 0.95f, 1f, 0.85f);
        [SerializeField] Vector2 wind = new Vector2(0.9f, 0.35f);

        ParticleSystem _ps;
        Transform _cam;
        float _nextCheck, _targetRate, _currentRate;

        void Awake()
        {
            var go = new GameObject("SnowParticles");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.maxParticles = rate * 10;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = colour;
            main.gravityModifier = 0f;

            var emission = _ps.emission;
            emission.rateOverTime = rate;
            _targetRate = _currentRate = rate;

            var shape = _ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(areaSize, 1f, areaSize);

            var vel = _ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(wind.x - 0.4f, wind.x + 0.4f);
            vel.y = new ParticleSystem.MinMaxCurve(-2.4f, -1.5f);
            vel.z = new ParticleSystem.MinMaxCurve(wind.y - 0.4f, wind.y + 0.4f);

            var noise = _ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.3f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.material = ParticleMaterials.Soft(false);
            _ps.Play();
        }

        void LateUpdate()
        {
            if (_cam == null)
            {
                var c = Camera.main;
                if (c == null) return;
                _cam = c.transform;
            }
            transform.position = _cam.position + Vector3.up * heightAbove;

            if (Time.time >= _nextCheck)
            {
                _nextCheck = Time.time + 0.3f;
                bool covered = Physics.Raycast(_cam.position + Vector3.up * 0.5f, Vector3.up, 25f, ~0, QueryTriggerInteraction.Ignore);
                _targetRate = covered ? 0f : rate;
            }
            _currentRate = Mathf.MoveTowards(_currentRate, _targetRate, rate * 1.5f * Time.deltaTime);
            var emission = _ps.emission;
            emission.rateOverTime = _currentRate;
        }
    }
}
