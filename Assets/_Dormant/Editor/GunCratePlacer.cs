using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Place Pistol Crate. Hides the Ashen Pistol's crate behind a boulder on the Forgotten Shore:
    /// out of sight from the spawn, so the player has to explore to find it. Safe to run again (it moves the crate).
    /// </summary>
    public static class GunCratePlacer
    {
        const string CrateName = "PistolCrate";

        [MenuItem("Dormant/Place Pistol Crate")]
        static void PlaceFromMenu() => PlaceInOpenScene(save: true);

        /// <param name="save">false while the shore builder is still assembling a brand-new scene (it saves the scene itself).</param>
        public static void PlaceInOpenScene(bool save)
        {
            var scene = EditorSceneManager.GetActiveScene();
            var boulders = GameObject.Find("Boulders");
            if (boulders == null) { Debug.LogWarning("[Dormant] Open the Forgotten Shore scene first (no Boulders found)."); return; }

            foreach (var old in Object.FindObjectsByType<GunCrate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(old.gameObject);

            Vector2 spawn = new Vector2(0f, -34f);
            Transform best = null; float bestScore = float.MaxValue;
            foreach (Transform b in boulders.transform)
            {
                Vector2 p = new Vector2(b.position.x, b.position.z);
                float d = Vector2.Distance(p, spawn);
                if (d < 16f || d > 50f) continue;                              // not on the first steps, not at the far end
                float score = Mathf.Abs(d - 28f);                             // a short walk from the spawn
                if (score < bestScore) { bestScore = score; best = b; }
            }
            if (best == null) { Debug.LogWarning("[Dormant] No boulder at a good distance from the spawn."); return; }

            Vector3 away = new Vector3(best.position.x - spawn.x, 0f, best.position.z - spawn.y).normalized;
            float radius = Mathf.Max(best.lossyScale.x, best.lossyScale.z) * 0.5f;
            Vector3 pos = best.position + away * (radius + 1.0f) + Vector3.Cross(Vector3.up, away) * 0.6f;
            pos.y = ForgottenShoreBuilder.Height(pos.x, pos.z);

            var crate = new GameObject(CrateName);
            crate.transform.position = pos;
            crate.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(Vector3.forward, away, Vector3.up) + 90f, 0f);
            crate.AddComponent<GunCrate>();
            EditorSceneManager.MarkSceneDirty(scene);
            if (save) EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Dormant] Pistol crate placed at {pos} behind boulder {best.name} ({bestScore + 28f:0} m from the spawn).");
        }
    }
}
