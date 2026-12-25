using UnityEngine;

namespace Dormant.Player
{
    // New styles are appended so the numbers already saved in the existing gun assets keep their meaning.
    public enum GunBodyStyle { Pistol, Revolver, MachinePistol, Shotgun, ScopedRifle, Sniper, Knife, AssaultRifle, Smg, Lmg, AutoShotgun, HeavySniper }
    public enum GunColorFamily { AshGrey, RustRed, BoneWhite, EmberOrange, DeepBlue }
    public enum GunFireMode { Semi, Auto, Burst }

    [CreateAssetMenu(menuName = "Dormant/Gun Definition", fileName = "Gun_")]
    public sealed class GunDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public GunBodyStyle bodyStyle;
        public GunColorFamily colorFamily;
        public Color primaryColor = new Color(0.62f, 0.64f, 0.70f);
        public Color metalColor = new Color(0.20f, 0.21f, 0.25f);
        public Color gripColor = new Color(0.28f, 0.16f, 0.09f);
        public Color accentColor = new Color(1f, 0.42f, 0.12f);

        [Header("Damage")]
        [Min(1)] public int damage = 14;
        [Min(1f)] public float range = 150f;
        [Tooltip("Distance where damage starts to drop off.")] public float falloffStart = 30f;
        [Tooltip("Distance where damage has dropped to Min Damage Factor.")] public float falloffEnd = 90f;
        [Range(0.1f, 1f)] public float minDamageFactor = 0.55f;
        [Min(1f)] public float headshotMultiplier = 2f;
        [Tooltip("Pellets per shot (shotguns). Each pellet does the damage above.")] [Min(1)] public int pellets = 1;

        [Header("Handling")]
        public GunFireMode fireMode = GunFireMode.Semi;
        [Min(1)] public int burstCount = 3;
        [Min(1)] public int magazineSize = 8;
        [Tooltip("Rounds carried on top of the loaded magazine.")] [Min(0)] public int reserveAmmo = 48;
        [Min(0.03f)] public float fireInterval = 0.32f;
        [Min(0.1f)] public float reloadSeconds = 1.4f;
        [Tooltip("Cone half-angle in degrees when firing from the hip while standing still.")] public float spreadHip = 1.4f;
        [Tooltip("Cone half-angle when aiming down the sight / scope.")] public float spreadAds = 0.2f;
        [Tooltip("Extra spread while moving, and each shot adds a little bloom on top.")] public float spreadMove = 1.6f;
        public float bloomPerShot = 0.35f;
        [Tooltip("Camera kick per shot (degrees up / random sideways).")] public float recoilPitch = 0.8f;
        public float recoilYaw = 0.25f;
        [Range(0.6f, 1.1f)] public float moveSpeedFactor = 1f;

        [Header("Aiming")]
        [Tooltip("Right mouse button zooms. A pistol has no scope: leave this off.")] public bool hasScope = false;
        [Tooltip("Black scope screen (round lens) - sniper-type guns only. Other zoom guns show just a crosshair.")] public bool sniperScope;
        [Range(5f, 70f)] public float scopeFov = 14f;
        [Range(0.1f, 1f)] public float scopeLookScale = 0.3f;
        [Min(0f)] public float scopedDamageBonus = 1f;

        [Header("Sound")]
        [Range(0.5f, 1.8f)] public float soundPitch = 1f;
        public string shotSoundVariant = "pistol";
        public bool isMelee;

        /// <summary>Damage after distance falloff.</summary>
        public float DamageAt(float distance)
        {
            if (distance <= falloffStart) return damage;
            float k = Mathf.InverseLerp(falloffStart, Mathf.Max(falloffStart + 0.1f, falloffEnd), distance);
            return damage * Mathf.Lerp(1f, minDamageFactor, k);
        }
    }
}
