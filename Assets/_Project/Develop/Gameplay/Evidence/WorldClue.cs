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
            SetCollectedOutline(false);
        }

        private void SetCollectedOutline(bool collected)
        {
            _sprite.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetFloat(ProgressId, collected ? 1f : 0f);
            _sprite.SetPropertyBlock(_propertyBlock);
        }

        public bool Collect(EvidenceService evidenceService, DayService dayService)
        {
            if (IsCollected)
                return false;
            if (!evidenceService.HasClue(clue) && !dayService.TrySpendClueTime(IsPickup))
                return false;

            SetCollectedOutline(true);
            IsCollected = true;
            var collected = evidenceService.Collect(clue, transform.position, sourceSprite: IsPickup ? _sprite.sprite : null);
            _collider.enabled = false;
            if (IsPickup)
                gameObject.SetActive(false);

            return collected;
        }
    }
}
