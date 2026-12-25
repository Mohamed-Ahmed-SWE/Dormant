using System.Collections;
using Dormant.Combat;
using UnityEngine;

namespace Dormant.World
{
    /// <summary>
    /// A practice target for week 1: flashes and wobbles when hit, breaks at 0 health,
    /// and comes back a few seconds later. Replaced by real enemies in week 2.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class TrainingDummy : MonoBehaviour
    {
        [SerializeField] float respawnTime = 3f;
        [SerializeField] Color hitColor = new Color(1f, 0.45f, 0.35f);

        Health _health;
        Renderer[] _renderers;
        Collider[] _colliders;
        Color[] _baseColors;
        MaterialPropertyBlock _mpb;
        Vector3 _basePos;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            _health = GetComponent<Health>();
            _renderers = GetComponentsInChildren<Renderer>();
            _colliders = GetComponentsInChildren<Collider>();
            _mpb = new MaterialPropertyBlock();
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                var m = _renderers[i].sharedMaterial;
                _baseColors[i] = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            }
            _basePos = transform.position;
            _health.Damaged += (_, source) => StartCoroutine(HitReaction(source));
            _health.Died += () => StartCoroutine(BreakAndReturn());
        }

        IEnumerator HitReaction(GameObject source)
        {
            SetColor(hitColor);
            Vector3 push = source != null ? (transform.position - source.transform.position) : Vector3.zero;
            push.y = 0f;
            push = push.normalized * 0.15f;
            for (float t = 0f; t < 0.15f; t += Time.deltaTime)
            {
                transform.position = _basePos + push * Mathf.Sin(t / 0.15f * Mathf.PI);
                yield return null;
            }
            transform.position = _basePos;
            ResetColor();
        }

        IEnumerator BreakAndReturn()
        {
            SetVisible(false);
            yield return new WaitForSeconds(respawnTime);
            _health.ResetHealth();
            ResetColor();
            SetVisible(true);
        }

        void SetVisible(bool visible)
        {
            foreach (var r in _renderers) r.enabled = visible;
            foreach (var c in _colliders) c.enabled = visible;
            var target = GetComponent<LockOnTarget>();
            if (target != null) target.enabled = visible;
        }

        void SetColor(Color c)
        {
            foreach (var r in _renderers)
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                r.SetPropertyBlock(_mpb);
            }
        }

        void ResetColor()
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, _baseColors[i]);
                _renderers[i].SetPropertyBlock(_mpb);
            }
        }
    }
}
