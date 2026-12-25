using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// One Pale Warden attack. Frame numbers are at 30 fps and match the clip authored in PaleWarden_Rig.blend.
    /// Tune these in the Inspector (Assets/_Dormant/Resources/Enemies/PaleWardenAttacks).
    /// </summary>
    [CreateAssetMenu(menuName = "Dormant/Pale Warden Attack")]
    public sealed class WardenAttack : ScriptableObject
    {
        public enum Zone { Front, Rear }

        [Header("Identity")]
        public int animatorId = 1;                  // AttackId parameter value
        public string clipState = "Rake_R";         // Animator state name

        [Header("When it can be used")]
        public Zone zone = Zone.Front;
        [Min(0f)] public float minRange = 0f;
        [Min(0f)] public float maxRange = 2.4f;
        [Range(0f, 180f)] public float maxAngle = 35f;   // front: from forward; rear: from backward
        [Min(0f)] public float weight = 40f;
        [Min(0f)] public float conditionalWeight;        // used instead of weight when its condition holds (Overhead)
        [Min(0f)] public float cooldown = 0.6f;

        [Header("Frame data (30 fps)")]
        [Min(1)] public int telegraphFrames = 10;
        [Min(1)] public int activeFrames = 4;
        [Min(1)] public int recoveryFrames = 14;
        public int trackUntilFrame = 8;             // rotates toward the player until this frame, then locks direction
        [Min(0f)] public float trackSpeed = 360f;   // deg/s while tracking
        [Min(0f)] public float activeTrackSpeed;    // deg/s it keeps turning after the lock, through the active frames

        [Header("Movement during the attack")]
        [Min(0f)] public float moveDistance;        // metres along the locked direction
        public int moveStartFrame;
        public int moveEndFrame;
        public bool moveScalesToTarget;             // lunge: shorten the leap if the player is closer

        [Header("Damage")]
        [Min(0)] public int damage = 1;
        [Min(0f)] public float knockback;           // metres
        [Min(0f)] public float hitStopMs = 70f;
        [Min(0f)] public float cameraShake;         // amplitude; 0 = none
        [Min(0f)] public float shockwaveRadius;     // Overhead: ring damage at impact
        [Min(0)] public int shockwaveDamage;

        [Header("Behaviour")]
        public bool whiffStaggers;                  // missing this attack leaves the Warden open to a guaranteed stagger
        public bool variableGap;                    // Double Rake: random short/long gap between swipes
        public int gapStartFrame = 16, gapEndFrame = 26;
        public bool canExtendToThird;               // Double Rake below 50% HP: a third swipe

        public int TotalFrames => telegraphFrames + activeFrames + recoveryFrames;
    }
}
