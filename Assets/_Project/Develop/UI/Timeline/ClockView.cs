using TMPro;
using UnityEngine;
using VContainer;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Timeline;
using MessagePipe;
using System;

namespace _Project.Develop.UI.Timeline
{
    public class ClockView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _timeText;
        [SerializeField] private TMP_Text _phaseLabel;
        [SerializeField] private RectTransform _minuteHand;
        [SerializeField] private RectTransform _hourHand;

        private DayService _dayService;
        private IDisposable _phaseSubscription;
        private IDisposable _minutesSubscription;
        private IDisposable _zoomSubscription;
        private int _startMinutes = 660;
        private int _maxMinutes = 660;

        [Inject]
        public void Construct(DayService dayService, ISubscriber<DayPhaseChanged> phaseSubscriber,
            ISubscriber<RemainingMinutesChanged> minutesSubscriber, InputController input,
            ISubscriber<ZoomModeChanged> zoomSubscriber)
        {
            _dayService = dayService;
            _startMinutes = _dayService.StartingMinutes;
            _maxMinutes = _dayService.StartingMinutes;

            _phaseSubscription = phaseSubscriber.Subscribe(evt =>
            {
                if (_phaseLabel != null)
                    _phaseLabel.text = evt.Phase.ToString();
            });
            _minutesSubscription = minutesSubscriber.Subscribe(_ => RefreshTime());
            SetVisible(!input.IsZoomMode);
            _zoomSubscription = zoomSubscriber.Subscribe(message => SetVisible(!message.IsActive));

            if (_phaseLabel != null)
                _phaseLabel.text = _dayService.Phase.ToString();

            RefreshTime();
        }

        private void SetVisible(bool visible)
        {
            _timeText.transform.parent.gameObject.SetActive(visible);
            _minuteHand.parent.gameObject.SetActive(visible);
        }

        private void RefreshTime()
        {
            if (_dayService == null) return;
            int currentTotalMinutes = GetCurrentTotalMinutes(_dayService.RemainingMinutes);
            UpdateTimeText(currentTotalMinutes);
            UpdateClockHands(currentTotalMinutes);
        }

        private int GetCurrentTotalMinutes(int remainingMinutes)
        {
            int elapsedMinutes = _dayService.DayMinutes - remainingMinutes;
            return _dayService.StartMinutes + elapsedMinutes;
        }

        private void UpdateTimeText(int currentTotalMinutes)
        {
            if (_timeText == null) return;
            int hours = currentTotalMinutes / 60;
            int mins = currentTotalMinutes % 60;
            _timeText.text = $"{hours}:{mins:D2}";
        }

        private void UpdateClockHands(int currentTotalMinutes)
        {
            int hours = currentTotalMinutes / 60;
            int mins = currentTotalMinutes % 60;

            float minuteAngle = mins * 6f;
            float hourAngle = (hours % 12) * 30f + mins * 0.5f;

            if (_minuteHand != null)
                _minuteHand.localEulerAngles = new Vector3(0f, 0f, -minuteAngle);

            if (_hourHand != null)
                _hourHand.localEulerAngles = new Vector3(0f, 0f, -hourAngle);
        }

        private void OnDestroy()
        {
            _phaseSubscription?.Dispose();
            _minutesSubscription?.Dispose();
            _zoomSubscription?.Dispose();
        }
    }
}