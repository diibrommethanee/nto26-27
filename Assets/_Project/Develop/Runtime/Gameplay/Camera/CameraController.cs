using _Project.Develop.Data.Camera;
using _Project.Develop.Gameplay.Input;
using Cysharp.Threading.Tasks;
using NaughtyAttributes;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;
using UnityCamera = UnityEngine.Camera;

namespace _Project.Develop.Gameplay.Camera
{
    [RequireComponent(typeof(CinemachineCamera))]
    [RequireComponent(typeof(CinemachineFollow))]
    [RequireComponent(typeof(CinemachineConfiner2D))]
    public class CameraController : MonoBehaviour
    {
        [SerializeField, Expandable] private CameraSettings settings;
        
        private CinemachineCamera _cinemachineCamera;
        private CinemachineFollow _follow;
        private CinemachineConfiner2D _confiner;
        
        [SerializeField] private DialogueCameraView dialogue = new();
        public DialogueCameraView Dialogue => dialogue;

        private InputController _input;
        private UnityCamera _camera;

        private Vector3 _initialFollowOffset;
        private Vector3 _followDamping;
        private float _targetPanOffset;
        private float _currentPanOffset;
        private float _panVelocity;
        private Vector3 _previousPlayerPosition;
        private bool _holdingScrolledView;
        private float _heldVerticalOffset;

        private float _targetZoom;
        private float _currentZoom;
        private float _zoomVelocity;
        
        [SerializeField, Range(0f, 0.45f)] private float entranceLookAhead = 0.32f;
        private Transform _entranceSubject;
        private float _entranceX;
        private float _entranceOffset;
        private Transform _teaWindow;
        private Vector3 _teaCenter;
        private float _teaZoom;
        private float _teaBlend;

        public void FrameTeaWindow(Transform window, float zoom)
        {
            _teaWindow = window;
            _teaZoom = zoom;
        }

        public void ReleaseTeaWindow() => _teaWindow = null;


        public void BeginEntranceShot(float entranceX, Transform subject)
        {
            _entranceX = entranceX;
            _entranceSubject = subject;
            GetComponent<CinemachineCamera>().PreviousStateIsValid = false;
        }

        public void EndEntranceShot() => _entranceSubject = null;

        public bool IsZoomMode => _input != null && _input.IsZoomMode;
        public float ScrollPulse { get; private set; }
        public float ScrollDirection { get; private set; }

        [Inject]
        private void Construct(InputController input)
        {
            _input = input;
        }

        private void Start()
        {
            _cinemachineCamera = GetComponent<CinemachineCamera>();
            _follow = GetComponent<CinemachineFollow>();
            _confiner = GetComponent<CinemachineConfiner2D>();

            _camera = UnityCamera.main;

            _initialFollowOffset = _follow.FollowOffset;
            _followDamping = _follow.TrackerSettings.PositionDamping;
            _previousPlayerPosition = _cinemachineCamera.Follow.position;

            _currentZoom = _cinemachineCamera.Lens.OrthographicSize;
            _targetZoom = _currentZoom;
            
            _input.Actions.Player.CameraPan.performed += OnCameraPan;
            _input.Actions.Camera.Zoom.performed += OnZoom;
        }
        
        private void OnCameraPan(InputAction.CallbackContext ctx)
        {
            var scroll = _input.ApplyMouseSettings(ctx.ReadValue<Vector2>());
            CameraPanAsync(scroll.x + scroll.y).Forget();
        }

        private async UniTask CameraPanAsync(float scroll)
        {
            await UniTask.Yield(PlayerLoopTiming.LastUpdate, destroyCancellationToken);
            
            if (!_input.CanPanCamera) return;
            if (_input.IsPointerOverUI)
                return;
            
            Pulse(scroll);
            _targetPanOffset += scroll * settings.panSensitivity;
        }

        private void OnZoom(InputAction.CallbackContext ctx)
        {
            var scroll = _input.ApplyMouseSettings(ctx.ReadValue<Vector2>());
            ZoomAsync(scroll.x + scroll.y).Forget();
        }

        private async UniTask ZoomAsync(float scroll)
        {
            await UniTask.Yield(PlayerLoopTiming.LastUpdate, destroyCancellationToken);
            
            if (_input.IsPointerOverUI)
                return;

            if (!_input.Actions.Camera.Zoom.enabled) return;
            var nextZoom = Mathf.Clamp(_targetZoom - scroll * settings.zoomSensitivity, settings.minZoom, settings.maxZoom);

            var mouseX = _camera.ScreenToViewportPoint(Mouse.current.position.ReadValue()).x;
            var horizontalOffset = (mouseX - 0.5f) * 2f;

            _targetPanOffset += horizontalOffset * _camera.aspect * (_targetZoom - nextZoom);
            if (!Mathf.Approximately(_targetZoom, nextZoom)) Pulse(scroll);
            _targetZoom = nextZoom;
        }
        
        private void Pulse(float scroll)
        {
            if (Mathf.Approximately(scroll, 0f)) return;
            ScrollPulse = 1f;
            ScrollDirection = Mathf.Sign(scroll);
        }

