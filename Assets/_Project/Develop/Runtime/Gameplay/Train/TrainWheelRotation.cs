using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.Train
{
    public class TrainWheelRotation : MonoBehaviour
    {
        private float _wheelRadius;
        [SerializeField] private bool clockwise = true;

        private TrainMovement _train;

        [Inject]
        private void Construct(TrainMovement train)
        {
            _train = train;
        }

        private void Awake()
        {
            var renderer = GetComponent<SpriteRenderer>();
            _wheelRadius = transform.TransformVector(Vector3.up * renderer.sprite.bounds.extents.y).magnitude;
        }

        private void Update()
        {
            if (_train == null)
                return;

            float speed = _train.CurrentSpeed;
            if (speed <= 0.001f)
                return;

            // Linear speed / wheel radius gives angular speed in radians per second.
            float degreesPerSecond = speed / _wheelRadius * Mathf.Rad2Deg;
            float direction = clockwise ? -1f : 1f;
            transform.Rotate(0f, 0f, direction * degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
