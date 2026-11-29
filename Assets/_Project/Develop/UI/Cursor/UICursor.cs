using PrimeTween;
using _Project.Develop.Data.Settings;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace _Project.Develop.UI.Cursors
{
    public class UICursor : MonoBehaviour
    {
        public enum CursorState { Idle, Click }
        public enum CursorMode { Default, Dialog, Loupe }

        [SerializeField] private float clickScale = 0.85f;
        [SerializeField] private float clickAnimTime = 0.08f;

        [SerializeField, Space(5)] private Sprite defaultIdle;
        [SerializeField] private Sprite defaultClick;
        [SerializeField] private Sprite dialogIdle;
        [SerializeField] private Sprite loupeIdle;

        private Image _cursorImage;
        private Vector2 _defaultOffset;
        private CursorInput _input;
        private CursorState _state;
        private CursorMode _mode;
        private CursorToolTrigger _hovered;
        private CursorToolTrigger _pressed;
        private Tween _scaleTween;
        private bool _previousVisibility;
        private CursorLockMode _previousLock;
        private IGameSettings _settings;

        [Inject]
        private void Construct(IGameSettings settings) => _settings = settings;

        private void Awake()
        {
            _cursorImage = GetComponentInChildren<Image>();
            _defaultOffset = _cursorImage.rectTransform.anchoredPosition;
        }

        private void OnEnable()
        {
            _input = new CursorInput(this);
            _previousVisibility = Cursor.visible;
            _previousLock = Cursor.lockState;
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = false;
            transform.position = _input.MousePosition;
            _state = CursorState.Idle;
            transform.localScale = Vector3.one;
            UpdateSprite();
        }

        private void Update()
        {
            transform.position = _input.MousePosition;
        }

        private void Start()
        {
            if (_settings == null)
                throw new System.InvalidOperationException($"No game settings were injected into {name}.");

            _settings.Changed += ApplyCursorScale;
            ApplyCursorScale();
        }

        internal void Hover(CursorToolTrigger trigger)
        {
            _hovered = trigger;
            ApplyTriggerMode();
        }

        internal void Leave(CursorToolTrigger trigger)
        {
            if (_hovered != trigger) return;
            _hovered = null;
            ApplyTriggerMode();
        }

        internal void Press(CursorToolTrigger trigger)
        {
            _pressed = trigger;
            ApplyTriggerMode();
        }

        internal void Release(CursorToolTrigger trigger)
        {
            if (_pressed != trigger) return;
            _pressed = null;
            ApplyTriggerMode();
        }

        private void ApplyTriggerMode()
        {
            var trigger = _pressed ? _pressed : _hovered;
            SetMode(trigger ? trigger.Mode : CursorMode.Default);
        }

        public void SetMode(CursorMode mode)
        {
            _mode = mode;
            UpdateSprite();
        }

        public void SetState(CursorState state)
        {
            if (_state == state) return;
            _state = state;
            UpdateSprite();
            _scaleTween.Stop();
            _scaleTween = Tween.Scale(transform, state == CursorState.Click ? clickScale : 1f,
                clickAnimTime, Ease.OutBack, useUnscaledTime: true);
        }

        private void UpdateSprite()
        {
            var (sprite, offset) = _mode switch
            {
                CursorMode.Default when _state == CursorState.Click => (defaultClick, new Vector2(20.8f, -36.9f)),
                CursorMode.Default => (defaultIdle, _defaultOffset),
                CursorMode.Dialog => (dialogIdle, new Vector2(3.6f, -2.6f)),
                CursorMode.Loupe => (loupeIdle, new Vector2(6.1f, -10.7f)),
                _ => throw new System.ArgumentOutOfRangeException(nameof(_mode))
            };
            _cursorImage.sprite = sprite;
            _cursorImage.SetNativeSize();
            var rectTransform = _cursorImage.rectTransform;
            var size = rectTransform.rect.size;
            rectTransform.pivot = new Vector2(
                0.5f - offset.x / size.x,
                0.5f - offset.y / size.y);
            rectTransform.anchoredPosition = Vector2.zero;
            bool tilted = _mode != CursorMode.Default && _state == CursorState.Click;
            _cursorImage.color = tilted ? new Color(0.72f, 0.72f, 0.72f) : Color.white;
            rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilted ? -8f : 0f);
            ApplyCursorScale();
        }

        private void ApplyCursorScale()
        {
            if (_settings == null || _cursorImage == null)
                return;

            _cursorImage.rectTransform.localScale = Vector3.one * _settings.CursorScale;
        }

        private void OnDestroy()
        {
            if (_settings != null)
                _settings.Changed -= ApplyCursorScale;
        }

        private void OnDisable()
        {
            _input.Dispose();
            _scaleTween.Stop();
            Cursor.lockState = _previousLock;
            Cursor.visible = _previousVisibility;
        }
    }
}
