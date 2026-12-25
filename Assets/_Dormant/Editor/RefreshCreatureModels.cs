using Dormant.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Scenes built before the real creature models existed (Dark City) carry the old primitive visuals baked into their enemies.
    /// Menu: Dormant > Refresh Creature Models In Scene rebuilds every enemy's look with the current models (Wolf / Skeleton / Slime) and saves the scene.
    /// </summary>
    public static class RefreshCreatureModels
    {
        [MenuItem("Dormant/Refresh Creature Models In Scene")]
        public static void Run()
        {
            int n = 0;
            foreach (var sp in Object.FindObjectsByType<EnemySpawnPoint>(FindObjectsInactive.Include))
            {
                var root = sp.transform;
                if (sp.enemyType == EnemyType.PaleWarden || sp.enemyType == EnemyType.Fragment) continue;
                var oldAnim = root.GetComponent<CreatureAnimator>(); if (oldAnim != null) Object.DestroyImmediate(oldAnim);
                var oldModelAnim = root.GetComponent<ModelCreatureAnimator>(); if (oldModelAnim != null) Object.DestroyImmediate(oldModelAnim);
                CreatureVisuals.Build(root, sp.enemyType, sp.enemyRank);
                if (root.Find(CreatureVisuals.VisualName + "/CreatureModel") != null) root.gameObject.AddComponent<ModelCreatureAnimator>();
                else root.gameObject.AddComponent<CreatureAnimator>();
                var brain = root.GetComponent<EnemyBrain>(); if (brain != null) brain.RefreshVisualCache();
                EditorUtility.SetDirty(root.gameObject); n++;
            }
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.LogError("[RefreshCreatureModels] rebuilt " + n + " enemies");   // LogError so the bridge reports it
        }
    }
}
