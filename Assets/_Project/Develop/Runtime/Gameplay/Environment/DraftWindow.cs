using System.Collections.Generic;
using UnityEngine;

namespace _Project.Develop.Gameplay.Environment
{
    [RequireComponent(typeof(AnimatorClickTrigger))]
    public class DraftWindow : MonoBehaviour
    {
        private static readonly int Open = Animator.StringToHash("Open");
        private static readonly HashSet<DraftWindow> Active = new();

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

        internal static bool TryGetSpan(Vector3 position, out float left, out float right)
        {
            left = float.PositiveInfinity;
            right = float.NegativeInfinity;
            foreach (var a in Active)
            {
                if (!a.IsOpen || a.transform.position.x > position.x)
                    continue;

                foreach (var b in Active)
                {
                    var start = a.transform.position;
                    var end = b.transform.position;
                    if (end.x <= start.x || end.x < position.x || !b.IsOpen)
                        continue;

                    if (position.y > Mathf.Max(start.y, end.y) ||
                        position.y < Mathf.Min(start.y - a.draftDepth, end.y - b.draftDepth))
                        continue;

                    left = Mathf.Min(left, start.x);
                    right = Mathf.Max(right, end.x);
                }
            }
            return left < right;
        }
    }
}
