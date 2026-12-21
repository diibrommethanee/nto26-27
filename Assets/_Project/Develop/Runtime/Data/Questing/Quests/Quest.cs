using System.Collections.Generic;
using _Project.Develop.Data.Evidence;
using _Project.Develop.Data.Questing.Rewards;
using _Project.Develop.Data.Surfaces;
using UnityEngine;

namespace _Project.Develop.Data.Questing.Quests
{
    [CreateAssetMenu(fileName = "Quest", menuName = "Configs/Questing/Quest")]
    public class Quest : ScriptableObject
    {
        public string questName;
        
        [TextArea] public string description;
        public List<QuestStep> steps = new();
        public QuestReward reward = new();
        public Quest nextQuest;

        public Hypothesis InvestigationPage =>
            steps.Find(step => step.eventType == QuestEventType.HypothesisPassed)?.target as Hypothesis;

        [Space(5)] public SurfaceStyle surfaceStyle;

#if UNITY_EDITOR
        private void OnValidate()
        {
            var ids = new HashSet<string>();
            foreach (var step in steps)
            {
                if (!string.IsNullOrWhiteSpace(step.id) && ids.Add(step.id))
                    continue;

                step.id = System.Guid.NewGuid().ToString("N");
                ids.Add(step.id);
            }
        }
#endif
    }
}
