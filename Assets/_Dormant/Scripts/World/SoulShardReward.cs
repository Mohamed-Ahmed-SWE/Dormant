using Dormant.Combat;
using Dormant.Player;
using UnityEngine;

namespace Dormant.World
{
    /// <summary>Gives the player soul shards when this creature's Health reaches 0.</summary>
    [RequireComponent(typeof(Health))]
    public class SoulShardReward : MonoBehaviour
    {
        [SerializeField] int shards = 10;

        void Awake() => GetComponent<Health>().Died += Give;

        void Give()
        {
            var stats = FindAnyObjectByType<PlayerStats>();
            if (stats != null) stats.AddShards(shards);
        }
    }
}
