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
using MessagePipe;
using VContainer.Unity;
using UnityEngine;

namespace _Project.Develop.Gameplay.Quests
{
    public class QuestEventBindings : IInitializable, IDisposable
    {
        private readonly QuestService _quests;
        private readonly EvidenceService _evidence;
        private readonly List<IDisposable> _subscriptions = new();

        public QuestEventBindings(QuestService quests, EvidenceService evidence,
            ISubscriber<NpcInteractedEvent> npc, ISubscriber<NpcTalkedEvent> talked,
            ISubscriber<StartQuestEvent> starts, ISubscriber<QuestEventType> actions,
            ISubscriber<UnlockTarget> unlocks, ISubscriber<ZoomModeChanged> zoom,
            ISubscriber<SelectedSkillChanged> skills)
        {
            _quests = quests;
            _evidence = evidence;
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
            _evidence.ClueCollected += OnClueCollected;
            _evidence.HypothesisUnlocked += OnHypothesisUnlocked;
            _evidence.HypothesisPassed += OnHypothesisPassed;
        }

        private void OnClueCollected(Clue clue, Vector3? world, Vector2? board) =>
            _quests.UpdateProgress(QuestEventType.ClueCollected, clue);

        private void OnHypothesisUnlocked(Hypothesis hypothesis) =>
            _quests.UpdateProgress(QuestEventType.HypothesisCollected, hypothesis);

        private void OnHypothesisPassed(Hypothesis hypothesis) =>
            _quests.UpdateProgress(QuestEventType.HypothesisPassed, hypothesis);

        public void Dispose()
        {
            _evidence.ClueCollected -= OnClueCollected;
            _evidence.HypothesisUnlocked -= OnHypothesisUnlocked;
            _evidence.HypothesisPassed -= OnHypothesisPassed;

            foreach (var subscription in _subscriptions)
                subscription.Dispose();

            _subscriptions.Clear();
        }
    }
}
