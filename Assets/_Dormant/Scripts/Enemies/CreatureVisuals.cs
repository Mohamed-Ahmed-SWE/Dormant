using Dormant.Combat;
using Dormant.World;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// Builds the three Nightmare creatures out of primitives (no model files needed) and wires an enemy together.
    /// Every moving part is a named pivot ("Body", "Head", "ArmL", "LegFL" ...) so CreatureAnimator can animate it.
    /// Works in the Editor (the level builder places them) and at runtime.
    /// </summary>
    public static class CreatureVisuals
    {
        public const string VisualName = "Visual";

        // -------------------------------------------------------------------------------------
        // Enemy assembly
        // -------------------------------------------------------------------------------------

        public static GameObject CreateEnemy(EnemyType type, EnemyRank rank, Vector3 position, float yaw, float patrolRadius, Transform parent)
        {
            var root = new GameObject((rank == EnemyRank.Awakened ? "Awakened " : "") + Nice(type));
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            float s = rank == EnemyRank.Awakened ? 1.22f : 1f;
            var cc = root.AddComponent<CharacterController>();
            switch (type)
            {
                case EnemyType.BellHound:         cc.height = 1.15f * s; cc.radius = 0.42f * s; break;
                case EnemyType.CarapaceScavenger: cc.height = 1.5f * s;  cc.radius = 0.62f * s; break;
                case EnemyType.PaleWarden:        cc.height = 2.3f * s;  cc.radius = 0.6f * s; break;
                case EnemyType.Fragment:          cc.height = 3.4f * s;  cc.radius = 1.6f * s; break;
                default:                         cc.height = 1.9f * s;  cc.radius = 0.38f * s; break;
            }
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.03f;

            root.AddComponent<Health>();
            root.AddComponent<SoulShardReward>();
            root.AddComponent<EnemyBrain>();
            var sp = root.AddComponent<EnemySpawnPoint>();
            sp.enemyType = type;
            sp.enemyRank = rank;
            sp.patrolRadius = patrolRadius;
            // EnemySpawnPoint.Awake already ran (on AddComponent) with its default type, so configure the brain again now
            root.GetComponent<EnemyBrain>().ConfigureFromSpawnPoint(type, rank, patrolRadius);

            Build(root.transform, type, rank);
            // the Pale Warden and the Fragment are rigged models with their own Animator and brain;
            // the others are primitives posed by CreatureAnimator
            if (type != EnemyType.PaleWarden && type != EnemyType.Fragment)
            {
                if (root.transform.Find(VisualName + "/CreatureModel") != null) root.AddComponent<ModelCreatureAnimator>();
                else root.AddComponent<CreatureAnimator>();
            }
            root.GetComponent<EnemyBrain>().RefreshVisualCache();
            if (type == EnemyType.PaleWarden)
            {
                var model = root.transform.Find(VisualName + "/PaleWardenModel");
                if (model != null) root.AddComponent<PaleWardenBrain>().Init(model);
            }
            if (type == EnemyType.Fragment)
            {
                var model = root.transform.Find(VisualName + "/FragmentModel");
                if (model != null) root.AddComponent<FragmentBrain>().Init(model);
            }
            return root;
        }

        static string Nice(EnemyType t)
        {
            switch (t)
            {
                case EnemyType.BellHound: return "Bell Hound";
                case EnemyType.CarapaceScavenger: return "Carapace Scavenger";
                case EnemyType.PaleWarden: return "Pale Warden";
                case EnemyType.Fragment: return "Fragment";
                default: return "Drowned Acolyte";
            }
        }

        public static Transform Build(Transform root, EnemyType type, EnemyRank rank)
        {
            var old = root.Find(VisualName);
            if (old != null) Kill(old.gameObject);

            var v = new GameObject(VisualName).transform;
            v.SetParent(root, false);
            bool awk = rank == EnemyRank.Awakened;
            if (type != EnemyType.PaleWarden && type != EnemyType.Fragment && TryModel(v, type, awk)) { if (awk) v.localScale = Vector3.one * 1.22f; return v; }
            switch (type)
            {
                case EnemyType.BellHound: Hound(v, awk); break;
                case EnemyType.CarapaceScavenger: Scavenger(v, awk); break;
                case EnemyType.PaleWarden: PaleWarden(v); break;
                case EnemyType.Fragment: Fragment(v); break;
                default: Acolyte(v, awk); break;
            }
            if (awk) v.localScale = Vector3.one * 1.22f;
            return v;
        }

        // -------------------------------------------------------------------------------------
        // Pale Warden: the rigged Blender model (Resources/Enemies/PaleWarden) with Idle/Walk/WindUp/Attack/Hit/Death
        // -------------------------------------------------------------------------------------

        /// <summary>Real rigged models (free CC0 Quaternius, built by Dormant/Setup Creature Models); falls back to the primitives if missing.</summary>
        /// <summary>When set (e.g. "MountainKing"), the next created creature uses Resources/Enemies/&lt;name&gt; as its model.</summary>
        public static string ModelOverride;

        static bool TryModel(Transform v, EnemyType type, bool awk)
        {
            bool custom = !string.IsNullOrEmpty(ModelOverride);
            string key = custom ? ModelOverride : type == EnemyType.BellHound ? "Hound" : type == EnemyType.CarapaceScavenger ? "Scavenger" : "Acolyte";
            var prefab = Resources.Load<GameObject>("Enemies/" + key);
            if (prefab == null) return false;
            var model = Object.Instantiate(prefab, v, false);
            model.name = "CreatureModel";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            // awakened ones are tinted a sickly red so the stronger variant reads at a glance (keeps each material's own colours)
            if (awk && !custom)
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.materials)
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(1f, 0.6f, 0.55f));
            return true;
        }

        public const string PaleWardenPrefab = "Enemies/PaleWarden";
        /// <summary>The model is authored 6.5 m tall; the Warden should stand ~1.5x the player (1.83 m) = ~2.75 m.</summary>
        public const float PaleWardenScale = 0.42f;

        static void PaleWarden(Transform v)
        {
            var prefab = Resources.Load<GameObject>(PaleWardenPrefab);
            if (prefab == null)
            {
                Debug.LogWarning("[CreatureVisuals] Missing Resources/" + PaleWardenPrefab + ", using a placeholder.");
                Scavenger(v, true);
                return;
            }
            var model = Object.Instantiate(prefab, v, false);
            model.name = "PaleWardenModel";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * PaleWardenScale;
        }

        // -------------------------------------------------------------------------------------
        // Fragment: the rigged Blender model (Resources/Enemies/Fragment), authored at boss size (~16 m to the back)
        // -------------------------------------------------------------------------------------

        public const string FragmentPrefab = "Enemies/Fragment";
        /// <summary>Authored ~16 m to the top of the back; as a mob it stands ~4.3 m (head ~5.5 m when it rears).</summary>
        public const float FragmentScale = 0.27f;

        static void Fragment(Transform v)
        {
            var prefab = Resources.Load<GameObject>(FragmentPrefab);
            if (prefab == null)
            {
                Debug.LogWarning("[CreatureVisuals] Missing Resources/" + FragmentPrefab + ", using a placeholder.");
                Scavenger(v, true);
                return;
            }
            var model = Object.Instantiate(prefab, v, false);
            model.name = "FragmentModel";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * FragmentScale;
        }

        // -------------------------------------------------------------------------------------
        // Drowned Acolyte: a hooded, waterlogged cultist with a bell at the hip
        // -------------------------------------------------------------------------------------

        static void Acolyte(Transform v, bool awk)
        {
            var robe = Mat("Acolyte_Robe", new Color(0.22f, 0.32f, 0.34f), 0.30f, 0f, null);
            var dark = Mat("Acolyte_Hood", new Color(0.10f, 0.15f, 0.17f), 0.20f, 0f, null);
            var skin = Mat("Acolyte_Skin", new Color(0.62f, 0.72f, 0.70f), 0.55f, 0f, null);
            var eye = Mat("Acolyte_Eyes", Color.black, 0f, 0f, awk ? new Color(3f, 0.7f, 0.25f) : new Color(0.35f, 2.6f, 2.3f));
            var gold = Mat("Bell_Gold", new Color(0.62f, 0.47f, 0.17f), 0.75f, 0.9f, null);
            var rope = Mat("Acolyte_Rope", new Color(0.30f, 0.24f, 0.15f), 0.1f, 0f, null);

            var body = Pivot(v, "Body", Vector3.zero);
            Prim(PrimitiveType.Cylinder, body, "RobeLower", new Vector3(0f, 0.52f, 0f), new Vector3(0.95f, 0.52f, 0.95f), robe);
            Prim(PrimitiveType.Cylinder, body, "Hem", new Vector3(0f, 0.05f, 0f), new Vector3(1.12f, 0.05f, 1.12f), dark);
            Prim(PrimitiveType.Capsule, body, "Torso", new Vector3(0f, 1.28f, 0f), new Vector3(0.60f, 0.42f, 0.44f), robe);
            Prim(PrimitiveType.Cylinder, body, "Rope", new Vector3(0f, 1.0f, 0f), new Vector3(0.62f, 0.03f, 0.50f), rope);

            var head = Pivot(body, "Head", new Vector3(0f, 1.70f, 0.02f));
            Prim(PrimitiveType.Sphere, head, "HoodShell", Vector3.zero, new Vector3(0.42f, 0.48f, 0.44f), dark);
            Prim(PrimitiveType.Sphere, head, "Face", new Vector3(0f, -0.03f, 0.10f), new Vector3(0.27f, 0.31f, 0.21f), skin);
            Prim(PrimitiveType.Sphere, head, "EyeL", new Vector3(-0.07f, 0.02f, 0.2f), new Vector3(0.065f, 0.04f, 0.03f), eye);
            Prim(PrimitiveType.Sphere, head, "EyeR", new Vector3(0.07f, 0.02f, 0.2f), new Vector3(0.065f, 0.04f, 0.03f), eye);

            for (int side = -1; side <= 1; side += 2)
            {
                var arm = Pivot(body, side < 0 ? "ArmL" : "ArmR", new Vector3(0.36f * side, 1.50f, 0f));
                arm.localEulerAngles = new Vector3(-22f, 0f, 7f * side);
                Prim(PrimitiveType.Capsule, arm, "Sleeve", new Vector3(0f, -0.32f, 0f), new Vector3(0.14f, 0.34f, 0.14f), robe);
                Prim(PrimitiveType.Sphere, arm, "Hand", new Vector3(0f, -0.72f, 0.02f), new Vector3(0.12f, 0.17f, 0.10f), skin);
            }

            Prim(PrimitiveType.Sphere, body, "Bell", new Vector3(0.30f, 0.93f, 0.2f), new Vector3(0.21f, 0.23f, 0.21f), gold);
            Prim(PrimitiveType.Sphere, body, "Clapper", new Vector3(0.30f, 0.79f, 0.2f), new Vector3(0.07f, 0.07f, 0.07f), gold);
        }

        // -------------------------------------------------------------------------------------
        // Bell Hound: gaunt hound with a corroded bell collar
        // -------------------------------------------------------------------------------------

        static void Hound(Transform v, bool awk)
        {
            var fur = Mat("Hound_Hide", new Color(0.26f, 0.24f, 0.30f), 0.25f, 0f, null);
            var bone = Mat("Hound_Bone", new Color(0.62f, 0.60f, 0.52f), 0.3f, 0f, null);
            var eye = Mat("Hound_Eyes", Color.black, 0f, 0f, awk ? new Color(3.2f, 0.4f, 0.25f) : new Color(3f, 1.6f, 0.3f));
            var gold = Mat("Bell_Gold", new Color(0.62f, 0.47f, 0.17f), 0.75f, 0.9f, null);

            var body = Pivot(v, "Body", Vector3.zero);
            Prim(PrimitiveType.Capsule, body, "Torso", new Vector3(0f, 0.72f, 0f), new Vector3(0.46f, 0.55f, 0.46f), fur, new Vector3(90f, 0f, 0f));
            Prim(PrimitiveType.Sphere, body, "Chest", new Vector3(0f, 0.76f, 0.38f), new Vector3(0.54f, 0.58f, 0.5f), fur);
            Prim(PrimitiveType.Sphere, body, "Haunch", new Vector3(0f, 0.74f, -0.4f), new Vector3(0.5f, 0.52f, 0.5f), fur);
            for (int i = 0; i < 5; i++)    // bony ridge along the spine
                Prim(PrimitiveType.Cube, body, "Spine" + i, new Vector3(0f, 1.02f, -0.3f + i * 0.18f), new Vector3(0.05f, 0.13f, 0.06f), bone, new Vector3(25f, 0f, 0f));

            var head = Pivot(body, "Head", new Vector3(0f, 0.92f, 0.70f));
            Prim(PrimitiveType.Sphere, head, "Skull", Vector3.zero, new Vector3(0.32f, 0.30f, 0.36f), fur);
            Prim(PrimitiveType.Cube, head, "Snout", new Vector3(0f, -0.05f, 0.22f), new Vector3(0.15f, 0.13f, 0.28f), fur);
            Prim(PrimitiveType.Cube, head, "Jaw", new Vector3(0f, -0.13f, 0.20f), new Vector3(0.12f, 0.04f, 0.24f), bone);
            Prim(PrimitiveType.Sphere, head, "EyeL", new Vector3(-0.09f, 0.05f, 0.14f), new Vector3(0.06f, 0.04f, 0.04f), eye);
            Prim(PrimitiveType.Sphere, head, "EyeR", new Vector3(0.09f, 0.05f, 0.14f), new Vector3(0.06f, 0.04f, 0.04f), eye);
            Prim(PrimitiveType.Cube, head, "EarL", new Vector3(-0.1f, 0.17f, -0.05f), new Vector3(0.07f, 0.17f, 0.05f), fur, new Vector3(0f, 0f, 14f));
            Prim(PrimitiveType.Cube, head, "EarR", new Vector3(0.1f, 0.17f, -0.05f), new Vector3(0.07f, 0.17f, 0.05f), fur, new Vector3(0f, 0f, -14f));

            Prim(PrimitiveType.Cylinder, body, "Collar", new Vector3(0f, 0.74f, 0.56f), new Vector3(0.40f, 0.04f, 0.40f), bone, new Vector3(75f, 0f, 0f));
            Prim(PrimitiveType.Sphere, body, "Bell", new Vector3(0f, 0.55f, 0.66f), new Vector3(0.17f, 0.19f, 0.17f), gold);

            string[] names = { "LegFL", "LegFR", "LegBL", "LegBR" };
            for (int i = 0; i < 4; i++)
            {
                float sx = (i % 2 == 0) ? -1f : 1f, sz = i < 2 ? 0.36f : -0.4f;
                var leg = Pivot(body, names[i], new Vector3(0.2f * sx, 0.62f, sz));
                Prim(PrimitiveType.Capsule, leg, "Limb", new Vector3(0f, -0.28f, 0f), new Vector3(0.11f, 0.30f, 0.11f), fur);
                Prim(PrimitiveType.Sphere, leg, "Paw", new Vector3(0f, -0.58f, 0.04f), new Vector3(0.13f, 0.08f, 0.19f), bone);
            }

            var tail = Pivot(body, "Tail", new Vector3(0f, 0.86f, -0.62f));
            Prim(PrimitiveType.Capsule, tail, "TailBone", new Vector3(0f, 0f, -0.22f), new Vector3(0.07f, 0.24f, 0.07f), fur, new Vector3(90f, 0f, 0f));
        }

        // -------------------------------------------------------------------------------------
        // Carapace Scavenger: armoured crab-like carrion eater
        // -------------------------------------------------------------------------------------

        static void Scavenger(Transform v, bool awk)
        {
            var shell = Mat("Scav_Shell", new Color(0.38f, 0.19f, 0.08f), 0.50f, 0.30f, null);
            var shell2 = Mat("Scav_ShellTop", new Color(0.70f, 0.34f, 0.10f), 0.55f, 0.35f, new Color(0.10f, 0.025f, 0.006f));
            var belly = Mat("Scav_Belly", new Color(0.25f, 0.16f, 0.11f), 0.20f, 0f, null);
            var eye = Mat("Scav_Eyes", Color.black, 0f, 0f, awk ? new Color(3.2f, 0.3f, 0.15f) : new Color(2.8f, 0.75f, 0.18f));
            var claw = Mat("Scav_Claw", new Color(0.34f, 0.23f, 0.15f), 0.35f, 0.1f, null);

            var body = Pivot(v, "Body", Vector3.zero);
            Prim(PrimitiveType.Sphere, body, "Belly", new Vector3(0f, 0.45f, 0.05f), new Vector3(1.3f, 0.4f, 1.1f), belly);
            Prim(PrimitiveType.Sphere, body, "Shell", new Vector3(0f, 0.65f, 0f), new Vector3(1.5f, 0.75f, 1.25f), shell);
            Prim(PrimitiveType.Sphere, body, "ShellTop", new Vector3(0f, 0.88f, -0.05f), new Vector3(1.0f, 0.4f, 0.85f), shell2);
            for (int i = 0; i < 5; i++)
                Prim(PrimitiveType.Cube, body, "Spike" + i, new Vector3(0f, 1.05f, -0.38f + i * 0.19f), new Vector3(0.13f, 0.26f, 0.13f), claw, new Vector3(0f, 45f, 0f));

            var head = Pivot(body, "Head", new Vector3(0f, 0.55f, 0.62f));
            Prim(PrimitiveType.Sphere, head, "Face", Vector3.zero, new Vector3(0.5f, 0.34f, 0.4f), belly);
            Prim(PrimitiveType.Cube, head, "MandL", new Vector3(-0.1f, -0.07f, 0.2f), new Vector3(0.06f, 0.06f, 0.22f), claw, new Vector3(0f, 12f, 0f));
            Prim(PrimitiveType.Cube, head, "MandR", new Vector3(0.1f, -0.07f, 0.2f), new Vector3(0.06f, 0.06f, 0.22f), claw, new Vector3(0f, -12f, 0f));
            for (int side = -1; side <= 1; side += 2)
            {
                var stalk = Pivot(head, side < 0 ? "StalkL" : "StalkR", new Vector3(0.13f * side, 0.1f, 0.12f));
                Prim(PrimitiveType.Capsule, stalk, "StalkBone", new Vector3(0f, 0.1f, 0f), new Vector3(0.05f, 0.1f, 0.05f), belly);
                Prim(PrimitiveType.Sphere, stalk, "EyeBall", new Vector3(0f, 0.22f, 0.01f), new Vector3(0.1f, 0.1f, 0.1f), eye);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                var c = Pivot(body, side < 0 ? "ClawL" : "ClawR", new Vector3(0.62f * side, 0.58f, 0.45f));
                Prim(PrimitiveType.Capsule, c, "ClawArm", new Vector3(0.06f * side, 0f, 0.3f), new Vector3(0.12f, 0.3f, 0.12f), claw, new Vector3(90f, 0f, 0f));
                Prim(PrimitiveType.Cube, c, "PincerTop", new Vector3(0.06f * side, 0.06f, 0.66f), new Vector3(0.2f, 0.1f, 0.32f), claw);
                Prim(PrimitiveType.Cube, c, "PincerBottom", new Vector3(0.06f * side, -0.06f, 0.64f), new Vector3(0.16f, 0.07f, 0.28f), claw);
            }

            float[] zs = { -0.4f, 0f, 0.4f };
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 3; i++)
                {
                    var leg = Pivot(body, "Leg" + (side < 0 ? "L" : "R") + i, new Vector3(0.7f * side, 0.52f, zs[i]));
                    Prim(PrimitiveType.Capsule, leg, "Limb", new Vector3(0.24f * side, -0.2f, 0f), new Vector3(0.08f, 0.3f, 0.08f), claw, new Vector3(0f, 0f, 55f * side));
                }
        }

        // -------------------------------------------------------------------------------------
        // Helpers
        // -------------------------------------------------------------------------------------

        static Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static Transform Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Kill(col);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localScale = scale;
            t.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return t;
        }

        static Material Mat(string name, Color color, float smooth, float metal, Color? emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }

        static void Kill(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }
}
