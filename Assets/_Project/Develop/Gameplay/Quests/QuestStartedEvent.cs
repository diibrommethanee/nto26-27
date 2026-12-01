using _Project.Develop.Data.Questing.Quests;

namespace _Project.Develop.Gameplay.Quests
{
    public readonly struct QuestStartedEvent
    {
        public Quest Quest { get; }

        public QuestStartedEvent(Quest quest)
        {
            Quest = quest;
        }
    }
}
