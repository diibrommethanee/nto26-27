using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace _Project.Develop.Gameplay.Timeline.Lighting
{
    [RequireComponent(typeof(ParticleSystem))]
    public class WindowDust : MonoBehaviour
    {
        [SerializeField] private Light2D windowLight;
        [SerializeField, Min(0f)] private float particlesPerSecondAtUnitIntensity = 14f;

        private ParticleSystem.EmissionModule _emission;

        private void Awake()
        {
            _emission = GetComponent<ParticleSystem>().emission;
        }

        private void LateUpdate()
        {
            _emission.rateOverTimeMultiplier = particlesPerSecondAtUnitIntensity *
                (windowLight.isActiveAndEnabled ? windowLight.intensity : 0f);
        }
    }
}
