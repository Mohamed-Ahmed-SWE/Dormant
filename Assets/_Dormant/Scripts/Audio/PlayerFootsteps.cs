using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.Audio
{
    /// <summary>Footsteps of the player by distance walked, with the ground of the map (snow, sand or stone). Added by SceneAudioDirector.</summary>
    public sealed class PlayerFootsteps : MonoBehaviour
    {
        CharacterController _cc; Vector3 _last; float _walked; string _set;

        void Start()
        {
            _cc = GetComponent<CharacterController>(); _last = transform.position;
            string s = SceneManager.GetActiveScene().name;
            _set = s == "WinterMountain" ? "StepSnow" : s == "ForgottenShore" ? "StepSand" : "StepStone";
        }

        void Update()
        {
            var d = transform.position - _last; _last = transform.position; d.y = 0f;
            if (_cc == null || !_cc.isGrounded || d.magnitude > 2f) return;
            float speed = d.magnitude / Mathf.Max(0.001f, Time.deltaTime);
            if (speed < 0.4f) { _walked = 0.6f; return; }
            _walked += d.magnitude;
            float stride = speed > 4.5f ? 1.45f : 0.85f;
            if (_walked < stride) return;
            _walked = 0f;
            GameAudio.PlayAt(_set, transform.position, speed > 4.5f ? 0.55f : 0.32f, 18f);
        }
    }
}
