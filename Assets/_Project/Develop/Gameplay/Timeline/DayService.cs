using _Project.Develop.Data.Timeline;
using System;
using _Project.Develop.Gameplay.Train;
using _Project.Develop.Gameplay.Tea;
using MessagePipe;
using VContainer.Unity;

namespace _Project.Develop.Gameplay.Timeline
{
    public enum DayPhase
    {
        Morning,
        Daytime,
        Evening,
        Ending
    }

    public class DayService : _Project.Develop.Data.ISavable, _Project.Develop.Data.IAfterRestore, IInitializable, IDisposable
    {
        private readonly TrainMovement _train;
        private readonly DaySettings _settings;

        private readonly ISubscriber<ForceDayPhase> _forcePhase;
        private readonly IBufferedPublisher<DayPhaseChanged> _phaseChanged;
        private readonly IBufferedPublisher<RemainingMinutesChanged> _minutesChanged;
        private readonly NextDayBuffService _buffService;
        private IDisposable _forcePhaseSubscription;

        public DayService(ISubscriber<ForceDayPhase> forcePhase, IBufferedPublisher<DayPhaseChanged> phaseChanged,
            IBufferedPublisher<RemainingMinutesChanged> minutesChanged,
            NextDayBuffService buffService, DaySettings settings, TrainMovement train)
        {
            _forcePhase = forcePhase;
            _phaseChanged = phaseChanged;
            _minutesChanged = minutesChanged;
            _buffService = buffService;
            _settings = settings;
            _train = train;
            RemainingMinutes = settings.startingMinutes;
            _minutesChanged.Publish(new RemainingMinutesChanged(RemainingMinutes));
        }

        public void Initialize()
        {
            _buffService.ApplyPendingForNewDay();
            _forcePhaseSubscription = _forcePhase.Subscribe(OnForcePhase);
            _phaseChanged.Publish(new DayPhaseChanged(Phase));
        }

        private void SetPhase(DayPhase phase)
        {
            Phase = phase;
            _phaseChanged.Publish(new DayPhaseChanged(phase));
        }

        public void Dispose() => _forcePhaseSubscription?.Dispose();

        private void OnForcePhase(ForceDayPhase message)
        {
            if (message.Phase is DayPhase.Daytime or DayPhase.Evening)
                AdvanceTo(message.Phase);
        }

        [_Project.Develop.Data.Save] public int DayNumber { get; private set; } = 1;
        [_Project.Develop.Data.Save] public DayPhase Phase { get; private set; } = DayPhase.Morning;
        [_Project.Develop.Data.Save] public int RemainingMinutes { get; private set; }
        public int StartingMinutes => _settings.startingMinutes;
        public int DayMinutes => _settings.startingMinutes;
        public int StartMinutes => _settings.startingMinutes;

        public void AfterRestore() => _phaseChanged.Publish(new DayPhaseChanged(Phase));

        public bool TrySpendDialogueTime() =>
            TrySpendMinutes(_buffService.DialoguePointCostOverride ?? _settings.dialogueCostMinutes);

        public bool TrySpendAbilityTime() => TrySpendMinutes(_settings.abilityCostMinutes);

        public bool TrySpendClueTime(bool isPickup) =>
            TrySpendMinutes(isPickup ? _settings.pickupCostMinutes : _settings.traceCostMinutes);

        private bool TrySpendMinutes(int minutes)
        {
            if (minutes <= 0 || minutes > RemainingMinutes || Phase == DayPhase.Ending)
                return false;

            RemainingMinutes -= minutes;
            _train.AdvanceTravel(minutes);
            _minutesChanged.Publish(new RemainingMinutesChanged(RemainingMinutes));
            UpdatePhaseFromTimeSpent();
            return true;
        }

        private void UpdatePhaseFromTimeSpent()
        {
            var spentMinutes = _settings.startingMinutes - RemainingMinutes;
            if (spentMinutes >= 2 * _settings.minutesPerPhase)
                AdvanceTo(DayPhase.Evening);
            else if (spentMinutes >= _settings.minutesPerPhase)
                AdvanceTo(DayPhase.Daytime);
        }

        private void AdvanceTo(DayPhase phase)
        {
            if (phase > Phase) SetPhase(phase);
        }

        public bool TryAdvancePhase()
        {
            var next = Phase switch
            {
                DayPhase.Morning => DayPhase.Daytime,
                DayPhase.Daytime => DayPhase.Evening,
                _ => Phase
            };

            if (next == Phase)
                return false;

            SetPhase(next);
            return true;
        }

        public bool TryEndDay()
        {
            if (Phase != DayPhase.Evening)
                return false;

            SetPhase(DayPhase.Ending);
            return true;
        }

        internal bool TryStartNextDay()
        {
            if (Phase != DayPhase.Ending)
                return false;

            DayNumber++;
            RemainingMinutes = _settings.startingMinutes;
            _minutesChanged.Publish(new RemainingMinutesChanged(RemainingMinutes));
            _buffService.ApplyPendingForNewDay();
            SetPhase(DayPhase.Morning);
            return true;
        }
    }
}






