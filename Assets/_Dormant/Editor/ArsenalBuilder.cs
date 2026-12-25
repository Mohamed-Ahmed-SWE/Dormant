using System.Collections.Generic;
using System.IO;
using Dormant.Items;
using Dormant.Player;
using UnityEditor;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// The gun roster of the shooter mode. One table, every gun: sidearms, SMGs, assault rifles, a DMR, an LMG, shotguns and three snipers.
    /// Combat numbers are rewritten from this table each run (so tuning happens here); names, colours and descriptions are only set once.
    /// Menu: Dormant > Build Arsenal.
    /// </summary>
    public static class ArsenalBuilder
    {
        const string GunDir = "Assets/_Dormant/Data/Resources/Guns";
        const string MemDir = "Assets/_Dormant/Data/Memories";

        [MenuItem("Dormant/Build Arsenal")]
        public static void BuildFromMenu()
        {
            CreateAll();
            InventoryContentBuilder.RefreshItems();
        }

        /// <summary>Hotbar order used by crates and the loadout: primary guns first, sidearms last.</summary>
        public static readonly string[] SidearmIds = { "ashen_pistol", "revolver", "machine_pistol" };
        public static readonly string[] PrimaryIds =
        {
            "ember_smg", "grave_ar", "ashfang_burst", "scoped_rifle", "tidebreaker_lmg",
            "shotgun", "gravemaw_auto", "hollowpoint_marksman", "sniper", "tidecaller_heavy",
        };

        public static void CreateAll()
        {
            EnsureFolder("Assets/_Dormant/Data/Resources");
            EnsureFolder(GunDir);
            EnsureFolder("Assets/_Dormant/Data");
            EnsureFolder(MemDir);

            //   id                      name                       style                      colours                     dmg pel mag res  interval reload range  mode            hip  ads  move bloom rp   ry   falloff        hs   scope  sniper fov  look sound     pitch
            // ----- sidearms
            Gun("ashen_pistol",   "Ashen Pistol",          GunBodyStyle.Pistol,        GunColorFamily.AshGrey,     24, 1, 12, 60,  0.22f, 1.3f, 120f, GunFireMode.Semi, 1.2f, 1.2f, 1.4f, 0.50f, 1.0f, 0.30f, 25, 60, 0.60f, 2.0f, false, false, 14, 0.3f, "pistol",   1.00f);
            Gun("revolver",       "Rustbound Revolver",    GunBodyStyle.Revolver,      GunColorFamily.RustRed,     55, 1, 6,  30,  0.62f, 2.0f, 130f, GunFireMode.Semi, 1.0f, 1.0f, 1.2f, 1.00f, 3.0f, 0.60f, 30, 80, 0.70f, 2.2f, false, false, 14, 0.3f, "revolver", 0.88f);
            Gun("machine_pistol", "Ashen Machine Pistol",  GunBodyStyle.MachinePistol, GunColorFamily.EmberOrange, 13, 1, 24, 120, 0.065f, 1.6f, 60f,  GunFireMode.Auto, 2.2f, 2.2f, 2.5f, 0.25f, 0.45f, 0.35f, 12, 40, 0.45f, 1.5f, false, false, 14, 0.3f, "burst",    1.18f);
            // ----- SMG / assault rifles / DMR / LMG
            Gun("ember_smg",      "Embercoil SMG",         GunBodyStyle.Smg,           GunColorFamily.EmberOrange, 16, 1, 30, 150, 0.075f, 1.8f, 70f,  GunFireMode.Auto, 2.0f, 1.0f, 2.2f, 0.25f, 0.55f, 0.40f, 15, 50, 0.50f, 1.6f, true,  false, 50, 0.7f, "machine",  1.12f);
            Gun("grave_ar",       "Gravewarden AR",        GunBodyStyle.AssaultRifle,  GunColorFamily.AshGrey,     22, 1, 30, 120, 0.095f, 2.0f, 150f, GunFireMode.Auto, 2.4f, 0.5f, 2.0f, 0.30f, 0.75f, 0.35f, 35, 100, 0.60f, 2.0f, true,  false, 40, 0.6f, "rifle",    1.00f);
            Gun("ashfang_burst",  "Ashfang Burst Rifle",   GunBodyStyle.AssaultRifle,  GunColorFamily.DeepBlue,    26, 1, 27, 108, 0.070f, 2.0f, 160f, GunFireMode.Burst, 1.8f, 0.35f, 1.8f, 0.20f, 1.1f, 0.30f, 40, 110, 0.65f, 2.0f, true,  false, 35, 0.55f, "rifle",   0.96f);
            Gun("scoped_rifle",   "Tideglass Rifle",       GunBodyStyle.ScopedRifle,   GunColorFamily.DeepBlue,    42, 1, 10, 50,  0.30f, 2.1f, 220f, GunFireMode.Semi, 2.0f, 0.08f, 1.8f, 0.60f, 1.6f, 0.35f, 60, 160, 0.75f, 2.0f, true,  false, 22, 0.45f, "rifle",    0.92f);
            Gun("tidebreaker_lmg","Tidebreaker LMG",       GunBodyStyle.Lmg,           GunColorFamily.BoneWhite,   19, 1, 60, 180, 0.085f, 4.0f, 140f, GunFireMode.Auto, 3.0f, 1.0f, 3.0f, 0.22f, 0.55f, 0.50f, 30, 90, 0.55f, 1.8f, true,  false, 50, 0.7f, "machine",  0.90f);
            // ----- shotguns
            Gun("shotgun",        "Bonebreak Shotgun",     GunBodyStyle.Shotgun,       GunColorFamily.BoneWhite,   11, 8, 6,  30,  0.90f, 2.4f, 45f,  GunFireMode.Semi, 4.2f, 4.2f, 1.5f, 0.00f, 4.5f, 0.80f, 6, 22, 0.15f, 1.3f, false, false, 14, 0.3f, "shotgun",  0.92f);
            Gun("gravemaw_auto",  "Gravemaw Auto-Shotgun", GunBodyStyle.AutoShotgun,   GunColorFamily.RustRed,     8,  6, 8,  40,  0.32f, 2.8f, 38f,  GunFireMode.Semi, 4.8f, 4.8f, 1.5f, 0.00f, 3.0f, 0.70f, 5, 20, 0.15f, 1.2f, false, false, 14, 0.3f, "shotgun",  1.00f);
            // ----- snipers (black lens screen: these only)
            Gun("hollowpoint_marksman", "Hollowpoint Marksman", GunBodyStyle.Sniper,   GunColorFamily.AshGrey,     55, 1, 8,  40,  0.45f, 2.4f, 280f, GunFireMode.Semi, 5.0f, 0.05f, 3.5f, 1.20f, 2.2f, 0.30f, 80, 220, 0.80f, 2.0f, true,  true,  10, 0.30f, "rifle",    0.80f);
            Gun("sniper",         "Deepwatch Sniper",      GunBodyStyle.Sniper,        GunColorFamily.RustRed,     98, 1, 5,  25,  1.25f, 2.6f, 300f, GunFireMode.Semi, 6.0f, 0.03f, 4.0f, 2.00f, 3.5f, 0.30f, 150, 300, 0.90f, 2.0f, true,  true,  8, 0.25f, "sniper",   0.70f);
            Gun("tidecaller_heavy", "Tidecaller Heavy Sniper", GunBodyStyle.HeavySniper, GunColorFamily.DeepBlue,  140, 1, 3,  15,  1.80f, 3.4f, 350f, GunFireMode.Semi, 8.0f, 0.02f, 5.0f, 3.00f, 5.0f, 0.40f, 180, 350, 0.95f, 1.6f, true,  true,  5, 0.20f, "sniper",   0.62f);

            AssetDatabase.SaveAssets();
        }

        static void Gun(string id, string name, GunBodyStyle style, GunColorFamily family,
            int damage, int pellets, int mag, int reserve, float interval, float reload, float range, GunFireMode mode,
            float hip, float ads, float move, float bloom, float recoilPitch, float recoilYaw,
            float falloffStart, float falloffEnd, float minFactor, float headshot,
            bool scope, bool sniper, float fov, float look, string sound, float pitch)
        {
            string path = $"{GunDir}/{id}.asset";
            var def = AssetDatabase.LoadAssetAtPath<GunDefinition>(path);
            bool created = def == null;
            if (created)
            {
                def = ScriptableObject.CreateInstance<GunDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }
            def.id = id;
            if (created || string.IsNullOrEmpty(def.displayName) || def.displayName == id.Replace('_', ' ')) def.displayName = name;
            def.bodyStyle = style;
            def.colorFamily = family;
            if (created) ApplyColors(def, family);
            def.damage = damage; def.pellets = pellets;
            def.magazineSize = mag; def.reserveAmmo = reserve;
            def.fireInterval = interval; def.reloadSeconds = reload; def.range = range;
            def.fireMode = mode; def.burstCount = 3;
            def.spreadHip = hip; def.spreadAds = ads; def.spreadMove = move; def.bloomPerShot = bloom;
            def.recoilPitch = recoilPitch; def.recoilYaw = recoilYaw;
            def.falloffStart = falloffStart; def.falloffEnd = falloffEnd; def.minDamageFactor = minFactor; def.headshotMultiplier = headshot;
            def.hasScope = scope; def.sniperScope = sniper; def.scopeFov = fov; def.scopeLookScale = look;
            def.scopedDamageBonus = 1f;
            def.shotSoundVariant = sound; def.soundPitch = pitch;
            def.isMelee = false;
            EditorUtility.SetDirty(def);

            // the matching hotbar item (a Tool Memory that draws the gun)
            string memPath = $"{MemDir}/{id}.asset";
            var memory = AssetDatabase.LoadAssetAtPath<MemoryDefinition>(memPath);
            if (memory == null)
            {
                memory = ScriptableObject.CreateInstance<MemoryDefinition>();
                AssetDatabase.CreateAsset(memory, memPath);
                memory.id = id;
                memory.displayName = name;
                memory.type = MemoryType.Tool;
                memory.rank = Rank.Dormant;
                memory.tier = style == GunBodyStyle.HeavySniper ? 5 : style == GunBodyStyle.Sniper ? 4 : style == GunBodyStyle.Pistol ? 2 : 3;
                memory.toolEffect = ToolEffect.Gun;
                memory.description = Describe(style);
                memory.enchantments = new List<Enchantment>();
                memory.requirements = new List<StatRequirement>();
                EditorUtility.SetDirty(memory);
            }
        }

        static string Describe(GunBodyStyle s)
        {
            switch (s)
            {
                case GunBodyStyle.Smg: return "A compact automatic that wins at close range and loses at long range.";
                case GunBodyStyle.AssaultRifle: return "A dependable rifle: steady in every range, strong in none of the extremes.";
                case GunBodyStyle.ScopedRifle: return "A marksman's semi-automatic. Aim to tighten the shot; a body hit takes half a life.";
                case GunBodyStyle.Lmg: return "A belt-fed machine gun with a huge magazine, a slow reload and a heavy kick.";
                case GunBodyStyle.Shotgun: return "Eight pellets per shot. Deadly in a corridor, harmless across the field.";
                case GunBodyStyle.AutoShotgun: return "A faster, lighter scattergun with a short reach.";
                case GunBodyStyle.Sniper: return "A long rifle for patient shots. Looking through the scope is the only way to hit anything far away.";
                case GunBodyStyle.HeavySniper: return "A single shot to the body ends a life. Three rounds in the magazine, and a long wait between them.";
                default: return "A firearm.";
            }
        }

        static void ApplyColors(GunDefinition d, GunColorFamily family)
        {
            switch (family)
            {
                case GunColorFamily.RustRed:
                    d.primaryColor = new Color(0.55f, 0.24f, 0.2f); d.metalColor = new Color(0.23f, 0.16f, 0.16f);
                    d.gripColor = new Color(0.22f, 0.11f, 0.09f); d.accentColor = new Color(0.85f, 0.25f, 0.16f); break;
                case GunColorFamily.BoneWhite:
                    d.primaryColor = new Color(0.78f, 0.72f, 0.58f); d.metalColor = new Color(0.35f, 0.33f, 0.29f);
                    d.gripColor = new Color(0.16f, 0.13f, 0.1f); d.accentColor = new Color(0.9f, 0.65f, 0.27f); break;
                case GunColorFamily.EmberOrange:
                    d.primaryColor = new Color(0.76f, 0.35f, 0.16f); d.metalColor = new Color(0.28f, 0.18f, 0.13f);
                    d.gripColor = new Color(0.17f, 0.1f, 0.08f); d.accentColor = new Color(1f, 0.45f, 0.12f); break;
                case GunColorFamily.DeepBlue:
                    d.primaryColor = new Color(0.28f, 0.46f, 0.62f); d.metalColor = new Color(0.14f, 0.2f, 0.29f);
                    d.gripColor = new Color(0.1f, 0.13f, 0.18f); d.accentColor = new Color(0.36f, 0.72f, 1f); break;
                default:
                    d.primaryColor = new Color(0.62f, 0.64f, 0.70f); d.metalColor = new Color(0.20f, 0.21f, 0.25f);
                    d.gripColor = new Color(0.28f, 0.16f, 0.09f); d.accentColor = new Color(1f, 0.42f, 0.12f); break;
            }
        }

        static void EnsureFolder(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            AssetDatabase.CreateFolder(Path.GetDirectoryName(dir).Replace('\\', '/'), Path.GetFileName(dir));
        }
    }
}
