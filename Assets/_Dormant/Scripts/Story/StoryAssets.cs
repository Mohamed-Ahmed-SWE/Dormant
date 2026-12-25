using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// References the story needs at runtime (models, controllers), kept in Resources/Story/StoryAssets so code can load
    /// them without scene references.
    /// </summary>
    [CreateAssetMenu(menuName = "Dormant/Story Assets")]
    public sealed class StoryAssets : ScriptableObject
    {
        public GameObject slaveModel;                    // Characters/Slave/Slave.fbx (ragged slave)
        public GameObject humanModel;                    // Characters/Nael/Nael.fbx (coat; tinted for soldiers / Hero)
        public GameObject heroModel;                     // Resources/Story/Actors/NaelNew (the player's ragged look)
        public GameObject[] prisoners;                   // Resources/Story/Actors/Prisoner* (extra chained slaves, picked at random)
        public RuntimeAnimatorController humanoid;       // Resources/Story/StoryHumanoid.controller

        static StoryAssets _i;
        public static StoryAssets I
        {
            get
            {
                if (_i == null) _i = Resources.Load<StoryAssets>("Story/StoryAssets");
                if (_i == null) Debug.LogError("[Story] Missing Resources/Story/StoryAssets.asset");
                return _i;
            }
        }
    }
}