        private void Update()
        {
            UpdateScrolledView();
            DiscardPanBeyondConfiner();
            _currentPanOffset = Mathf.SmoothDamp(_currentPanOffset, _targetPanOffset, ref _panVelocity, settings.panSmoothTime);
            _currentZoom = Mathf.SmoothDamp(_currentZoom, _targetZoom, ref _zoomVelocity, settings.zoomSmoothTime);
            ScrollPulse = Mathf.MoveTowards(ScrollPulse, 0f, Time.unscaledDeltaTime * 3.5f);

            var lookAhead = 0f;
            if (_entranceSubject)
            {
                var playerX = _cinemachineCamera.Follow.position.x;
                var subjectX = _entranceSubject.position.x;
                var progress = Mathf.InverseLerp(_entranceX, subjectX, playerX);
                lookAhead = (subjectX - playerX) * entranceLookAhead * Mathf.SmoothStep(0f, 1f, progress * 3f);
            }
            _entranceOffset = Mathf.Lerp(_entranceOffset, lookAhead, 1f - Mathf.Exp(-6f * Time.deltaTime));

            var offset = _initialFollowOffset + Vector3.right * (_currentPanOffset + _entranceOffset);
            offset.y += _heldVerticalOffset;
            var zoom = _currentZoom;
            dialogue.Blend(_cinemachineCamera.Follow.position, _camera.aspect, ref offset, ref zoom);
            _teaBlend = Mathf.MoveTowards(_teaBlend, _teaWindow ? 1f : 0f, Time.unscaledDeltaTime / 0.9f);
            if (_teaWindow)
                _teaCenter = _teaWindow.position + Vector3.down * 0.35f;
            if (_teaBlend > 0f)
            {
                float blend = Mathf.SmoothStep(0f, 1f, _teaBlend);
                var windowOffset = _teaCenter - _cinemachineCamera.Follow.position;
                windowOffset.z = offset.z;
                offset = Vector3.Lerp(offset, windowOffset, blend);
                zoom = Mathf.Lerp(zoom, _teaZoom, blend);
            }

            _follow.FollowOffset = offset;
            ApplyZoom(zoom);
        }

        private void UpdateScrolledView()
        {
            var playerPosition = _cinemachineCamera.Follow.position;
            var movement = playerPosition - _previousPlayerPosition;
            _previousPlayerPosition = playerPosition;

            bool wasHolding = _holdingScrolledView;
            var viewportX = _camera.WorldToViewportPoint(playerPosition).x;
            if (_input.CutsceneActive || dialogue.IsFraming)
                _holdingScrolledView = false;
            else if (wasHolding || Mathf.Abs(_currentPanOffset) > 0.01f)
                _holdingScrolledView = viewportX < 0.18f || viewportX > 0.82f;

            _follow.TrackerSettings.PositionDamping = _holdingScrolledView ? Vector3.zero : _followDamping;
            if (_holdingScrolledView && !wasHolding)
            {
                var state = _cinemachineCamera.State;
                var frame = _confiner.CameraWasDisplaced(_cinemachineCamera)
                    ? state.RawPosition + state.PositionCorrection
                    : state.RawPosition;
                var offset = frame - playerPosition - _initialFollowOffset;
                _targetPanOffset = offset.x + (_targetPanOffset - _currentPanOffset);
                _currentPanOffset = offset.x;
                _heldVerticalOffset = offset.y;
                return;
            }

            if (_holdingScrolledView)
            {
                // Keep both ends of the scroll interpolation fixed in world space.
                _currentPanOffset -= movement.x;
                _targetPanOffset -= movement.x;
                _heldVerticalOffset -= movement.y;
            }
            else
            {
                _heldVerticalOffset = Mathf.Lerp(_heldVerticalOffset, 0f, 1f - Mathf.Exp(-6f * Time.deltaTime));
            }
        }

        private void ApplyZoom(float zoom)
        {
            if (_cinemachineCamera.Lens.OrthographicSize == zoom)
                return;

            _cinemachineCamera.Lens.OrthographicSize = zoom;
            _confiner.InvalidateLensCache();
        }

        private void DiscardPanBeyondConfiner()
        {
            var state = _cinemachineCamera.State;
            var correction = state.PositionCorrection.x;
            if (!_confiner.CameraWasDisplaced(_cinemachineCamera) || Mathf.Abs(correction) < 0.01f)
                return;

            var direction = -Mathf.Sign(correction);
            var edgeOffset = state.RawPosition.x + correction - _cinemachineCamera.Follow.position.x - _initialFollowOffset.x;
            var edgeDistance = _holdingScrolledView ? edgeOffset * direction : Mathf.Max(0f, edgeOffset * direction);
            // Let Cinemachine hold the visible frame while the scroll offset eases back.
            _targetPanOffset = Mathf.Min(_targetPanOffset * direction, edgeDistance) * direction;
        }
        
        private void OnDestroy()
        {
            _input.Actions.Player.CameraPan.performed -= OnCameraPan;
            _input.Actions.Camera.Zoom.performed -= OnZoom;
        }
    }
}
