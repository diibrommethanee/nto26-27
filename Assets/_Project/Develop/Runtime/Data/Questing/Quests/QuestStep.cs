using System;
using _Project.Develop.Data.Questing.Rewards;
using NaughtyAttributes;

namespace _Project.Develop.Data.Questing.Quests
{
    [Serializable]
    public class QuestStep
    {
        [UnityEngine.HideInInspector] public string id;
        public string title;

        [AllowNesting, ShowIf(nameof(UsesObjectTarget))] public QuestTarget target;
        public QuestEventType eventType;
        [AllowNesting, ShowIf(nameof(UsesUnlockTarget))] public UnlockTarget unlockTarget;

        [AllowNesting, HideIf(nameof(UsesUnlockTarget)), MinValue(1)] public int requiredAmount = 1;

        public bool UsesUnlockTarget => eventType == QuestEventType.TargetUnlocked;
        public bool UsesObjectTarget => eventType is QuestEventType.NpcInteracted or QuestEventType.NpcTalked
            or QuestEventType.ClueCollected or QuestEventType.HypothesisCollected or QuestEventType.HypothesisPassed;
        public int RequiredAmount => UsesUnlockTarget ? 1 : requiredAmount;
    }
}
