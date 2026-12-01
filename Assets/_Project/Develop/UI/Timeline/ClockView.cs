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
        private IDisposable _zoomSubscription;
        private const float RollDuration = 0.55f;

        private int _displayedDay;
        private int _targetMinutes;
        private float _displayedMinutes;
        private float _rollSpeed;

        [Inject]
        public void Construct(DayService dayService, ISubscriber<DayPhaseChanged> phaseSubscriber,
            InputController input,
            ISubscriber<ZoomModeChanged> zoomSubscriber)
        {
            _dayService = dayService;

            _phaseSubscription = phaseSubscriber.Subscribe(evt =>
            {
                if (_phaseLabel != null)
                    _phaseLabel.text = evt.Phase.ToString();
            });
            SetVisible(!input.IsZoomMode);
            _zoomSubscription = zoomSubscriber.Subscribe(message => SetVisible(!message.IsActive));

            if (_phaseLabel != null)
                _phaseLabel.text = _dayService.Phase.ToString();

            ResetTime(CurrentTotalMinutes);
        }

        private void SetVisible(bool visible)
        {
            _timeText.transform.parent.gameObject.SetActive(visible);
            _minuteHand.parent.gameObject.SetActive(visible);
        }

        private int CurrentTotalMinutes =>
            _dayService.StartMinutes + _dayService.DayMinutes - _dayService.RemainingMinutes;

        private void Update()
        {
            int currentMinutes = CurrentTotalMinutes;
            if (_displayedDay != _dayService.DayNumber)
            {
                ResetTime(currentMinutes);
                return;
            }

            if (_targetMinutes != currentMinutes)
            {
                _targetMinutes = currentMinutes;
                _rollSpeed = Mathf.Max(30f, Mathf.Abs(_targetMinutes - _displayedMinutes) / RollDuration);
            }

            if (_displayedMinutes == _targetMinutes)
                return;

            int previousMinute = Mathf.FloorToInt(_displayedMinutes);
            _displayedMinutes = Mathf.MoveTowards(_displayedMinutes, _targetMinutes, _rollSpeed * Time.unscaledDeltaTime);
            int minute = Mathf.FloorToInt(_displayedMinutes);
            if (minute != previousMinute)
                UpdateTimeText(minute);
            UpdateClockHands(_displayedMinutes);
        }

        private void ResetTime(int minutes)
        {
            _displayedDay = _dayService.DayNumber;
            _targetMinutes = minutes;
            _displayedMinutes = minutes;
            UpdateTimeText(minutes);
            UpdateClockHands(minutes);
        }

        private void UpdateTimeText(int currentTotalMinutes)
        {
            if (_timeText == null) return;
            int hours = currentTotalMinutes / 60;
            int mins = currentTotalMinutes % 60;
            _timeText.text = $"{hours}:{mins:D2}";
        }

        private void UpdateClockHands(float currentTotalMinutes)
        {
            float minuteAngle = currentTotalMinutes % 60f * 6f;
            float hourAngle = currentTotalMinutes % 720f * 0.5f;

            if (_minuteHand != null)
                _minuteHand.localEulerAngles = new Vector3(0f, 0f, -minuteAngle);

            if (_hourHand != null)
                _hourHand.localEulerAngles = new Vector3(0f, 0f, -hourAngle);
        }

        private void OnDestroy()
        {
            _phaseSubscription?.Dispose();
            _zoomSubscription?.Dispose();
        }
    }
}