using UnityEngine;

namespace Dormant.World
{
    /// <summary>Scrolls a water texture and gently bobs its surface.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterMotion : MonoBehaviour
    {
        [SerializeField] Vector2 scrollA = new Vector2(0.006f, 0.003f);
        [SerializeField] Vector2 scrollB = new Vector2(-0.002f, 0.005f);
        [SerializeField, Min(0f)] float bobHeight = 0.12f;
        [SerializeField, Min(0f)] float bobSpeed = 0.35f;

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        Material _material;
        Vector2 _baseOffset;
        Vector3 _baseLocalPosition;
        bool _usesBaseMap;
        bool _initialized;

        void Awake()
        {
            var renderer = GetComponent<Renderer>();
            if (renderer == null)
            {
                Debug.LogWarning("[WaterMotion] A Renderer is required.", this);
                enabled = false;
                return;
            }

            _material = renderer.material;
            _usesBaseMap = _material.HasProperty(BaseMapId);
            _baseOffset = _usesBaseMap ? _material.GetTextureOffset("_BaseMap") : _material.mainTextureOffset;
            _baseLocalPosition = transform.localPosition;
            _initialized = true;
        }

        void Update()
        {
            if (!_initialized) return;

            Vector2 offset = _baseOffset + (scrollA + scrollB) * Time.time;
            if (_usesBaseMap) _material.SetTextureOffset(BaseMapId, offset);
            else _material.mainTextureOffset = offset;

            float bob = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            transform.localPosition = _baseLocalPosition + Vector3.up * bob;
        }

        void OnDisable()
        {
            if (!_initialized) return;

            if (_material != null)
            {
                if (_usesBaseMap) _material.SetTextureOffset(BaseMapId, _baseOffset);
                else _material.mainTextureOffset = _baseOffset;
            }
            transform.localPosition = _baseLocalPosition;
        }

        void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
