using UnityEngine;

namespace Dormant.World
{
    /// <summary>Rotates an object continuously around a configurable local axis.</summary>
    [DisallowMultipleComponent]
    public sealed class SlowRotate : MonoBehaviour
    {
        [SerializeField] Vector3 axis = Vector3.up;
        [SerializeField] float degreesPerSecond = 15f;

        void Update()
        {
            if (axis.sqrMagnitude < 0.0001f) return;
            transform.Rotate(axis.normalized, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
