using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Timeline;

namespace _Project.Develop.Gameplay.Evidence
{
    public interface IWorldClue
    {
        bool IsCollected { get; }
        bool CanCollect(SkillType? activeSkill);
        bool Collect(EvidenceService evidenceService, DayService dayService);
    }
}
