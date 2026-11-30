using System.Collections.Generic;
using UnityEngine;

namespace _Project.Develop.Gameplay.Environment
{
    [RequireComponent(typeof(AnimatorClickTrigger))]
    public class DraftWindow : MonoBehaviour
    {
        private static readonly int Open = Animator.StringToHash("Open");
        internal static readonly HashSet<DraftWindow> Active = new();

        [SerializeField] private DraftWindow partner;
        [SerializeField, Min(0f)] private float draftDepth = 6f;
        private Animator _animator;

        private void Awake() => _animator = GetComponent<Animator>();
        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        public bool IsOpen
        {
            get
            {
                var state = _animator.IsInTransition(0)
                    ? _animator.GetNextAnimatorStateInfo(0)
                    : _animator.GetCurrentAnimatorStateInfo(0);
                return state.shortNameHash == Open;
            }
        }

        public bool HasDraft => isActiveAndEnabled && IsOpen && partner && partner.isActiveAndEnabled && partner.IsOpen;

        public bool Contains(Vector3 position)
        {
            float a = transform.position.x;
            float b = partner.transform.position.x;
            float top = Mathf.Max(transform.position.y, partner.transform.position.y);
            float bottom = Mathf.Min(transform.position.y - draftDepth, partner.transform.position.y - partner.draftDepth);
            return position.x >= Mathf.Min(a, b) && position.x <= Mathf.Max(a, b)
                && position.y >= bottom && position.y <= top;
        }

        public float ExitX(float direction) => direction < 0
            ? Mathf.Min(transform.position.x, partner.transform.position.x)
            : Mathf.Max(transform.position.x, partner.transform.position.x);
    }
}
