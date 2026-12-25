using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.EditorTools
{
    public static class SceneExitPlacer
    {
        const string Chapel = "DrownedChapel";
        const string Shore = "ForgottenShore";

        [MenuItem("Dormant/Place Story Scene Exit")]
        public static void PlaceInOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name == Chapel)
            {
                Place("SceneExit_ToForgottenShore", new Vector3(0f, 0.1f, 112f), new Vector3(12f, 4f, 5f),
                    Shore, false, "The tide carries you toward the Forgotten Shore.");
            }
            else if (scene.name == Shore)
            {
                float y = ForgottenShoreBuilder.Height(0f, 183f);
                Place("SceneExit_EndOfNightmare", new Vector3(0f, y + 1f, 183f), new Vector3(14f, 5f, 12f),
                    "", true, "To be continued - the Dark City");
            }
            else
            {
                Debug.LogWarning($"[Dormant] Open {Chapel} or {Shore} before placing a story exit.");
                return;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void Place(string name, Vector3 position, Vector3 size, string target, bool endCard, string message)
        {
            var go = GameObject.Find(name);
            if (go == null) go = new GameObject(name);
            go.transform.SetPositionAndRotation(position, Quaternion.identity);
            var box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;

            var exit = go.GetComponent<SceneExit>();
            if (exit == null) exit = go.AddComponent<SceneExit>();
            exit.Configure(target, endCard, message);
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(exit);
        }
    }
}
