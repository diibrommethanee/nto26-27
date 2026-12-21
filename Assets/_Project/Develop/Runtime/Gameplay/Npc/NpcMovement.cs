using UnityEngine;
using UnityEngine.AI;

namespace _Project.Develop.Gameplay.Npc
{
    public class NpcMovement : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField, Min(0.01f)] private float speed = 2f;
        [SerializeField] private Vector2 footOffset;

        private static readonly int Walking = Animator.StringToHash("Walking");
        private Vector3[] corners;
        private int nextCorner;
        private Vector3 initialScale;
        public bool IsMoving => corners != null;
        public Vector3 Feet => transform.position + (Vector3)footOffset;

        private void Awake() => initialScale = animator.transform.localScale;

        // Destination is a world-space point on the walkable floor.
        public bool MoveTo(Vector3 destination)
        {
            var feet = transform.position + (Vector3)footOffset;
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(feet, out var start, 0.6f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(destination, out var end, 0.6f, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                return false;

            corners = path.corners;
            nextCorner = 0;
            return true;
        }

        public void Stop()
        {
            corners = null;
            animator.SetBool(Walking, false);
        }

        private void Update()
        {
            if (corners == null) return;
            var before = transform.position;
            var remaining = speed * Time.deltaTime;
            while (nextCorner < corners.Length && remaining > 0f)
            {
                var target = corners[nextCorner] - (Vector3)footOffset;
                target.z = before.z;
                var position = transform.position;
                var distance = Vector3.Distance(position, target);
                transform.position = Vector3.MoveTowards(position, target, remaining);
                if (distance > remaining) break;
                remaining -= distance;
                nextCorner++;
            }

            var dx = transform.position.x - before.x;
            if (Mathf.Abs(dx) > 0.00001f)
            {
                var scale = initialScale;
                scale.x *= dx > 0f ? -1f : 1f;
                animator.transform.localScale = scale;
            }
            if (nextCorner == corners.Length) Stop();
            else animator.SetBool(Walking, true);
        }
    }
}
