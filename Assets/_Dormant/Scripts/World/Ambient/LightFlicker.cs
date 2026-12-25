using UnityEngine;

namespace Dormant.World
{
    /// <summary>Adds subtle, noisy flicker to a local light.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    public sealed class LightFlicker : MonoBehaviour
    {
        [SerializeField] float baseIntensity = 1f;
        [SerializeField, Min(0f)] float flickerAmount = 0.35f;
        [SerializeField, Min(0f)] float speed = 6f;
        [SerializeField] Color warmShift = new Color(1f, 0.74f, 0.46f, 1f);

        Light _light;
        Color _baseColor;
        Vector3 _baseLocalPosition;
        float _noiseSeed;

        void Awake()
        {
            _light = GetComponent<Light>();
            baseIntensity = _light.intensity;
            _baseColor = _light.color;
            _baseLocalPosition = transform.localPosition;
            _noiseSeed = Random.Range(0f, 997f);
        }

        void Update()
        {
            float time = Time.time * speed;
            float noise = Mathf.PerlinNoise(_noiseSeed, time);
            float variation = (noise - 0.5f) * 2f * flickerAmount;
            _light.intensity = Mathf.Max(0f, baseIntensity * (1f + variation));
            _light.color = Color.Lerp(_baseColor, warmShift, noise * 0.12f);

            float jitterX = (Mathf.PerlinNoise(_noiseSeed + 13.1f, time * 0.7f) - 0.5f) * 0.024f;
            float jitterY = (Mathf.PerlinNoise(_noiseSeed + 37.7f, time * 0.8f) - 0.5f) * 0.024f;
            float jitterZ = (Mathf.PerlinNoise(_noiseSeed + 59.3f, time * 0.6f) - 0.5f) * 0.024f;
            transform.localPosition = _baseLocalPosition + new Vector3(jitterX, jitterY, jitterZ);
        }

        void OnDisable()
        {
            if (_light != null)
            {
                _light.intensity = baseIntensity;
                _light.color = _baseColor;
            }
            transform.localPosition = _baseLocalPosition;
        }
    }
}
