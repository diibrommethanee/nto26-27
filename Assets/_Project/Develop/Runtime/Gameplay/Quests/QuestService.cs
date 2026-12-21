using _Project.Develop.Data.Questing.Quests;
using _Project.Develop.Data.Evidence;
using _Project.Develop.Gameplay.Evidence;
using System;
using _Project.Develop.Data;
using System.Collections.Generic;
using System.Linq;
using MessagePipe;

namespace _Project.Develop.Gameplay.Quests
{
    public class QuestService : ISavable, IAfterRestore
    {
        private readonly List<QuestProgress> _activeQuests = new();
        private readonly List<QuestProgress> _completedQuests = new();
        private readonly Queue<Quest> _followUps = new();

        private readonly QuestRewards _rewards;
        private readonly Progression _progression;
        private readonly Queue<(QuestEventType Type, QuestTarget Target)> _pendingEvents = new();
        private bool _processingEvents;
        private readonly EvidenceService _evidence;
        private readonly IPublisher<QuestStepCompletedEvent> _stepCompletedPublisher;
        private readonly IPublisher<QuestCompletedEvent> _questCompletedPublisher;
        private readonly IPublisher<QuestStartedEvent> _questStartedPublisher;

        public IReadOnlyList<QuestProgress> ActiveQuests { get; }
        public IReadOnlyList<QuestProgress> CompletedQuests { get; }

        private int? _questsAtDayStart;

        [Save] private int QuestsAtDayStart
        {
            get => _questsAtDayStart ?? 0;
            set => _questsAtDayStart = value;
        }

        public IEnumerable<QuestProgress> CompletedToday => _completedQuests.Skip(QuestsAtDayStart);
        internal void BeginDay() => _questsAtDayStart = _completedQuests.Count;

        private IEnumerable<QuestProgress> AllQuests => _activeQuests.Concat(_completedQuests);
        private QuestProgress DefaultTrackedQuest => _activeQuests.LastOrDefault() ?? _completedQuests.LastOrDefault();

        public QuestProgress TrackedQuest { get; private set; }
        public event Action ActiveTargetsChanged;
        public event Action<QuestProgress> TrackedQuestChanged;

        private void Track(QuestProgress progress)
        {
            TrackedQuest = progress;
            TrackedQuestChanged?.Invoke(progress);
        }

        public void TrackNextActiveQuest()
        {
            if (_activeQuests.Count == 0) return;

            int nextIndex = (_activeQuests.IndexOf(TrackedQuest) + 1) % _activeQuests.Count;
            var next = _activeQuests[nextIndex];
            if (next != TrackedQuest) Track(next);
        }

        private string _restoredTrackedKey;

        [Save] private string TrackedQuestKey
        {
            get => TrackedQuest == null ? null : CheckpointCatalog.Instance.Key(TrackedQuest.Data);
            set => _restoredTrackedKey = value;
        }

        public void AfterRestore()
        {
            _followUps.Clear();
            foreach (var progress in _completedQuests)
                QueueFollowUp(progress.Data);
            _questsAtDayStart ??= _completedQuests.Count;
            foreach (var progress in _activeQuests.ToArray())
                if (progress.Data.InvestigationPage != null) FinishSatisfiedSteps(progress);
            var tracked = _restoredTrackedKey == null ? null : AllQuests
                .FirstOrDefault(quest => CheckpointCatalog.Instance.Key(quest.Data) == _restoredTrackedKey);
            _restoredTrackedKey = null;
            Track(tracked ?? DefaultTrackedQuest);
            ActiveTargetsChanged?.Invoke();
        }

        [Save] private Dictionary<string, int[]> SavedQuests
        {
            get => AllQuests.ToDictionary(
                quest => CheckpointCatalog.Instance.Key(quest.Data),
                quest => quest.Capture());
            set
            {
                var active = new List<QuestProgress>();
                var completed = new List<QuestProgress>();
                foreach (var pair in value)
                {
                    var quest = CheckpointCatalog.Instance.Resolve<Quest>(pair.Key);
                    var progress = QuestProgress.FromCheckpoint(quest, pair.Value);
                    if (progress.IsCompleted)
                        completed.Add(progress);
                    else
                        active.Add(progress);
                }

                _activeQuests.Clear();
                _activeQuests.AddRange(active);
                _completedQuests.Clear();
                _completedQuests.AddRange(completed);
            }
        }

