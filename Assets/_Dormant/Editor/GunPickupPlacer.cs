using System.Collections.Generic;
using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.EditorTools
{
    public static class GunPickupPlacer
    {
        const string ChapelPath = "Assets/_Dormant/Scenes/DrownedChapel.unity";
        const string ShorePath = "Assets/_Dormant/Scenes/ForgottenShore.unity";

        [MenuItem("Dormant/Place Extra Gun Caches")]
        public static void PlaceInOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path == ChapelPath) PlaceChapelCache();
            else if (scene.path == ShorePath) PlaceShoreCaches();
            else
            {
                Debug.LogWarning("[Dormant] Open DrownedChapel or ForgottenShore before placing extra gun caches.");
                return;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void PlaceChapelCache()
        {
            RemoveOldCaches();
            var cache = new GameObject("ExtraGunCache_machine_pistol");
            cache.transform.position = new Vector3(30f, 1f, 78f);
            cache.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            cache.AddComponent<GunCrate>().ConfigureItem("machine_pistol");
            Debug.Log("[Dormant] Placed the Machine Pistol cache in the Chapel's far route.");
        }

        static void PlaceShoreCaches()
        {
            var boulders = GameObject.Find("Boulders");
            if (boulders == null)
            {
                Debug.LogWarning("[Dormant] Forgotten Shore has no Boulders group.");
                return;
            }

            RemoveOldCaches();
            var used = new List<Vector3>();
            PlaceNearBoulder(boulders.transform, "revolver", 34f, used);
            PlaceNearBoulder(boulders.transform, "shotgun", 41f, used);
            PlaceNearBoulder(boulders.transform, "scoped_rifle", 48f, used);
            Debug.Log("[Dormant] Placed three extra gun caches along the Shore's exploration route.");
        }

        static void PlaceNearBoulder(Transform boulders, string itemId, float targetDistance, List<Vector3> used)
        {
            const float spawnX = 0f;
            const float spawnZ = -34f;
            Transform best = null;
            float bestScore = float.MaxValue;
            foreach (Transform boulder in boulders)
            {
                float distance = Vector2.Distance(new Vector2(boulder.position.x, boulder.position.z), new Vector2(spawnX, spawnZ));
                if (distance < 18f || distance > 58f) continue;
                bool occupied = false;
                foreach (var point in used)
                    if ((point - boulder.position).sqrMagnitude < 144f) { occupied = true; break; }
                if (occupied) continue;
                float score = Mathf.Abs(distance - targetDistance);
                if (score < bestScore) { bestScore = score; best = boulder; }
            }
            if (best == null)
            {
                Debug.LogWarning($"[Dormant] No free boulder for {itemId}.");
                return;
            }

            Vector3 away = new Vector3(best.position.x - spawnX, 0f, best.position.z - spawnZ).normalized;
            float radius = Mathf.Max(best.lossyScale.x, best.lossyScale.z) * 0.5f;
            Vector3 position = best.position + away * (radius + 1.1f) + Vector3.Cross(Vector3.up, away) * 0.7f;
            position.y = ForgottenShoreBuilder.Height(position.x, position.z);
            var cache = new GameObject("ExtraGunCache_" + itemId);
            cache.transform.position = position;
            cache.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(Vector3.forward, away, Vector3.up) + 90f, 0f);
            cache.AddComponent<GunCrate>().ConfigureItem(itemId);
            used.Add(best.position);
        }

        static void RemoveOldCaches()
        {
            foreach (var crate in Object.FindObjectsByType<GunCrate>(FindObjectsInactive.Include))
                if (crate.gameObject.name.StartsWith("ExtraGunCache_"))
                    Object.DestroyImmediate(crate.gameObject);
        }
    }
}
