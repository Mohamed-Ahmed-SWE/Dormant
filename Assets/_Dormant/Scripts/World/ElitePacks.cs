using Dormant.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.World
{
    /// <summary>
    /// The strong creatures of the later chapters: a Pale Warden on the Forgotten Shore, Pale Wardens and Fragments in the Dark City.
    /// They stand off the main road, so a new player can walk past them and a strong one gets a real fight. Built at runtime like
    /// PaleWardenSpawns, so the map scenes stay untouched; each one is dropped onto the ground with a raycast.
    /// </summary>
    public static class ElitePacks
    {
        struct Spot { public string scene; public EnemyType type; public float x, z, yaw, fromY; public Spot(string s, EnemyType t, float x, float z, float yaw, float fromY) { scene = s; type = t; this.x = x; this.z = z; this.yaw = yaw; this.fromY = fromY; } }
        static readonly Spot[] Spots =
        {
            new Spot("ForgottenShore", EnemyType.PaleWarden, 56f, 10f, 235f, 60f),
            new Spot("DarkCity", EnemyType.PaleWarden, 26f, 138f, 230f, 3f),
            new Spot("DarkCity", EnemyType.Fragment, -30f, 134f, 120f, 3f),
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
            if (GameObject.Find("ElitePacks") != null) return;
            Transform parent = null;
            foreach (var s in Spots)
            {
                if (s.scene != scene.name) continue;
                if (parent == null) parent = new GameObject("ElitePacks").transform;
                if (!Physics.Raycast(new Vector3(s.x, s.fromY, s.z), Vector3.down, out var hit, 150f, ~0, QueryTriggerInteraction.Ignore)) continue;
                CreatureVisuals.CreateEnemy(s.type, EnemyRank.Normal, hit.point, s.yaw, 5f, parent);
            }
        }
    }
}
