using System;
using System.Collections;
using _Project.Develop.Gameplay.Timeline;
using MessagePipe;
using PrimeTween;
using TMPro;
using UnityEngine;
using VContainer;

namespace _Project.Develop.UI.Timeline
{
    public class DayHeaderView : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private CanvasGroup visibility;
        [SerializeField, Min(0f)] private float showDelaySeconds = 0.5f;
        [SerializeField, Min(0.01f)] private float fadeInSeconds = 0.45f;
        [SerializeField, Min(0f)] private float holdSeconds = 1.6f;
        [SerializeField, Min(0.01f)] private float fadeOutSeconds = 0.55f;

        private DayService _day;
        private IBufferedSubscriber<DayPhaseChanged> _phases;
        private IDisposable _subscription;
        private Sequence _animation;
        private int _lastShownDay;

        [Inject]
        private void Construct(DayService day, IBufferedSubscriber<DayPhaseChanged> phases)
        {
            _day = day;
            _phases = phases;
        }

        private IEnumerator Start()
        {
            // Let the game entry point restore the checkpoint before reading the buffered phase.
            yield return null;
            _subscription = _phases.Subscribe(OnPhaseChanged);
        }

        private void OnPhaseChanged(DayPhaseChanged change)
        {
            if (!MainMenu.CoversGame)
                TryShowHeader(change.Phase, null);
        }

        internal bool TryShowOpeningHeader(Action<float> onFadeIn) =>
            TryShowHeader(_day.Phase, onFadeIn);

        private bool TryShowHeader(DayPhase phase, Action<float> onFadeIn)
        {
            int dayNumber = _day.DayNumber;
            if (phase != DayPhase.Morning || dayNumber == _lastShownDay)
                return false;

            _lastShownDay = dayNumber;
            label.text = $"\u0414\u0435\u043d\u044c {dayNumber}";
            _animation.Stop();
            visibility.alpha = 0f;
            _animation = Sequence.Create(useUnscaledTime: true);
            if (showDelaySeconds > 0f)
                _animation.ChainDelay(showDelaySeconds);
            if (onFadeIn != null)
                _animation.ChainCallback(() => onFadeIn(fadeInSeconds));
            _animation.Chain(Tween.Alpha(visibility, 1f, fadeInSeconds, Ease.OutSine))
                .ChainDelay(holdSeconds)
                .Chain(Tween.Alpha(visibility, 0f, fadeOutSeconds, Ease.InSine));
            return true;
        }

        private void OnDestroy()
        {
            _subscription?.Dispose();
            _animation.Stop();
        }
    }
}
