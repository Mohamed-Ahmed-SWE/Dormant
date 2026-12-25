using UnityEngine;

namespace Dormant.Player
{
    [CreateAssetMenu(menuName = "Dormant/Moveset Clips", fileName = "MovesetClips")]
    public class MovesetClips : ScriptableObject
    {
        public AnimationClip idle;
        public AnimationClip bodyBlock;
        public AnimationClip doubleDaggerStab;
        public AnimationClip firingRifle;
        public AnimationClip headbutt;
        public AnimationClip dance;
        public AnimationClip hurricaneKick;
        public AnimationClip reloading;
        public AnimationClip runBackwards;
        public AnimationClip slowJogBackwards;
        public AnimationClip magicAttack;
        public AnimationClip dodgeForward;
        public AnimationClip strafing;
        public AnimationClip throwGrenade;
        public AnimationClip death;
        public AnimationClip hitReaction;
    }
}
