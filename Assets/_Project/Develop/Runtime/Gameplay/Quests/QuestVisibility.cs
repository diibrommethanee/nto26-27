using System.Linq;
using _Project.Develop.Data.Evidence;
using _Project.Develop.Data.Questing.Quests;
using _Project.Develop.Gameplay.Evidence;
using NaughtyAttributes;
using UnityEngine;

namespace _Project.Develop.Gameplay.Quests
{
    [DisallowMultipleComponent]
    public class QuestVisibility : MonoBehaviour
    {
        [SerializeField] private Quest quest;
        [SerializeField] private bool afterCompletion;
        [SerializeField, Label("Step"), HideIf(nameof(afterCompletion)), Dropdown(nameof(Steps))]
        private string stepId;
        [SerializeField] private Clue requiredClue;

        private DropdownList<string> Steps()
        {
            var options = new DropdownList<string>();
            if (quest == null) return options;
            foreach (var step in quest.steps)
                if (step.eventType != QuestEventType.Empty)
                    options.Add(step.title, step.id);
            return options;
        }

        internal void Refresh(QuestService quests, EvidenceService evidence)
        {
            var matches = afterCompletion
                ? quests.CompletedQuests.Any(q => q.Data == quest)
                : quests.ActiveQuests.Any(q => q.Data == quest && q.CurrentStep.Data.id == stepId);
            gameObject.SetActive(matches &&
                (requiredClue == null || evidence.HasClue(requiredClue)) &&
                !(TryGetComponent<WorldClue>(out var item) && item.ShouldHide(evidence)));
        }
    }
}
