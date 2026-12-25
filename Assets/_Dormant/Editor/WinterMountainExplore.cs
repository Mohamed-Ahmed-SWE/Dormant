using Dormant.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Dormant > Winter Mountain > Explore Map (no story): plays the Winter Mountain map as the normal game after the
    /// First Nightmare, so the story (caravan march, cutscenes) does not start and the map can be walked freely.
    /// It only starts a temporary session (slot -1, never saved) that says the First Nightmare is cleared; it changes no
    /// story, gameplay or save code. Pressing the normal Play button still plays the story as before.
    /// </summary>
    [InitializeOnLoad]
    public static class WinterMountainExplore
    {
        const string Key = "Dormant.WinterMountain.ExploreNoStory";
        const string ScenePath = "Assets/_Dormant/Scenes/WinterMountain.unity";

        static WinterMountainExplore()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("Dormant/Winter Mountain/Explore Map (no story)")]
        static void Explore()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Explore] Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Dormant/Winter Mountain/Explore Map (no story)", true)]
        static bool ExploreValid() => !EditorApplication.isPlaying;

        static void OnPlayMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                // domain reload is off in this project, so this static session is what the scene sees when it loads:
                // StoryDirector.WantsStory() is false once the First Nightmare counts as cleared
                GameSession.Begin(new SaveData { slot = -1, playerName = "Explorer", firstNightmareCleared = true });
                Debug.Log("[Explore] Winter Mountain without the story: temporary session, nothing is saved.");
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                GameSession.End();                      // the next normal Play starts with no session again: the story plays
                SessionState.EraseBool(Key);
            }
        }
    }
}
