using _Project.Develop.Data.Evidence;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.NPC;
using _Project.Develop.Gameplay.Timeline;
using UnityEngine;

namespace _Project.Develop.Gameplay.Evidence
{
    public enum ClueSkillRequirement
    {
        None,
        Smell,
        Hearing
    }
    
    public class WorldClue : MonoBehaviour, IWorldClue
    {
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");

        [SerializeField] private Clue clue;
        [SerializeField] private ClueSkillRequirement requiredSkill;
        [SerializeField] private NpcInteract autoDialogueNpc;

        private SpriteRenderer _sprite;
        private Collider2D _collider;

        private MaterialPropertyBlock _propertyBlock;

        public bool IsCollected { get; private set; }
        public bool IsPickup => clue.type == ClueType.Collectible;
        public ClueSkillRequirement RequiredSkill => requiredSkill;
        public NpcInteract AutoDialogueNpc => autoDialogueNpc;

        public bool CanCollect(SkillType? activeSkill)
        {
            if (IsCollected) return false;

            return requiredSkill switch
            {
                ClueSkillRequirement.None => true,
                ClueSkillRequirement.Smell => activeSkill == SkillType.Smell,
                ClueSkillRequirement.Hearing => activeSkill == SkillType.Hearing,
                _ => false
            };
        }

        private void Awake()
        {
            _sprite = GetComponent<SpriteRenderer>();
            _collider = GetComponent<Collider2D>();

            _propertyBlock = new MaterialPropertyBlock();
            ApplyCollectedState();
        }

        private void ApplyCollectedState()
        {
            _sprite.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetFloat(ProgressId, IsCollected ? 1f : 0f);
            _sprite.SetPropertyBlock(_propertyBlock);
            _collider.enabled = !IsCollected;
        }

        internal bool ShouldHide(EvidenceService evidence) => IsPickup && evidence.HasClue(clue);

        internal void Restore(EvidenceService evidence)
        {
            var wasCollected = IsCollected;
            IsCollected = evidence.HasClue(clue);
            // Inactive quest objects may not have run Awake yet.
            if (_sprite != null) ApplyCollectedState();
            if (IsPickup && (IsCollected || wasCollected))
                gameObject.SetActive(!IsCollected);
        }

        public bool Collect(EvidenceService evidenceService, DayService dayService)
        {
            if (IsCollected)
                return false;
            if (!evidenceService.HasClue(clue) && !dayService.TrySpendClueTime(IsPickup))
                return false;

            IsCollected = true;
            ApplyCollectedState();
            var collected = evidenceService.Collect(clue, transform.position, sourceSprite: IsPickup ? _sprite.sprite : null);
            if (IsPickup)
                gameObject.SetActive(false);

            return collected;
        }
    }
}
