using _Project.Develop.Gameplay.Input;

namespace _Project.Develop.Gameplay.Evidence
{
    public interface IWorldClue
    {
        bool IsCollected { get; }
        bool CanCollect(SkillType? activeSkill);
        bool Collect(EvidenceService evidenceService);
    }
}
