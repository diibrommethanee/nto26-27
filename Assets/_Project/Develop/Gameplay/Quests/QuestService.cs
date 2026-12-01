using _Project.Develop.Data.Questing.Quests;
using _Project.Develop.Data.Questing.Rewards;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Player.Abilities;
using _Project.Develop.Data.Evidence;
using _Project.Develop.Gameplay.Evidence;
using _Project.Develop.Gameplay.Npc;
using System;
using _Project.Develop.Data;
using System.Collections.Generic;
using System.Linq;
using MessagePipe;
using VContainer.Unity;
using UnityEngine;

namespace _Project.Develop.Gameplay.Quests
{
    public class QuestService : ISavable, IAfterRestore, IInitializable, IDisposable
    {
        private readonly List<QuestProgress> _activeQuests = new();
        private readonly List<QuestProgress> _completedQuests = new();

        private readonly List<IDisposable> _subscriptions = new();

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
            _questsAtDayStart ??= _completedQuests.Count;
            foreach (var progress in _activeQuests.ToArray())
                if (progress.Data.countExistingEvidence) FinishSatisfiedSteps(progress);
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

        public QuestService(ISubscriber<NpcInteractedEvent> npcSubscriber,
            ISubscriber<NpcTalkedEvent> talkedSubscriber,
            ISubscriber<StartQuestEvent> startQuestSubscriber,
            ISubscriber<QuestEventType> actions, ISubscriber<UnlockTarget> unlocks,
            ISubscriber<ZoomModeChanged> zoom, ISubscriber<SelectedSkillChanged> skills,
            Progression progression,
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

            _subscriptions.Add(npcSubscriber.Subscribe(OnNpcInteracted));
            _subscriptions.Add(talkedSubscriber.Subscribe(OnNpcTalked));
            _subscriptions.Add(startQuestSubscriber.Subscribe(OnStartQuest));
            _subscriptions.Add(actions.Subscribe(action => UpdateProgress(action)));
            _subscriptions.Add(unlocks.Subscribe(_ => UpdateProgress(QuestEventType.TargetUnlocked)));
            _subscriptions.Add(zoom.Subscribe(mode =>
            {
                if (mode.IsActive) UpdateProgress(QuestEventType.OverviewOpened);
            }));
            _subscriptions.Add(skills.Subscribe(skill =>
            {
                if (skill.IsActive)
                    UpdateProgress(skill.Skill == SkillType.Hearing ? QuestEventType.HearingUsed : QuestEventType.SmellUsed);
            }));
        }

        public void OnStartQuest(StartQuestEvent evt)
        {
            if (!StartQuest(evt.Quest)) Debug.Log("Quest not started");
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
            Debug.Log("Quest removed");
        }

        private void OnNpcInteracted(NpcInteractedEvent evt)
        {
            UpdateProgress(QuestEventType.NpcInteracted, evt.Npc);
        }

        private void OnNpcTalked(NpcTalkedEvent evt)
        {
            UpdateProgress(QuestEventType.NpcTalked, evt.Npc);
        }

        private void OnClueCollected(Clue clue, Vector3? sourceWorldPosition, Vector2? boardPosition)
        {
            UpdateProgress(QuestEventType.ClueCollected, clue);
        }

        private void OnHypothesisUnlocked(Hypothesis hypothesis)
        {
            UpdateProgress(QuestEventType.HypothesisCollected, hypothesis);
        }

        private void OnHypothesisPassed(Hypothesis hypothesis)
        {
            UpdateProgress(QuestEventType.HypothesisPassed, hypothesis);
        }

        private void UpdateProgress(QuestEventType eventType, QuestTarget target = null)
        {
            _pendingEvents.Enqueue((eventType, target));
            if (_processingEvents) return;

            _processingEvents = true;
            try
            {
                while (_pendingEvents.TryDequeue(out var evt))
                {
                    bool changed = false;
                    foreach (var quest in _activeQuests.AsEnumerable().Reverse())
                    {
                        if (!_activeQuests.Contains(quest)) continue;
                        if (evt.Type == QuestEventType.TargetUnlocked)
                        {
                            changed |= FinishSatisfiedSteps(quest);
                        }
                        else if (quest.CurrentStep is { } step && step.TryComplete(evt.Type, evt.Target))
                        {
                            FinishStep(quest);
                            FinishSatisfiedSteps(quest);
                            changed = true;
                        }
                    }
                    if (changed) ActiveTargetsChanged?.Invoke();
                }
            }
            finally
            {
                _processingEvents = false;
            }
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

            return quest.countExistingEvidence && step.RequiredAmount == 1 && (step.eventType switch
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

            _rewards.Apply(quest.Data.reward);
            
            Track(quest);
            _questCompletedPublisher.Publish(
                new QuestCompletedEvent(quest.Data));
        }

        public void Dispose()
        {
            _evidence.ClueCollected -= OnClueCollected;
            _evidence.HypothesisUnlocked -= OnHypothesisUnlocked;
            _evidence.HypothesisPassed -= OnHypothesisPassed;

            foreach (var subscription in _subscriptions)
                subscription.Dispose();

            _subscriptions.Clear();
        }

        public void Initialize()
        {
            _evidence.ClueCollected += OnClueCollected;
            _evidence.HypothesisUnlocked += OnHypothesisUnlocked;
            _evidence.HypothesisPassed += OnHypothesisPassed;
        }
    }
}
