using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// One Mountain King's Larva attack. Frames are at 30 fps and match the clip authored in Larva_Rig.blend
    /// (BlenderProject/MountainKingLarva). Tune in the Inspector: Assets/_Dormant/Resources/Enemies/LarvaAttacks.
    /// </summary>
    [CreateAssetMenu(menuName = "Dormant/Larva Attack")]
    public sealed class LarvaAttack : ScriptableObject
    {
        public enum Kind { Melee, Leap }
        public enum Zone { Front, Rear }

        [Header("Identity")]
        public string state = "ClawR";              // Animator state (clip name without "Larva_")
        public Kind kind = Kind.Melee;
        public string[] hitboxes = { "ClawR" };     // ClawL, ClawR, Jaw, Tail, Leap

        [Header("When it can be used")]
        public Zone zone = Zone.Front;
        [Min(0f)] public float minRange;
        [Min(0f)] public float maxRange = 2.2f;
        [Range(0f, 180f)] public float maxAngle = 40f;   // front: from forward, rear: from backward
        [Min(0f)] public float weight = 40f;
        [Min(0f)] public float cooldown = 1.2f;

        [Header("Frame data (30 fps)")]
        [Min(1)] public int totalFrames = 31;
        [Min(0)] public int commitFrame = 9;        // turns towards the player until here, then the direction is locked
        [Min(0)] public int activeStart = 11;
        [Min(0)] public int activeEnd = 16;
        [Min(0f)] public float trackSpeed = 300f;   // deg/s before the commit
        [Min(0f)] public float lockedTurn = 20f;    // deg/s after the commit (limited, never instant)

        [Header("Movement during the attack")]
        [Min(0f)] public float moveDistance;
        public int moveStart, moveEnd;

        [Header("Damage")]
        [Min(0)] public int damage = 1;
        [Min(0f)] public float knockback = 0.6f;
        [Min(0f)] public float hitStopMs = 60f;
        [Min(0f)] public float cameraShake = 0.05f;

        [Header("Leap only")]
        [Min(0f)] public float airTime = 0.45f;
        [Min(0f)] public float arcHeight = 1.1f;
        [Min(0f)] public float missRecovery = 1.2f;   // seconds of extra recovery when the leap misses

        [Header("Bite only")]
        public bool mouthVulnerableInTelegraph;
    }
}
