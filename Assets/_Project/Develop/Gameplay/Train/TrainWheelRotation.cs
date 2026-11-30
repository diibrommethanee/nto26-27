using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.Train
{
    public class TrainWheelRotation : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float wheelRadius = 0.25f;
        [SerializeField] private bool clockwise = true;

        private TrainMovement _train;

        [Inject]
        private void Construct(TrainMovement train)
        {
            _train = train;
        }

        private void Update()
        {
            if (_train == null)
                return;

            float speed = _train.CurrentSpeed;
            if (speed <= 0.001f)
                return;

            // Linear speed / wheel radius gives angular speed in radians per second.
            float degreesPerSecond = speed / wheelRadius * Mathf.Rad2Deg;
            float direction = clockwise ? -1f : 1f;
            transform.Rotate(0f, 0f, direction * degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
