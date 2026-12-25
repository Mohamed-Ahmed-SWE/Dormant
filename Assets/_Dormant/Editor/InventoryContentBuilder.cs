using System.Collections.Generic;
using System.IO;
using Dormant.Items;
using Dormant.Player;
using Dormant.UI;
using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Add Inventory + Status Content.
    /// - Creates the starter Memory / consumable / Echo assets (only if missing, so your edits are kept)
    /// - Creates Resources/ItemDatabase.asset listing every item asset found under Assets/_Dormant/Data
    /// - Adds PlayerInventory to the Player prefab
    /// - Adds Hotbar, Inventory and Status UI to the Drowned Chapel's _Systems
    /// - Places Memory pickups along the three routes (rebuilds the "Pickups" group each run)
    /// </summary>
    public static class InventoryContentBuilder
    {
        const string DataDir = "Assets/_Dormant/Data";
        const string MemDir = DataDir + "/Memories";
        const string ConDir = DataDir + "/Consumables";
        const string EchoDir = DataDir + "/Echoes";
        const string ResDir = DataDir + "/Resources";
        const string GunDir = ResDir + "/Guns";
        const string DbPath = ResDir + "/ItemDatabase.asset";
        const string ChapelPath = "Assets/_Dormant/Scenes/DrownedChapel.unity";
        const string PlayerVariant = "Assets/_Dormant/Prefabs/Player.prefab";

        /// <summary>Creates any missing item assets (for example the Ashen Pistol) and refreshes the item database. Safe to run any time.</summary>
        [MenuItem("Dormant/Refresh Item Assets")]
        public static void RefreshItems()
        {
            CreateItems();
            Debug.Log("[Dormant] Item assets refreshed (Ashen Pistol included).");
        }

        [MenuItem("Dormant/Add Inventory + Status Content")]
        public static void Run()
        {
            if (SceneManager.GetActiveScene().path != ChapelPath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ChapelPath);
            }
            ApplyToOpenChapel();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Debug.Log("[Dormant] Inventory, hotbar and status runes added to the Drowned Chapel.");
        }

        /// <summary>Also called by Week1SceneBuilder after it builds the chapel.</summary>
        public static void ApplyToOpenChapel()
        {
            CreateItems();
            AddInventoryToPlayerPrefab();
            AddUI();
            PlacePickups();
            SetupCampfiresAndRewards();
        }

        // ---------------------------------------------------------------------
        // Item assets
        // ---------------------------------------------------------------------

        static void CreateItems()
        {
            foreach (var dir in new[] { DataDir, MemDir, ConDir, EchoDir, ResDir, GunDir }) EnsureFolder(dir);

            Memory("novice_blade", "Novice's Blade", MemoryType.Weapon, 1, 0, 0, 0f, ToolEffect.None,
                "A plain blade handed to those who enter the Chapel. It has known no battle, and remembers nothing.");

            Memory("lantern_drowned", "Lantern of the Drowned", MemoryType.Tool, 2, 0, 0, 0f, ToolEffect.Lantern,
                "A lantern that burns beneath black water. Its pale light pushes the dark back a few steps.",
                ("Undying Wick", "Water cannot put this light out."));

            Memory("ashen_pistol", "Ashen Pistol", MemoryType.Tool, 2, 0, 0, 0f, ToolEffect.Gun,
                "A pistol of grey ash and old iron. It fires what remains of the dead, so the dead never stop paying for it.",
                ("Soulbound Rounds", "Each bullet is a sliver of your own essence."));
            Memory("revolver", "Rustbound Revolver", MemoryType.Tool, 2, 0, 0, 0f, ToolEffect.Gun, "A six-shot hand cannon with a heavy cylinder.");
            Memory("machine_pistol", "Ashen Machine Pistol", MemoryType.Tool, 2, 0, 0, 0f, ToolEffect.Gun, "A compact automatic weapon built for close-range pressure.");
            Memory("shotgun", "Bonebreak Shotgun", MemoryType.Tool, 3, 0, 0, 0f, ToolEffect.Gun, "A short, brutal scattergun that loses force over distance.");
            Memory("scoped_rifle", "Tideglass Rifle", MemoryType.Tool, 3, 0, 0, 0f, ToolEffect.Gun, "A steady rifle with a clear, narrow scope.");
            Memory("sniper", "Deepwatch Sniper", MemoryType.Tool, 4, 0, 0, 0f, ToolEffect.Gun, "A long rifle made for patient shots across open ground.");
            Memory("knife", "Rustwake Knife", MemoryType.Weapon, 1, 0, 0, 0f, ToolEffect.None, "A close-combat blade carried as a separate duel weapon.");

            Memory("ashen_sword", "Ashen Sword", MemoryType.Weapon, 2, 0, 0, 0f, ToolEffect.None,
                "A duelist's blade of darkened iron. Issued only for formal combat.");

            Memory("shield", "Duelist's Shield", MemoryType.Armor, 2, 0, 0, 0f, ToolEffect.None,
                "A compact shield that catches blows from the front.");

            Memory("templar_sword", "Drowned Templar's Sword", MemoryType.Weapon, 3, 5, 0, 0.1f, ToolEffect.None,
                "The sword of a templar who held the chapel gate until the tide rose over him.",
                ("Tide-Tempered", "Each strike draws 10% more essence."));

            Memory("acolyte_shroud", "Acolyte's Shroud", MemoryType.Armor, 2, 0, 1, 0f, ToolEffect.None,
                "Grey cloth worn by the chapel's acolytes. It smells of incense and seawater.",
                ("Quiet Step", "Footsteps in this shroud make no sound."));

            Memory("ember_charm", "Ember Charm", MemoryType.Charm, 1, 0, 0, 0.25f, ToolEffect.None,
                "A coal that never cools, hung on a cord. It warms the soul as much as the hand.",
                ("Kindling", "Hits gather 25% more essence."));

            // stat requirements (only filled in when a Memory has none, so designer edits are kept)
            Require("novice_blade", (StatType.Strength, 4));
            Require("lantern_drowned", (StatType.Perception, 4));
            Require("ashen_pistol", (StatType.Perception, 4));
            Require("revolver", (StatType.Perception, 5));
            Require("machine_pistol", (StatType.Perception, 5));
            Require("shotgun", (StatType.Strength, 6));
            Require("scoped_rifle", (StatType.Perception, 7));
            Require("sniper", (StatType.Perception, 9));
            Require("knife", (StatType.Dexterity, 4));
            Require("ashen_sword", (StatType.Strength, 4));
            Require("shield", (StatType.Vitality, 4));
            Require("templar_sword", (StatType.Strength, 9), (StatType.Dexterity, 6));
            Require("acolyte_shroud", (StatType.Vitality, 5));
            Require("ember_charm", (StatType.Spirit, 7));

            var draught = GetOrCreate<ConsumableDefinition>($"{ConDir}/healing_draught.asset", out bool newDraught);
            if (newDraught)
            {
                draught.id = "healing_draught";
                draught.displayName = "Healing Draught";
                draught.description = "Bitter water from the chapel well, blessed by someone long dead.";
                draught.maxStack = 5;
                draught.effect = ConsumableEffect.Heal;
                draught.amount = 2;
                EditorUtility.SetDirty(draught);
            }

            var hound = GetOrCreate<EchoDefinition>($"{EchoDir}/echo_bell_hound.asset", out bool newHound);
            if (newHound)
            {
                hound.id = "echo_bell_hound";
                hound.displayName = "Bell Hound";
                hound.rank = Rank.Dormant;
                hound.creatureClass = "Beast";
                hound.description = "A hound that hunted by the sound of the chapel bells. It still flinches when they ring.";
                EditorUtility.SetDirty(hound);
            }

            CreateGunDefinitions();          // before the database is listed, so the new guns are in it
            AssetDatabase.SaveAssets();

            // database = every item asset under Data
            var db = GetOrCreate<ItemDatabase>(DbPath, out _);
            db.memories = FindAll<MemoryDefinition>();
            db.consumables = FindAll<ConsumableDefinition>();
            db.echoes = FindAll<EchoDefinition>();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }

        static void CreateGunDefinitions()
        {
            ArsenalBuilder.CreateAll();      // every firearm: one table, see ArsenalBuilder
            Gun("knife", GunBodyStyle.Knife, GunColorFamily.AshGrey, 15, 0, 0.5f, 0.1f, 2f, 70f, 1f, "knife", false, true);
        }

        static void Gun(string id, GunBodyStyle style, GunColorFamily family, int damage, int magazine, float fireInterval,
            float reload, float range, float scopeFov, float soundPitch, string soundVariant, bool hasScope, bool melee = false)
        {
            string path = $"{GunDir}/{id}.asset";
            var definition = GetOrCreate<GunDefinition>(path, out bool created);
            string oldGeneratedName = id.Replace('_', ' ');
            if (created || definition.displayName == oldGeneratedName)
            {
                definition.displayName = GunName(id);
                EditorUtility.SetDirty(definition);
            }
            if (!created) return;
            definition.id = id;
            definition.bodyStyle = style;
            definition.colorFamily = family;
            definition.damage = damage;
            definition.magazineSize = magazine;
            definition.fireInterval = fireInterval;
            definition.reloadSeconds = reload;
            definition.range = range;
            definition.scopeFov = scopeFov;
            definition.soundPitch = soundPitch;
            definition.shotSoundVariant = soundVariant;
            definition.hasScope = hasScope;
            definition.isMelee = melee;
            switch (family)
            {
                case GunColorFamily.RustRed:
                    definition.primaryColor = new Color(0.55f, 0.24f, 0.2f);
                    definition.metalColor = new Color(0.23f, 0.16f, 0.16f);
                    definition.gripColor = new Color(0.22f, 0.11f, 0.09f);
                    definition.accentColor = new Color(0.85f, 0.25f, 0.16f);
                    break;
                case GunColorFamily.BoneWhite:
                    definition.primaryColor = new Color(0.78f, 0.72f, 0.58f);
                    definition.metalColor = new Color(0.35f, 0.33f, 0.29f);
                    definition.gripColor = new Color(0.16f, 0.13f, 0.1f);
                    definition.accentColor = new Color(0.9f, 0.65f, 0.27f);
                    break;
                case GunColorFamily.EmberOrange:
                    definition.primaryColor = new Color(0.76f, 0.35f, 0.16f);
                    definition.metalColor = new Color(0.28f, 0.18f, 0.13f);
                    definition.gripColor = new Color(0.17f, 0.1f, 0.08f);
                    definition.accentColor = new Color(1f, 0.45f, 0.12f);
                    break;
                case GunColorFamily.DeepBlue:
                    definition.primaryColor = new Color(0.28f, 0.46f, 0.62f);
                    definition.metalColor = new Color(0.14f, 0.2f, 0.29f);
                    definition.gripColor = new Color(0.1f, 0.13f, 0.18f);
                    definition.accentColor = new Color(0.36f, 0.72f, 1f);
                    break;
                default:
                    definition.primaryColor = new Color(0.62f, 0.64f, 0.70f);
                    definition.metalColor = new Color(0.20f, 0.21f, 0.25f);
                    definition.gripColor = new Color(0.28f, 0.16f, 0.09f);
                    definition.accentColor = new Color(1f, 0.42f, 0.12f);
                    break;
            }
            EditorUtility.SetDirty(definition);
        }

        static string GunName(string id)
        {
            switch (id)
            {
                case "ashen_pistol": return "Ashen Pistol";
                case "revolver": return "Rustbound Revolver";
                case "machine_pistol": return "Ashen Machine Pistol";
                case "shotgun": return "Bonebreak Shotgun";
                case "scoped_rifle": return "Tideglass Rifle";
                case "sniper": return "Deepwatch Sniper";
                case "knife": return "Rustwake Knife";
                default: return id;
            }
        }
        static void Memory(string id, string name, MemoryType type, int tier, int dmg, int hp, float essence,
            ToolEffect tool, string description, params (string name, string desc)[] enchantments)
        {
            var m = GetOrCreate<MemoryDefinition>($"{MemDir}/{id}.asset", out bool created);
            if (!created) return; // keep designer edits
            m.id = id;
            m.displayName = name;
            m.type = type;
            m.rank = Rank.Dormant;
            m.tier = tier;
            m.bonusDamage = dmg;
            m.bonusMaxHealth = hp;
            m.essenceGainBonus = essence;
            m.toolEffect = tool;
            m.description = description;
            m.enchantments = new List<Enchantment>();
            foreach (var e in enchantments) m.enchantments.Add(new Enchantment { name = e.name, description = e.desc });
            EditorUtility.SetDirty(m);
        }

        static void Require(string id, params (StatType stat, int value)[] reqs)
        {
            var m = AssetDatabase.LoadAssetAtPath<MemoryDefinition>($"{MemDir}/{id}.asset");
            if (m == null || (m.requirements != null && m.requirements.Count > 0)) return;
            m.requirements = new List<StatRequirement>();
            foreach (var r in reqs) m.requirements.Add(new StatRequirement { stat = r.stat, value = r.value });
            EditorUtility.SetDirty(m);
        }

        static T GetOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            created = a == null;
            if (created)
            {
                a = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(a, path);
            }
            return a;
        }

        static List<T> FindAll<T>() where T : ScriptableObject
        {
            var list = new List<T>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { DataDir }))
                list.Add(AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)));
            return list;
        }

        static void EnsureFolder(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            AssetDatabase.CreateFolder(Path.GetDirectoryName(dir).Replace('\\', '/'), Path.GetFileName(dir));
        }

        // ---------------------------------------------------------------------
        // Prefab + scene
        // ---------------------------------------------------------------------

        static void AddInventoryToPlayerPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerVariant);
            var body = root.GetComponentInChildren<StarterAssets.ThirdPersonController>(true).gameObject;
            if (body.GetComponent<PlayerInventory>() == null) body.AddComponent<PlayerInventory>();
            if (body.GetComponent<PlayerStats>() == null) body.AddComponent<PlayerStats>();
            if (body.GetComponent<SwordRig>() == null) body.AddComponent<SwordRig>();
            PrefabUtility.SaveAsPrefabAsset(root, PlayerVariant);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static void AddUI()
        {
            var systems = GameObject.Find("_Systems");
            if (systems == null) systems = new GameObject("_Systems");
            Ensure<HotbarUI>(systems.transform, "HotbarUI");
            Ensure<InventoryUI>(systems.transform, "InventoryUI");
            Ensure<StatusRunesUI>(systems.transform, "StatusRunesUI");
        }

        static void Ensure<T>(Transform parent, string name) where T : Component
        {
            if (Object.FindAnyObjectByType<T>() != null) return;
            var go = new GameObject(name, typeof(T));
            go.transform.SetParent(parent);
        }

        static void SetupCampfiresAndRewards()
        {
            var spawn = GameObject.Find("PlayerSpawn");
            SetupCampfire("Campfire_Start", "Start", "Chapel Campfire", spawn != null ? spawn.transform : null);
            SetupCampfire("Campfire_Boss", "Bell", "Antechamber Campfire", null);

            foreach (var dummy in Object.FindObjectsByType<TrainingDummy>(FindObjectsSortMode.None))
            {
                var reward = dummy.GetComponent<SoulShardReward>();
                if (reward == null) reward = dummy.gameObject.AddComponent<SoulShardReward>();
                var so = new SerializedObject(reward);
                so.FindProperty("shards").intValue = 10;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void SetupCampfire(string objectName, string id, string displayName, Transform respawn)
        {
            var go = GameObject.Find(objectName);
            if (go == null) return;
            var c = go.GetComponent<Campfire>();
            if (c == null) c = go.AddComponent<Campfire>();
            c.Configure(id, displayName);
            EditorUtility.SetDirty(c);
            if (respawn != null)
            {
                var so = new SerializedObject(c);
                so.FindProperty("respawnPoint").objectReferenceValue = respawn;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void PlacePickups()
        {
            var old = GameObject.Find("Pickups");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("Pickups").transform;

            Pickup(root, "chapel_start_draught", ItemPickup.Kind.Consumable, "healing_draught", 1, new Vector3(8f, 1f, -8f));
            Pickup(root, "chapel_shadow_shroud", ItemPickup.Kind.Memory, "acolyte_shroud", 1, new Vector3(-25f, 1f, 60f));
            Pickup(root, "chapel_fire_charm", ItemPickup.Kind.Memory, "ember_charm", 1, new Vector3(0f, 1f, 60f));
            Pickup(root, "chapel_guard_sword", ItemPickup.Kind.Memory, "templar_sword", 1, new Vector3(25f, 1f, 60f));
            Pickup(root, "chapel_ante_draught", ItemPickup.Kind.Consumable, "healing_draught", 2, new Vector3(-24f, 1f, 71f));
        }

        static void Pickup(Transform parent, string pickupId, ItemPickup.Kind kind, string itemId, int count, Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Pickup_" + itemId;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
            go.transform.localScale = Vector3.one * 0.4f;
            go.GetComponent<Renderer>().sharedMaterial = GlowMaterial();
            var box = go.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = Vector3.one * 4f; // 1.6 m pickup radius at this scale
            go.AddComponent<ItemPickup>().Configure(pickupId, kind, itemId, count);

            var light = new GameObject("Glow", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.color = new Color(0.95f, 0.85f, 0.6f);
            light.intensity = 1.5f;
            light.range = 4f;
        }

        static Material GlowMaterial()
        {
            const string path = "Assets/_Dormant/Materials/Pickup_Glow.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var c = new Color(0.95f, 0.85f, 0.6f);
            mat.SetColor("_BaseColor", c);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", c * 3f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
