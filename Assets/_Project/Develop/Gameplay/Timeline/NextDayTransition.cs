using System.Threading.Tasks;
using _Project.Develop.Data;
using _Project.Develop.Data.Questing.Quests;
using MessagePipe;
using _Project.Develop.Gameplay.Npc;
using _Project.Develop.Gameplay.Quests;
using _Project.Develop.Gameplay.Evidence;

namespace _Project.Develop.Gameplay.Timeline
{
    public class NextDayTransition
    {
        private readonly DayService _day;
        private readonly ICheckpointService _checkpoints;

        private readonly NpcStates _npcs;
        private readonly QuestService _quests;
        private readonly EvidenceService _evidence;
        private readonly IPublisher<QuestEventType> _questActions;

        public NextDayTransition(DayService day, ICheckpointService checkpoints, NpcStates npcs,
            QuestService quests, EvidenceService evidence, IPublisher<QuestEventType> questActions)
        {
            _npcs = npcs;
            _quests = quests;
            _evidence = evidence;
            _day = day;
            _checkpoints = checkpoints;
            _questActions = questActions;
        }

        public async Task<bool> StartAsync()
        {
            if (!_day.TryStartNextDay()) return false;
            _npcs.StartNewDay();
            _questActions.Publish(QuestEventType.DayEnded);
            _quests.BeginDay();
            _evidence.BeginDay();
            await _checkpoints.SaveAsync();
            return true;
        }
    }
}
