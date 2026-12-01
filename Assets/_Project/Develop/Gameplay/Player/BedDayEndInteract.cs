using System;
using MessagePipe;
using _Project.Develop.Gameplay.Timeline;
using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.Player
{
    [RequireComponent(typeof(Collider2D))]
    public class BedDayEndInteract : MonoBehaviour, IInteractable
    {
        private DayService _dayService;
        private Collider2D _interactionZone;
        private IDisposable _phaseSubscription;

        public bool IsAvailable { get; private set; }
        public event Action<bool> AvailabilityChanged;

        [Inject]
        private void Construct(DayService dayService, IBufferedSubscriber<DayPhaseChanged> phases)
        {
            _dayService = dayService;
            _interactionZone = GetComponent<Collider2D>();
            SetAvailability(dayService.Phase);
            _phaseSubscription = phases.Subscribe(change => SetAvailability(change.Phase));
        }

        private void SetAvailability(DayPhase phase)
        {
            IsAvailable = phase == DayPhase.Evening;
            _interactionZone.enabled = IsAvailable;
            AvailabilityChanged?.Invoke(IsAvailable);
        }

        internal Vector3 GetApproachPoint(Vector3 playerPosition, float stoppingDistance)
        {
            var bounds = _interactionZone.bounds;
            var inset = Mathf.Max(.5f, stoppingDistance * 2f);
            return Vector3.MoveTowards(bounds.ClosestPoint(playerPosition), bounds.center, inset);
        }

        internal bool Contains(Collider2D playerCollider) =>
            _interactionZone.Distance(playerCollider).isOverlapped;

        private void OnDestroy() => _phaseSubscription?.Dispose();

        public void Interact() => _dayService.TryEndDay();
    }
}