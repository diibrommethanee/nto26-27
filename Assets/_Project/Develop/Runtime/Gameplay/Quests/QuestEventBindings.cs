using _Project.Develop.Data.Questing.Quests;
using _Project.Develop.Data.Questing.Rewards;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Player.Abilities;
using _Project.Develop.Data.Evidence;
using _Project.Develop.Gameplay.Evidence;
using _Project.Develop.Gameplay.Npc;
using _Project.Develop.Gameplay.Dialogue;
using _Project.Develop.Gameplay.Timeline;
using Cysharp.Threading.Tasks;
using System;
using _Project.Develop.Data;
using System.Collections.Generic;
using MessagePipe;
using VContainer.Unity;
using UnityEngine;

namespace _Project.Develop.Gameplay.Quests
{
    public class QuestEventBindings : IInitializable, ILateTickable, IDisposable
    {
        private readonly QuestService _quests;
        private readonly EvidenceService _evidence;
        private readonly List<IDisposable> _subscriptions = new();
        private readonly DialogueRunner _dialogue;
        private readonly QuestVisibility[] _visibility;
        private readonly WorldClue[] _worldClues;
        private readonly IPublisher<ForceDayPhase> _phases;
        private readonly ICheckpointService _checkpoints;
        private bool _dirty = true;
        private bool _savePending;

        public QuestEventBindings(QuestService quests, EvidenceService evidence,
            ISubscriber<NpcInteractedEvent> npc, ISubscriber<NpcTalkedEvent> talked,
            ISubscriber<StartQuestEvent> starts, ISubscriber<QuestEventType> actions,
            ISubscriber<UnlockTarget> unlocks, ISubscriber<ZoomModeChanged> zoom,
            ISubscriber<SelectedSkillChanged> skills, DialogueRunner dialogue,
            QuestVisibility[] visibility, WorldClue[] worldClues,
            IPublisher<ForceDayPhase> phases, ICheckpointService checkpoints,
            ISubscriber<DialogueEnded> dialogueEnded, ISubscriber<QuestCompletedEvent> completed)
        {
            _quests = quests;
            _evidence = evidence;
            _dialogue = dialogue;
            _visibility = visibility;
            _worldClues = worldClues;
            _phases = phases;
            _checkpoints = checkpoints;
            _subscriptions.Add(dialogueEnded.Subscribe(_ => Invalidate()));
            _subscriptions.Add(completed.Subscribe(evt =>
            {
                _savePending |= evt.Quest.InvestigationPage != null && evt.Quest.nextQuest == null;
                Invalidate();
            }));
            _subscriptions.Add(npc.Subscribe(evt => quests.UpdateProgress(QuestEventType.NpcInteracted, evt.Npc)));
            _subscriptions.Add(talked.Subscribe(evt => quests.UpdateProgress(QuestEventType.NpcTalked, evt.Npc)));
            _subscriptions.Add(starts.Subscribe(evt => quests.StartQuest(evt.Quest)));
            _subscriptions.Add(actions.Subscribe(action => quests.UpdateProgress(action)));
            _subscriptions.Add(unlocks.Subscribe(_ => quests.UpdateProgress(QuestEventType.TargetUnlocked)));
            _subscriptions.Add(zoom.Subscribe(mode =>
            {
                if (mode.IsActive) quests.UpdateProgress(QuestEventType.OverviewOpened);
            }));
            _subscriptions.Add(skills.Subscribe(skill =>
            {
                if (!skill.IsActive) return;
                quests.UpdateProgress(skill.Skill == SkillType.Hearing ? QuestEventType.HearingUsed : QuestEventType.SmellUsed);
            }));
        }

        public void Initialize()
        {
            _quests.ActiveTargetsChanged += Invalidate;
            _evidence.Restored += OnRestored;
            _evidence.ClueCollected += OnClueCollected;
            _evidence.HypothesisUnlocked += OnHypothesisUnlocked;
            _evidence.HypothesisPassed += OnHypothesisPassed;
        }

        private void Invalidate() => _dirty = true;

        private void OnRestored()
        {
            foreach (var item in _worldClues)
                item.Restore(_evidence);
            Invalidate();
        }

        public void LateTick()
        {
            if (!_dirty || _dialogue.IsRunning) return;
            _dirty = false;
            _quests.AdvanceChain();
            foreach (var progress in _quests.ActiveQuests)
            {
                if (progress.CurrentStep.Data.eventType == QuestEventType.DayEnded)
                    _phases.Publish(new ForceDayPhase(DayPhase.Evening));
            }

            foreach (var view in _visibility)
                view.Refresh(_quests, _evidence);

            if (!_savePending || _dirty) return;
            _savePending = false;
            _checkpoints.SaveAsync().AsUniTask().Forget();
        }

        private void OnClueCollected(Clue clue, Vector3? world, Vector2? board)
        {
            Invalidate();
            _quests.UpdateProgress(QuestEventType.ClueCollected, clue);
        }

        private void OnHypothesisUnlocked(Hypothesis hypothesis) =>
            _quests.UpdateProgress(QuestEventType.HypothesisCollected, hypothesis);

        private void OnHypothesisPassed(Hypothesis hypothesis)
        {
            Invalidate();
            _quests.UpdateProgress(QuestEventType.HypothesisPassed, hypothesis);
        }

        public void Dispose()
        {
            _quests.ActiveTargetsChanged -= Invalidate;
            _evidence.Restored -= OnRestored;
            _evidence.ClueCollected -= OnClueCollected;
            _evidence.HypothesisUnlocked -= OnHypothesisUnlocked;
            _evidence.HypothesisPassed -= OnHypothesisPassed;

            foreach (var subscription in _subscriptions)
                subscription.Dispose();

            _subscriptions.Clear();
        }
    }
}
