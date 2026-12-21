using _Project.Develop.Gameplay.Camera;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.UI
{
    public class CameraFeedbackView : MonoBehaviour
    {
        private static readonly Color Ink = new Color32(119, 108, 128, 255);
        private static readonly Color Chalk = new Color32(251, 247, 243, 255);
        [SerializeField] private CameraController _camera;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private RectTransform _frame;
        [SerializeField] private RawImage[] _lines;
        [SerializeField] private RawImage[] _details;
        [SerializeField] private RawImage[] _shade;
        [SerializeField] private RawImage[] _trails;

        private Vector2[] _trailOrigins;
        private float _visibility;
        private float _pulse;
        private float _pulseVelocity;
        private float _flow;

        private void Awake()
        {
            _group.alpha = 0f;
            _trailOrigins = new Vector2[_trails.Length];
            for (int i = 0; i < _trails.Length; i++)
                _trailOrigins[i] = _trails[i].rectTransform.anchoredPosition;
        }

        private void LateUpdate()
        {
            var active = _camera.isActiveAndEnabled;
            var zoom = active && _camera.IsZoomMode;
            var pulse = active ? _camera.ScrollPulse : 0f;
            _pulse = Mathf.SmoothDamp(_pulse, pulse, ref _pulseVelocity, 0.045f,
                Mathf.Infinity, Time.unscaledDeltaTime);
            _visibility = Mathf.MoveTowards(_visibility, zoom ? 1f : 0f,
                Time.unscaledDeltaTime * 5f);
            _group.alpha = Mathf.Max(_visibility, _pulse);
            var ease = 1f - Mathf.Pow(1f - _visibility, 3f);
            var inset = Mathf.Lerp(20f, 44f, ease) - _pulse * 3f;
            _frame.offsetMin = Vector2.one * inset;
            _frame.offsetMax = -Vector2.one * inset;
            var breath = 0.84f + Mathf.Sin(Time.unscaledTime * 1.6f) * 0.04f;
            for (var i = 0; i < _lines.Length; i++)
                Tint(_lines[i], i % 4 < 2 ? Ink : Chalk,
                    _visibility * (i % 4 < 2 ? 0.34f + _pulse * 0.05f : breath));
            for (var i = 0; i < _details.Length; i++)
                Tint(_details[i], Chalk, _visibility * (i % 3 == 0 ? 0.75f : 0.4f));
            for (var i = 0; i < _shade.Length; i++)
                Tint(_shade[i], Ink, _visibility * 0.16f);

            var direction = active ? _camera.ScrollDirection : 1f;
            _flow += Time.unscaledDeltaTime * (0.4f + _pulse * 2.2f);
            for (var i = 0; i < _trails.Length; i++)
            {
                var lane = i % 6;
                var phase = Mathf.Repeat(_flow + lane * 0.173f, 1f);
                var travel = (phase - 0.5f) * 130f * direction;
                _trails[i].rectTransform.anchoredPosition = _trailOrigins[i] + Vector2.right * travel;
                var envelope = Mathf.Sin(phase * Mathf.PI);
                Tint(_trails[i], Color.Lerp(Chalk, new Color32(238, 230, 239, 255), ease),
                    _pulse * envelope * (zoom ? 0.36f : 0.50f));
            }
        }

        private static void Tint(RawImage image, Color color, float alpha)
        {
            color.a = alpha;
            image.color = color;
        }
    }
}
