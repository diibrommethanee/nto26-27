using _Project.Develop.Data.Evidence;
using UnityEngine;
using _Project.Develop.Data.Surfaces;
using _Project.Develop.Gameplay.Evidence;
using _Project.Develop.Gameplay.Tea;

namespace _Project.Develop.Gameplay.Abilities.Hearing
{
    public class HearingSource : MonoBehaviour
    {
        [Min(0.1f)] public float radius = 7f;
        [Range(0f, 1f)] public float frequency = 0.68f;
        [Range(0.005f, 0.2f)] public float tolerance = 0.035f;
        [Min(0.1f)] public float holdSeconds = 1.1f;
        [TextArea] public string transcript;
        public Clue clue;
        public SurfaceStyle indicatorStyle;

        public bool CanHear(float distance, NextDayBuffService buffs, EvidenceService evidence) =>
            isActiveAndEnabled && distance <= buffs.AbilityRadius(radius) && !evidence.HasClue(clue);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
