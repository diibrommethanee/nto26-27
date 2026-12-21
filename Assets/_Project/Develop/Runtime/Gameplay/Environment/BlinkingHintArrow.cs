using UnityEngine;

namespace _Project.Develop.Gameplay.Environment
{
    public class BlinkingHintArrow : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer arrowRenderer;
        [SerializeField, Min(0f)] private float bobHeight = 0.12f;
        [SerializeField, Min(0f)] private float bobSpeed = 2f;
        [SerializeField, Min(0f)] private float blinkSpeed = 3f;
        [SerializeField, Range(0f, 1f)] private float minAlpha = 0.3f;
        [SerializeField, Range(0f, 1f)] private float maxAlpha = 1f;

        private Vector3 _baseLocalPosition;
        private Color _baseColor;

        private void Awake()
        {
            if (arrowRenderer == null)
                arrowRenderer = GetComponent<SpriteRenderer>();

            if (arrowRenderer == null)
            {
                Debug.LogError($"{nameof(BlinkingHintArrow)} requires a SpriteRenderer.", this);
                enabled = false;
                return;
            }

            _baseLocalPosition = transform.localPosition;
            _baseColor = arrowRenderer.color;
        }

        private void Update()
        {
            float bob = Mathf.Sin(Time.unscaledTime * bobSpeed) * bobHeight;
            transform.localPosition = _baseLocalPosition + Vector3.up * bob;

            float blink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * blinkSpeed);
            var color = _baseColor;
            color.a *= Mathf.Lerp(minAlpha, maxAlpha, blink);
            arrowRenderer.color = color;
        }
    }
}
