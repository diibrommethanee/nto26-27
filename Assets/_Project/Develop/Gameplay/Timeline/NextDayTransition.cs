using System.Threading.Tasks;
using _Project.Develop.Data;
using _Project.Develop.Data.Questing.Quests;
using MessagePipe;
using _Project.Develop.Gameplay.Npc;

namespace _Project.Develop.Gameplay.Timeline
{
    public class NextDayTransition
    {
        private readonly DayService _day;
        private readonly ICheckpointService _checkpoints;

        private readonly NpcStates _npcs;
        private readonly IPublisher<QuestEventType> _questActions;

        public NextDayTransition(DayService day, ICheckpointService checkpoints, NpcStates npcs,
            IPublisher<QuestEventType> questActions)
        {
            _npcs = npcs;
            _day = day;
            _checkpoints = checkpoints;
            _questActions = questActions;
        }

        public async Task<bool> StartAsync()
        {
            if (!_day.TryStartNextDay()) return false;
            _npcs.StartNewDay();
            _questActions.Publish(QuestEventType.DayEnded);
            await _checkpoints.SaveAsync();
            return true;
        }
    }
}
