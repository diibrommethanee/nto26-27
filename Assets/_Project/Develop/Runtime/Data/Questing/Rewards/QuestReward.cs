using System;
using _Project.Develop.Data.Dialogue;
using _Project.Develop.Data.Npc;
using UnityEngine;

namespace _Project.Develop.Data.Questing.Rewards
{
    public enum UnlockTarget
    {
        [InspectorName("Mechanic/Hearing")] Hearing,
        [InspectorName("Mechanic/Smell")] Smell,
        [InspectorName("Mechanic/Notebook")] Notebook,
        [InspectorName("Mechanic/Tea")] Tea,
        [InspectorName("Mechanic/Overview")] Overview,
        [InspectorName("Carriage/Restaurant")] Restaurant,
        [InspectorName("Carriage/Kitchen")] Kitchen,
        [InspectorName("Carriage/Cabin")] Cabin,
        [InspectorName("Carriage/Baggage")] Baggage,
        [InspectorName("Carriage/Locomotive")] Locomotive
    }

    public enum FihReaction { None, InspectKitchen, Pace, ApproachPlayer }

    [Serializable]
    public class QuestReward
    {
        public UnlockTarget[] unlocks = Array.Empty<UnlockTarget>();
        public FihReaction fihReaction;
        public NpcData dialogueNpc;
        public DialogueDefinition dialogue;

        public NpcData moodNpc;
        [NaughtyAttributes.AllowNesting, NaughtyAttributes.ShowIf(nameof(HasMoodNpc))]
        [UnityEngine.Serialization.FormerlySerializedAs("moodIncrease")]
        public int moodValue;

        private bool HasMoodNpc => moodNpc != null;
    }
}
