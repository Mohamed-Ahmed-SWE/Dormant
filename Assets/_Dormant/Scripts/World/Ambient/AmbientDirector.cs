using UnityEngine;

namespace Dormant.World
{
    /// <summary>Adds dust to the main camera and flicker to named practical lights.</summary>
    [DisallowMultipleComponent]
    public sealed class AmbientDirector : MonoBehaviour
    {
        void Awake()
        {
            var mainCamera = Camera.main;
            if (mainCamera == null)
                Debug.LogWarning("[AmbientDirector] No MainCamera was found; floating dust was not added.", this);
            else if (mainCamera.GetComponent<FloatingDust>() == null)
                mainCamera.gameObject.AddComponent<FloatingDust>();

            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Include);
            foreach (Light sceneLight in lights)
            {
                if (sceneLight == null || !HasPracticalLightName(sceneLight.gameObject.name)) continue;
                if (sceneLight.GetComponent<LightFlicker>() == null)
                    sceneLight.gameObject.AddComponent<LightFlicker>();
            }
        }

        static bool HasPracticalLightName(string objectName)
        {
            string lowerName = objectName.ToLowerInvariant();
            return lowerName.Contains("brazier") || lowerName.Contains("torch") || lowerName.Contains("candle");
        }
    }
}
