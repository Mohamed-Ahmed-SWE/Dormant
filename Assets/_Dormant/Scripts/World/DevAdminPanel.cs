using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Dormant.World
{
    /// <summary>
    /// F9 on every playable map (the Frozen Citadel keeps its own, richer panel): jump to any chapter, heal, toggle invulnerability.
    /// Made for the demo so any chapter can be reached in seconds.
    /// </summary>
    public sealed class DevAdminPanel : MonoBehaviour
    {
        static readonly string[] Scenes = { "DrownedChapel", "ForgottenShore", "WinterMountain", "DarkCity" };
        static readonly string[] Titles = { "1   Drowned Chapel", "2   Forgotten Shore", "3   Black Mountain (story)", "4   Dark City" };
        bool _open, _shield; float _scale; CursorLockMode _lock; bool _visible;
        Dormant.Combat.Health _hp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!(Application.isEditor || Debug.isDebugBuild)) return;      // demo tool: never in a release build
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }
        static void OnLoaded(Scene s, LoadSceneMode m)
        {
            if (System.Array.IndexOf(Scenes, s.name) < 0) return;
            if (s.name == "WinterMountain") return;                 // the Citadel has its own F9 panel
            if (FindAnyObjectByType<DevAdminPanel>() == null) new GameObject("DevAdminPanel").AddComponent<DevAdminPanel>();
        }

        void Update()
        {
            if (_hp == null) { var tpc = FindFirstObjectByType<StarterAssets.ThirdPersonController>(); if (tpc != null) _hp = tpc.GetComponent<Dormant.Combat.Health>(); }
            if (_shield && _hp != null) _hp.SetInvulnerable(0.25f);
            var k = Keyboard.current;
            if (k != null && k.f9Key.wasPressedThisFrame) { if (_open) Close(); else Open(); }
        }

        void Open() { _open = true; _scale = Time.timeScale; _lock = Cursor.lockState; _visible = Cursor.visible; Time.timeScale = 0f; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        void Close() { _open = false; Time.timeScale = _scale <= 0f ? 1f : _scale; Cursor.lockState = _lock; Cursor.visible = _visible; }
        void OnDestroy() { if (_open) { Time.timeScale = 1f; } }

        void OnGUI()
        {
            if (!_open) return;
            float z = Mathf.Max(1f, Screen.height / 720f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width / 2f - 230 * z, Screen.height / 2f - 170 * z, 0), Quaternion.identity, Vector3.one * z);
            GUI.color = new Color(.035f, .065f, .11f, .98f); GUI.DrawTexture(new Rect(0, 0, 460, 340), Texture2D.whiteTexture);
            GUI.color = new Color(.57f, .86f, 1);
            GUI.Label(new Rect(22, 14, 420, 34), "DORMANT    /    ADMIN", new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold });
            GUI.color = Color.white;
            var style = new GUIStyle(GUI.skin.button) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
            for (int i = 0; i < Scenes.Length; i++)
            {
                GUI.color = SceneManager.GetActiveScene().name == Scenes[i] ? Color.cyan : Color.white;
                if (GUI.Button(new Rect(22, 60 + i * 41, 416, 36), "    " + Titles[i], style)) { Close(); SceneManager.LoadScene(Scenes[i]); }
            }
            GUI.color = Color.white;
            if (GUI.Button(new Rect(22, 240, 202, 36), "Heal") && _hp != null) _hp.Heal(_hp.Max);
            if (GUI.Button(new Rect(234, 240, 204, 36), "Invulnerability   " + (_shield ? "ON" : "OFF"))) _shield = !_shield;
            if (GUI.Button(new Rect(22, 288, 416, 36), "Resume     [ F9 ]")) Close();
            GUI.matrix = old;
        }
    }
}
