using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Dormant.World
{
    /// <summary>
    /// Demo helper: F4 cycles the game speed 1x, 2x, 4x, 8x (the whole world runs faster: marches, fights, cutscene waits).
    /// Works in every map. Pausing still pauses; going back to the title resets it to 1x.
    /// </summary>
    public sealed class DevTimeScale : MonoBehaviour
    {
        static readonly float[] Steps = { 1f, 2f, 4f, 8f };
        int _i; float _applied = 1f; float _shownUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!(Application.isEditor || Debug.isDebugBuild)) return;      // demo tool: never in a release build
            if (FindAnyObjectByType<DevTimeScale>() != null) return;
            var go = new GameObject("DevTimeScale"); DontDestroyOnLoad(go); go.AddComponent<DevTimeScale>();
        }

        void Update()
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene == "Title") { if (_i != 0) { _i = 0; if (Time.timeScale == _applied) Time.timeScale = 1f; _applied = 1f; } return; }
            var k = Keyboard.current;
            if (k != null && k.f4Key.wasPressedThisFrame)
            {
                _i = (_i + 1) % Steps.Length; _shownUntil = Time.unscaledTime + 2f;
                if (Time.timeScale > 0f) { Time.timeScale = Steps[_i]; _applied = Steps[_i]; }
                return;
            }
            // keep our speed unless something else (pause, a slow-motion hit) has taken the time scale: then leave it alone
            if (_i != 0 && Time.timeScale > 0f && Mathf.Approximately(Time.timeScale, 1f) && !GameplayManager.IsPaused) { Time.timeScale = Steps[_i]; _applied = Steps[_i]; }
        }

        void OnGUI()
        {
            if (_i == 0 && Time.unscaledTime > _shownUntil) return;
            var st = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            GUI.color = _i == 0 ? Color.white : new Color(0.6f, 0.9f, 1f);
            GUI.Label(new Rect(Screen.width - 220, 8, 210, 30), "SPEED  x" + Steps[_i] + "   [F4]", st);
        }
    }
}