        public QuestService(Progression progression,
            IPublisher<QuestStepCompletedEvent> stepCompletedPublisher,
            IPublisher<QuestCompletedEvent> questCompletedPublisher,
            IPublisher<QuestStartedEvent> questStartedPublisher,
            EvidenceService evidence, QuestRewards rewards)
        {
            ActiveQuests = _activeQuests.AsReadOnly();
            CompletedQuests = _completedQuests.AsReadOnly();
            _rewards = rewards;
            _progression = progression;
            _evidence = evidence;
            _stepCompletedPublisher = stepCompletedPublisher;
            _questCompletedPublisher = questCompletedPublisher;
            _questStartedPublisher = questStartedPublisher;
        }
        
        public bool StartQuest(Quest data)
        {
            if (data == null)
                return false;

            if (AllQuests.Any(progress => progress.Data == data))
                return false;

            var progress = new QuestProgress(data);
            if (progress.IsCompleted)
            {
                CompleteQuest(progress);
                return true;
            }

            _activeQuests.Add(progress);
            Track(progress);
            _questStartedPublisher.Publish(new QuestStartedEvent(data));
            FinishSatisfiedSteps(progress);
            ActiveTargetsChanged?.Invoke();
            return true;
        }

        public void RemoveQuest(Quest quest)
        {
            var removed = _activeQuests.RemoveAll(x => x.Data == quest);
            if (TrackedQuest?.Data == quest) Track(DefaultTrackedQuest);
            if (removed > 0) ActiveTargetsChanged?.Invoke();
        }

        internal void UpdateProgress(QuestEventType eventType, QuestTarget target = null)
        {
            _pendingEvents.Enqueue((eventType, target));
            if (_processingEvents) return;

            _processingEvents = true;
            try
            {
                while (_pendingEvents.TryDequeue(out var evt))
                {
                    // Rewards can remove or start quests while processing this event.
                    var snapshot = _activeQuests.ToArray();
                    bool changed = false;
                    for (int i = snapshot.Length - 1; i >= 0; i--)
                        changed |= ApplyEvent(snapshot[i], evt.Type, evt.Target);
                    if (changed) ActiveTargetsChanged?.Invoke();
                }
            }
            finally
            {
                _processingEvents = false;
            }
        }

        private bool ApplyEvent(QuestProgress quest, QuestEventType type, QuestTarget target)
        {
            if (!_activeQuests.Contains(quest)) return false;
            if (type == QuestEventType.TargetUnlocked) return FinishSatisfiedSteps(quest);
            if (quest.CurrentStep is not { } step || !step.TryComplete(type, target)) return false;

            FinishStep(quest);
            FinishSatisfiedSteps(quest);
            return true;
        }

        private bool FinishSatisfiedSteps(QuestProgress quest)
        {
            bool changed = false;
            while (_activeQuests.Contains(quest) && quest.CurrentStep is { } step && IsSatisfiedByProgress(quest.Data, step.Data))
            {
                step.RestoreAmount(step.Data.RequiredAmount);
                FinishStep(quest);
                changed = true;
            }
            return changed;
        }

        private bool IsSatisfiedByProgress(Quest quest, QuestStep step)
        {
            if (step.UsesUnlockTarget)
                return _progression.IsOpen(step.unlockTarget);

            return quest.InvestigationPage != null && step.RequiredAmount == 1 && (step.eventType switch
            {
                QuestEventType.ClueCollected => step.target is Clue clue && _evidence.HasClue(clue),
                QuestEventType.HypothesisCollected => step.target is Hypothesis page &&
                    _evidence.UnlockedHypotheses.Contains(page),
                QuestEventType.HypothesisPassed => step.target is Hypothesis hypothesis &&
                    _evidence.HasSolvedHypothesis(hypothesis),
                _ => false
            });
        }

        private void FinishStep(QuestProgress quest)
        {
            var step = quest.CurrentStep;
            quest.AdvanceStep();
            _stepCompletedPublisher.Publish(new QuestStepCompletedEvent(quest.Data, step.Data.id));
            if (quest.IsCompleted)
                CompleteQuest(quest);
            else
                Track(quest);
        }

        private void CompleteQuest(QuestProgress quest)
        {
            _activeQuests.Remove(quest);
            _completedQuests.Add(quest);
            QueueFollowUp(quest.Data);

            _rewards.Apply(quest.Data.reward);
            
            Track(quest);
            _questCompletedPublisher.Publish(
                new QuestCompletedEvent(quest.Data));
        }

        private void QueueFollowUp(Quest quest)
        {
            if (quest.nextQuest != null)
                _followUps.Enqueue(quest.nextQuest);
        }

        internal void AdvanceChain()
        {
            while (_followUps.TryDequeue(out var next))
                StartQuest(next);

            // Unlocking a page can itself advance a quest.
            foreach (var quest in AllQuests.ToArray())
                if (quest.Data.InvestigationPage is { } page)
                    _evidence.UnlockHypothesis(page);
        }
    }
}
