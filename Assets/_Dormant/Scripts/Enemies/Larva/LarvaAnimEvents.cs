using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// Lives next to the larva's Animator and forwards the clip events (set by Dormant > Larva > Setup from
    /// MountainKingLarva_Events.json). Hitbox timing itself comes from LarvaAttack frame data, so a missing event
    /// never breaks combat; these drive feedback (footsteps, vocal cues, landing, mouth state).
    /// </summary>
    public sealed class LarvaAnimEvents : MonoBehaviour
    {
        public MountainKingLarvaBrain brain;

        public void Footstep(string limb) { if (brain) brain.OnFootstep(limb); }
        public void Vocal(string kind) { if (brain) brain.OnVocal(kind); }
        public void Land(string _) { if (brain) brain.OnLandEvent(); }
        public void MouthOpen(string v) { if (brain) brain.SetMouthOpen(v == "1"); }
        public void Telegraph(string _) { }
        public void Commit(string _) { }
        public void HitboxOn(string _) { }
        public void HitboxOff(string _) { }
        public void Recover(string _) { }
        public void DeathDone(string _) { }
        public void ClawScrape(string _) { }
    }
}
