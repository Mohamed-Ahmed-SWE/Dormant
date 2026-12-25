using Dormant.UI;
using UnityEngine;

namespace Dormant.World
{
    /// <summary>
    /// Shows a Hollow-Knight-style place name ("The Ashen Barrow") when the player walks into a zone.
    /// A plain distance check, so it needs no collider or rigidbody and works in any scene.
    /// </summary>
    public sealed class AreaTitleTrigger : MonoBehaviour
    {
        public string title = "";
        public string subtitle = "";
        public float radius = 20f;

        Transform _player;
        PlayerHUD _hud;
        bool _inside;
        float _nextCheck;

        void Update()
        {
            if (Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 0.4f;

            if (_player == null)
            {
                var go = GameObject.FindWithTag("Player");
                if (go == null) return;
                _player = go.transform;
            }
            if (_hud == null)
            {
                _hud = FindAnyObjectByType<PlayerHUD>();
                if (_hud == null) return;
            }

            Vector3 d = _player.position - transform.position;
            d.y = 0f;
            float sqr = d.sqrMagnitude;
            if (!_inside && sqr < radius * radius)
            {
                _inside = true;
                _hud.ShowAreaTitle(title, subtitle);
            }
            else if (_inside && sqr > (radius + 6f) * (radius + 6f))
            {
                _inside = false;     // a little slack so standing on the edge does not retrigger
            }
        }
    }
}
