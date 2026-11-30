using UnityEngine;
using UnityEngine.Rendering;

namespace _Project.Develop.Gameplay.Rendering
{
    [RequireComponent(typeof(SortingGroup))]
    public class YSort : MonoBehaviour
    {
        [SerializeField] private float _footOffsetY;

        private SortingGroup _sortingGroup;

        private void OnEnable()
        {
            _sortingGroup = GetComponent<SortingGroup>();
            UpdateSortingOrder();
        }

        private void LateUpdate() => UpdateSortingOrder();

        private void UpdateSortingOrder()
        {
            var footY = transform.position.y + _footOffsetY;
            var order = Mathf.Clamp(Mathf.RoundToInt(-footY * 1000f), short.MinValue, short.MaxValue);
            if (_sortingGroup.sortingOrder != order)
                _sortingGroup.sortingOrder = order;
        }
    }
}
