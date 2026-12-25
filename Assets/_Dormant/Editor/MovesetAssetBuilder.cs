using System.Linq;
using Dormant.Player;
using UnityEditor;
using UnityEngine;

namespace Dormant.EditorTools
{
    public static class MovesetAssetBuilder
    {
        const string Folder = "Assets/_Dormant/Animation/Mixamo";
        const string AssetPath = "Assets/_Dormant/Data/Resources/MovesetClips.asset";

        [MenuItem("Dormant/Build Moveset Asset")]
        public static void Build()
        {
            var asset = AssetDatabase.LoadAssetAtPath<MovesetClips>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<MovesetClips>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            asset.idle = Clip("Standing Idle 03");
            asset.bodyBlock = Clip("Body Block");
            asset.doubleDaggerStab = Clip("Double Dagger Stab");
            asset.firingRifle = Clip("Firing Rifle");
            asset.headbutt = Clip("Headbutt");
            asset.dance = Clip("Hip Hop Dancing");
            asset.hurricaneKick = Clip("Hurricane Kick");
            asset.reloading = Clip("Reloading");
            asset.runBackwards = Clip("Run Backwards");
            asset.slowJogBackwards = Clip("Slow Jog Backwards");
            asset.magicAttack = Clip("Standing 2H Magic Attack 01");
            asset.dodgeForward = Clip("Standing Dodge Forward");
            asset.strafing = Clip("Strafing");
            asset.throwGrenade = Clip("Throw Grenade");
            asset.death = Clip("Two Handed Sword Death");
            asset.hitReaction = Clip("Standing React Small From Front");

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Dormant] Moveset asset built at {AssetPath}.");
        }

        static AnimationClip Clip(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
                if (clip != null) return clip;
            }
            Debug.LogWarning($"[Dormant] Mixamo clip not found: {name}");
            return null;
        }
    }
}
