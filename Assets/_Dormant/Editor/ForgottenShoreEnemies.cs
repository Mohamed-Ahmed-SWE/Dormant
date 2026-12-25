using Dormant.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Places the Nightmare creatures along the Forgotten Shore route: beach -> cliff gate -> canyon -> castle hill.
    /// Menu: Dormant > Add Enemies To Forgotten Shore (safe to repeat, it replaces the previous "Enemies" group).
    /// Also called by Build Forgotten Shore.
    /// </summary>
    public static class ForgottenShoreEnemies
    {
        const string ScenePath = "Assets/_Dormant/Scenes/ForgottenShore.unity";

        struct Spot
        {
            public EnemyType Type; public EnemyRank Rank; public float X, Z, Yaw, Patrol;
            public Spot(EnemyType t, EnemyRank r, float x, float z, float yaw, float patrol) { Type = t; Rank = r; X = x; Z = z; Yaw = yaw; Patrol = patrol; }
        }

        const EnemyRank N = EnemyRank.Normal, A = EnemyRank.Awakened;
        const EnemyType Ac = EnemyType.DrownedAcolyte, Hd = EnemyType.BellHound, Sc = EnemyType.CarapaceScavenger;

        static readonly Spot[] Spots =
        {
            // black-sand beach: slow drowned cultists and carrion crabs, the player spawns at z = -34
            new Spot(Ac, N, -16f, -8f, 150f, 5f),
            new Spot(Ac, N,  17f,  4f, 200f, 5f),
            new Spot(Sc, N, -30f, 12f, 120f, 3f),
            new Spot(Sc, N,  28f, 20f, 240f, 3f),
            // approach to the cliff gate (z = 44)
            new Spot(Ac, N,  -9f, 34f, 180f, 2f),
            new Spot(Ac, N,   9f, 36f, 180f, 2f),
            // canyon: hounds hunt in the narrow part
            new Spot(Hd, N,  -2f, 66f, 180f, 6f),
            new Spot(Hd, N,   3f, 82f, 180f, 6f),
            new Spot(Sc, A,   0f, 102f, 180f, 2f),
            // castle hill
            new Spot(Hd, N,  -8f, 128f, 180f, 8f),
            new Spot(Ac, A,  -9f, 148f, 180f, 2f),
            new Spot(Ac, A,   9f, 148f, 180f, 2f),
        };

        [MenuItem("Dormant/Add Enemies To Forgotten Shore")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.isPlaying = false;
                EditorUtility.DisplayDialog("Enemies", "The game was running, so I stopped it. Choose the menu again.", "OK");
                return;
            }
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            PlaceInOpenScene();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            DevFlags.Info("Enemies", $"Placed {Spots.Length} creatures on the Forgotten Shore. Press Play.");
        }

        public static void PlaceInOpenScene()
        {
            var old = GameObject.Find("Enemies");
            if (old != null) Object.DestroyImmediate(old);

            var group = new GameObject("Enemies").transform;
            Physics.SyncTransforms();
            foreach (var s in Spots)
            {
                FindFreeSpot(s.X, s.Z, out float x, out float z);
                float y = ForgottenShoreBuilder.Height(x, z) + 0.35f;   // gravity drops them onto the terrain on the first frames
                CreatureVisuals.CreateEnemy(s.Type, s.Rank, new Vector3(x, y, z), s.Yaw, s.Patrol, group);
                Physics.SyncTransforms();
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        /// <summary>Moves the spawn outwards in rings until nothing but the terrain is within 1.3 m and the ground is gentle (no creature starts inside a rock, coral or pillar).</summary>
        static void FindFreeSpot(float x, float z, out float fx, out float fz)
        {
            for (int ring = 0; ring <= 5; ring++)
            {
                int steps = ring == 0 ? 1 : 10;
                for (int k = 0; k < steps; k++)
                {
                    float a = k / (float)steps * Mathf.PI * 2f;
                    float cx = x + Mathf.Cos(a) * ring * 1.8f;
                    float cz = z + Mathf.Sin(a) * ring * 1.8f;
                    if (IsFree(cx, cz)) { fx = cx; fz = cz; return; }
                }
            }
            fx = x; fz = z;
        }

        static bool IsFree(float x, float z)
        {
            float h = ForgottenShoreBuilder.Height(x, z);
            const float d = 1.5f;
            float slope = Mathf.Max(
                Mathf.Abs(ForgottenShoreBuilder.Height(x + d, z) - h), Mathf.Abs(ForgottenShoreBuilder.Height(x - d, z) - h),
                Mathf.Abs(ForgottenShoreBuilder.Height(x, z + d) - h), Mathf.Abs(ForgottenShoreBuilder.Height(x, z - d) - h));
            if (slope > 1.0f) return false;

            var hits = Physics.OverlapCapsule(new Vector3(x, h + 0.7f, z), new Vector3(x, h + 1.7f, z), 1.3f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var c in hits)
                if (!(c is TerrainCollider)) return false;
            return true;
        }
    }
}
