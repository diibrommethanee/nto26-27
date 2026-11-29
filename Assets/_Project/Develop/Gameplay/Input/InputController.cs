using System;
using MessagePipe;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using VContainer.Unity;

using _Project.Develop.Gameplay.Quests;

using _Project.Develop.Data.Questing.Rewards;

namespace _Project.Develop.Gameplay.Input
{
    public enum SkillType
    {
        Smell,
        Hearing
    }

    public class InputController : IStartable, ITickable, IDisposable
    {
        public PlayerInputActions Actions { get; } = new();
        private readonly IPublisher<ZoomModeChanged> _zoomModePublisher;
        public Vector2 PointerPosition => Actions.Player.MousePosition.ReadValue<Vector2>();
        public bool IsPointerOverUI => Mouse.current != null
            && EventSystem.current != null
            && EventSystem.current.currentInputModule is UnityEngine.InputSystem.UI.InputSystemUIInputModule module
            && module.GetLastRaycastResult(Mouse.current.deviceId).module is UnityEngine.UI.GraphicRaycaster;
        public bool IsZoomMode => Actions.Camera.Zoom.enabled;

        public Progression Progress { get; }

        public InputController(IPublisher<ZoomModeChanged> zoomModePublisher, Progression progress)
        {
            Progress = progress;
            _zoomModePublisher = zoomModePublisher;
        }

        private const float ZoomHoldSeconds = 0.2f;
        private float? _modePressedAt;
        private bool _notebookOpen;
        private bool _abilityActive;


        public void Start()
        {
            Progress.UpdateCarriages(1f);
            Actions.Enable();
            Actions.Camera.Zoom.Disable();

            Actions.Camera.Mode.started += OnZoomPressed;
            Actions.Camera.Mode.canceled += OnZoomReleased;

        }

        public bool CutsceneActive { get; private set; }

        public void SetCutsceneActive(bool active)
        {
            CutsceneActive = active;
            RefreshCameraActions();
            RefreshPlayerActions();
        }

        public bool IsAbilityPanHeld => _abilityActive && Actions.Camera.Mode.IsPressed();

        public bool CanPanCamera => Actions.Player.CameraPan.enabled &&
            (_abilityActive ? IsAbilityPanHeld : !Actions.Camera.Mode.IsPressed());

        public void SetAbilityActive(bool active)
        {
            _abilityActive = active;
            if (active) _modePressedAt = null;
        }

        private void RefreshCameraActions()
        {
            if (CutsceneActive)
            {
                if (IsZoomMode) ExitZoomMode();
                _modePressedAt = null;
                Actions.Camera.Disable();
            }
            else
            {
                Actions.Camera.Mode.Enable();
            }
        }

        private void OnZoomPressed(InputAction.CallbackContext _)
        {
            if (!_abilityActive && Progress.IsOpen(UnlockTarget.Overview)) _modePressedAt = Time.unscaledTime;
        }

        public void SetNotebookOpen(bool isOpen)
        {
            if (_notebookOpen == isOpen)
                return;

            _notebookOpen = isOpen;
            RefreshPlayerActions();
        }

        public void Tick()
        {
            Progress.UpdateCarriages(1f - Mathf.Exp(-9f * Time.deltaTime));
            if (CutsceneActive || _abilityActive) return;
            if (!Actions.Camera.Mode.IsPressed())
            {
                if (_modePressedAt.HasValue)
                    ReleaseZoom();
                return;
            }

            if (_modePressedAt is not float pressedAt || Time.unscaledTime - pressedAt < ZoomHoldSeconds || IsZoomMode)
                return;

            Actions.Player.Disable();
            Actions.Camera.Zoom.Enable();
            _zoomModePublisher.Publish(new ZoomModeChanged(true));
        }

        private void OnZoomReleased(InputAction.CallbackContext _) => ReleaseZoom();

        private void ReleaseZoom()
        {
            _modePressedAt = null;
            if (CutsceneActive) return;
            var wasZooming = IsZoomMode;
            Actions.Camera.Zoom.Disable();
            RefreshPlayerActions();
            if (wasZooming)
                _zoomModePublisher.Publish(new ZoomModeChanged(false));
        }

        private void ExitZoomMode()
        {
            Actions.Camera.Zoom.Disable();
            _modePressedAt = null;
            _zoomModePublisher.Publish(new ZoomModeChanged(false));
        }

        private void RefreshPlayerActions()
        {
            if (CutsceneActive || _notebookOpen || IsZoomMode)
            {
                Actions.Player.Disable();
                return;
            }

            Actions.Player.Enable();
        }

        public void Dispose()
        {
            Actions.Camera.Mode.started -= OnZoomPressed;
            Actions.Camera.Mode.canceled -= OnZoomReleased;

            Actions.Disable();
            Actions.Dispose();
        }
    }
}
