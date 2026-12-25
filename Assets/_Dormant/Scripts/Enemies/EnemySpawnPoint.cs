using UnityEngine;

namespace Dormant.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyBrain))]
    public sealed class EnemySpawnPoint : MonoBehaviour
    {
        public EnemyType enemyType = EnemyType.DrownedAcolyte;
        public EnemyRank enemyRank = EnemyRank.Normal;
        [Min(0f)] public float patrolRadius = 4f;

        void Awake()
        {
            var brain = GetComponent<EnemyBrain>();
            brain.ConfigureFromSpawnPoint(enemyType, enemyRank, patrolRadius);
        }
    }
}
