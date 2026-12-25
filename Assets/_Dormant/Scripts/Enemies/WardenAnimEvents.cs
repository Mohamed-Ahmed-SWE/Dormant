using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// Lives on the Pale Warden model (next to its Animator) and forwards Animation Events to PaleWardenBrain.
    /// Event names (set on the FBX clips by the importer setup):
    ///   HitboxOn(string)  / HitboxOff(string)  - "ClawL", "ClawR", "ClawL,ClawR", "Tail"
    ///   TrailOn(string)   / TrailOff(string)   - "L", "R", "LR", "Tail"
    ///   Glint(string)                          - "L", "R", "LR": telegraph star on the claw tips
    ///   Impact(string)                         - "Lunge", "Overhead", "TailSweep": ground effects
    ///   Footstep(string)                       - limb name: snow puff
    ///   Hiss(string)                           - alert cue
    /// </summary>
    public sealed class WardenAnimEvents : MonoBehaviour
    {
        public PaleWardenBrain brain;

        public void HitboxOn(string ids) { if (brain) brain.OnHitboxOn(ids); }
        public void HitboxOff(string ids) { if (brain) brain.OnHitboxOff(ids); }
        public void TrailOn(string ids) { if (brain) brain.Fx.TrailsOn(ids); }
        public void TrailOff(string ids) { if (brain) brain.Fx.TrailsOff(ids); }
        public void Glint(string ids) { if (brain) brain.Fx.Glint(ids); }
        public void Impact(string kind) { if (brain) brain.OnImpact(kind); }
        public void Footstep(string limb) { if (brain) brain.Fx.Footstep(limb); }
        public void Hiss(string _) { if (brain) brain.OnHiss(); }
    }
}
