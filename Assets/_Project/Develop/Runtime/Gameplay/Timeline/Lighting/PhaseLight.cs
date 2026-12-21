using System;
using MessagePipe;
using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VContainer;

namespace _Project.Develop.Gameplay.Timeline.Lighting
{
    [RequireComponent(typeof(Light2D))]
    [DisallowMultipleComponent]
    public class PhaseLight : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float morning = 0.12f;
        [SerializeField, Min(0f)] private float daytime = 0.18f;
        [SerializeField, Min(0f)] private float evening = 0.025f;
        [SerializeField, Min(0f)] private float transitionDuration = 1.5f;

        private Light2D _light;
        private IBufferedSubscriber<DayPhaseChanged> _phases;
        private IDisposable _subscription;
        private Tween _transition;
        private bool _initialized;

        [Inject]
        private void Construct(IBufferedSubscriber<DayPhaseChanged> phases)
        {
            _light = GetComponent<Light2D>();
            _phases = phases;
            if (isActiveAndEnabled) Subscribe();
        }

        private void OnEnable()
        {
            if (_phases != null) Subscribe();
        }

        private void Subscribe()
        {
            _initialized = false;
            _subscription = _phases.Subscribe(Apply);
        }

        private void OnDisable()
        {
            _subscription?.Dispose();
            _transition.Stop();
        }

        private void Apply(DayPhaseChanged message)
        {
            float intensity = message.Phase switch
            {
                DayPhase.Morning => morning,
                DayPhase.Daytime => daytime,
                DayPhase.Evening or DayPhase.Ending => evening,
                _ => throw new ArgumentOutOfRangeException(nameof(message))
            };
            _transition.Stop();
            if (!_initialized || transitionDuration == 0f)
                _light.intensity = intensity;
            else
                _transition = Tween.Custom(_light, _light.intensity, intensity, transitionDuration,
                    (light, value) => light.intensity = value, Ease.InOutSine, useUnscaledTime: true);
            _initialized = true;
        }
    }
}
