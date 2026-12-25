using Dormant.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.World
{
    /// <summary>
    /// Spawns a pack of Fragments (regular mobs) around this object when the level starts.
    /// Put it on an empty GameObject in open ground: they need roughly a 10 m clear circle (each one is ~4.3 m tall
    /// and its blade reaches ~9 m). Fragments of a group alert each other and take turns attacking.
    /// </summary>
    public class FragmentGroup : MonoBehaviour
    {
        [Range(1, 5)] public int count = 3;
        [Tooltip("Distance between the Fragments of the pack, in metres.")]
        [Min(3f)] public float spacing = 5.5f;
        [Tooltip("Make the first one an Awakened Fragment (bigger, double health and damage, still capped at 2 per hit).")]
        public bool awakenedLeader;

        bool _spawned;

        void Start() => SpawnPack();

        public void SpawnPack()
        {
            if (_spawned) return;
            _spawned = true;
            FragmentSpawns.SpawnPack(transform.position, count, spacing, awakenedLeader, transform);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.6f, 0.9f, 1f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, spacing + 3f);
            for (int i = 0; i < count; i++) Gizmos.DrawWireSphere(FragmentSpawns.Slot(transform.position, i, count, spacing), 1.1f);
        }
    }

    /// <summary>
    /// Default Fragment packs for the Snowy Mountains, placed at runtime so the map scene stays untouched
    /// (same idea as PaleWardenSpawns). Skipped if the scene already contains a FragmentGroup.
    /// Positions are world (x, z); each Fragment is dropped onto the ground with a raycast.
    /// </summary>
    public static class FragmentSpawns
    {
        // checked open ground (flat to ~1 m over a 9 m radius, nothing but terrain within 8 m)
        static readonly Vector4[] Packs =      // x, z, count, awakened leader (1/0)
        {
            new Vector4(64f, -122f, 3f, 0f),    // side area: the frozen camp east of the old caravan camp (story SQ6)
        };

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

        /// <summary>Spawns the default packs once (the story calls this when the side areas open).</summary>
        public static void SpawnDefaults(Scene scene)
        {
            if (GameObject.Find("FragmentPacks") != null) return;
            foreach (var g in Object.FindObjectsByType<FragmentGroup>(FindObjectsInactive.Include))
                if (g.gameObject.scene == scene) return;                    // the map places its own packs

            var parent = new GameObject("FragmentPacks").transform;
            SceneManager.MoveGameObjectToScene(parent.gameObject, scene);
            foreach (var p in Packs)
                SpawnPack(new Vector3(p.x, 0f, p.y), Mathf.RoundToInt(p.z), 5.5f, p.w > 0.5f, parent);
        }

        public static Vector3 Slot(Vector3 centre, int i, int count, float spacing)
        {
            if (count <= 1) return centre;
            float r = spacing / (2f * Mathf.Sin(Mathf.PI / count));
            float a = i * Mathf.PI * 2f / count + 0.4f;
            return centre + new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
        }

        public static void SpawnPack(Vector3 centre, int count, float spacing, bool awakenedLeader, Transform parent)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 pos = Slot(centre, i, count, spacing);
                if (Physics.Raycast(pos + Vector3.up * 60f, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore))
                    pos = hit.point;
                float yaw = Random.Range(0f, 360f);
                var rank = awakenedLeader && i == 0 ? EnemyRank.Awakened : EnemyRank.Normal;
                CreatureVisuals.CreateEnemy(EnemyType.Fragment, rank, pos, yaw, 0f, parent);
            }
        }
    }
}
