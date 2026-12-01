using _Project.Develop.Data.Camera.Parallax;
using NaughtyAttributes;
using UnityEngine;

namespace _Project.Develop.Gameplay.Camera.Parallax
{
    [ExecuteInEditMode]
    public class ParallaxLayer : MonoBehaviour
    {
        [SerializeField, Expandable] private ParallaxFactor parallaxFactor;

        public void MoveWithCamera(float delta)
        {
            transform.position -= Vector3.right * (delta * parallaxFactor.value);
        }

        public void MoveWithTrain(float distance)
        {
            transform.position -= Vector3.right * (distance * (1f - parallaxFactor.value));
        }
    }
}
