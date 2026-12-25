using Dormant.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.World
{
    /// <summary>
    /// Places Pale Wardens (regular giant mobs) in the Snowy Mountains at runtime, so the map scene stays untouched.
    /// Points are offsets from the level's PlayerSpawn; each is dropped onto the ground with a raycast.
    /// To place one by hand instead: CreatureVisuals.CreateEnemy(EnemyType.PaleWarden, ...) or add more offsets here.
    /// </summary>
    public static class PaleWardenSpawns
    {
        // (x, z) offsets from PlayerSpawn. The first is on open snow right of the path to the Caravan Camp
        // (checked: 8 m clear of wagons/props, so its 1.35 m-wide body doesn't snag).
        static readonly Vector3[] Offsets =
        {
            new Vector3(-64f, 0f, 20f),     // side area: the hollow by the abandoned camp west (story SQ7)
        };
        const float PatrolRadius = 6f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != NightmareTracker.NightmareScene) return;
            if (Dormant.Story.StoryDirector.WantsStory(scene)) return;      // the story opens the side areas itself (SpawnDefaults)
            SpawnDefaults(scene);
        }

        /// <summary>Places the Wardens once (the story calls this when the side areas open).</summary>
        public static void SpawnDefaults(Scene scene)
        {
            if (GameObject.Find("PaleWardens") != null) return;

            var spawn = GameObject.Find("PlayerSpawn");
            Vector3 origin = spawn != null ? spawn.transform.position : new Vector3(0f, 0f, -94f);
            var parent = new GameObject("PaleWardens").transform;

            foreach (var off in Offsets)
            {
                Vector3 pos = origin + new Vector3(off.x, 0f, off.z);
                if (Physics.Raycast(pos + Vector3.up * 40f, Vector3.down, out var hit, 120f, ~0, QueryTriggerInteraction.Ignore))
                    pos = hit.point;
                Vector3 look = origin - pos; look.y = 0f;
                float yaw = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look).eulerAngles.y : 180f;
                CreatureVisuals.CreateEnemy(EnemyType.PaleWarden, EnemyRank.Normal, pos, yaw, PatrolRadius, parent);
            }
        }
    }
}
