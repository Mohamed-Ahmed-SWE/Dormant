using Dormant.World;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Place Starter Blade. The hero no longer starts with a sword or a shield: the Novice's Blade lies a few steps
    /// in front of the spawn point as a glowing pickup (touch it). Run it once in the Drowned Chapel scene and once in the Forgotten Shore
    /// scene (a pickup is silently skipped when the player already owns the blade). Safe to run again: it moves the old pickup.
    /// </summary>
    public static class StarterBladePlacer
    {
        const string PickupName = "StarterBlade_Pickup";

        [MenuItem("Dormant/Place Starter Blade")]
        static void PlaceFromMenu() => PlaceInOpenScene(save: true);

        public static void PlaceInOpenScene(bool save)
        {
            var scene = EditorSceneManager.GetActiveScene();
            foreach (var old in Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (old.name == PickupName) Object.DestroyImmediate(old.gameObject);

            Vector3 origin; Vector3 forward = Vector3.forward;
            var player = Object.FindAnyObjectByType<ThirdPersonController>();
            if (player != null) { origin = player.transform.position; forward = player.transform.forward; }
            else origin = new Vector3(0f, ForgottenShoreBuilder.Height(0f, -34f), -34f);   // shore spawn when the player is not in the scene
            forward.y = 0f;
            forward = forward.sqrMagnitude < 0.01f ? Vector3.forward : forward.normalized;

            Vector3 pos = origin + forward * 3.2f;
            Physics.SyncTransforms();
            if (Physics.Raycast(pos + Vector3.up * 4f, Vector3.down, out var hit, 12f)) pos.y = hit.point.y;
            pos.y += 1.0f;                                                                    // hovers at chest height, bobbing

            var go = new GameObject(PickupName);
            go.transform.position = pos;
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 1.4f;
            var pickup = go.AddComponent<ItemPickup>();
            pickup.Configure("starter_novice_blade_" + scene.name, ItemPickup.Kind.Memory, "novice_blade", 1);
            pickup.UseSwordLook();

            EditorSceneManager.MarkSceneDirty(scene);
            if (save) EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Dormant] Starter blade placed at {pos} in {scene.name}.");
        }
    }
}
