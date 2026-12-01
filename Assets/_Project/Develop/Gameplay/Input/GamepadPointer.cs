using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using VContainer.Unity;

namespace _Project.Develop.Gameplay.Input
{
    public class GamepadPointer : IStartable, IDisposable
    {
        private const float ScreensPerSecond = 0.65f;
        private const float ScrollTicksPerSecond = 12f;

        private Mouse _fallbackMouse;
        private Mouse _pressedMouse;
        private bool _physicalLeftPressed;

        public static Gamepad ConnectedGamepad
        {
            get
            {
                if (Gamepad.current is { enabled: true } current)
                    return current;

                foreach (var gamepad in Gamepad.all)
                {
                    if (gamepad.enabled)
                        return gamepad;
                }

                return null;
            }
        }

        public void Start()
        {
            InputSystem.onEvent += TrackPhysicalClick;
            InputSystem.onAfterUpdate += UpdatePointer;
        }

        private void TrackPhysicalClick(InputEventPtr inputEvent, InputDevice device)
        {
            if (device is Mouse mouse && mouse == _pressedMouse && mouse.leftButton.ReadValueFromEvent(inputEvent, out var value))
                _physicalLeftPressed = value >= 0.5f;
        }

        private void UpdatePointer()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic || !Application.isFocused)
                return;

            var gamepad = ConnectedGamepad;
            var direction = gamepad == null ? Vector2.zero : gamepad.leftStick.ReadValue();
            var clicking = gamepad != null && gamepad.rightTrigger.isPressed;
            var scrollDirection = gamepad == null ? 0
                : (gamepad.rightShoulder.isPressed ? 1 : 0) - (gamepad.leftShoulder.isPressed ? 1 : 0);

            var mouse = _pressedMouse ?? Mouse.current;
            if (direction == Vector2.zero && !clicking && _pressedMouse == null && scrollDirection == 0)
                return;

            if (mouse == null)
            {
                _fallbackMouse = InputSystem.AddDevice<Mouse>();
                mouse = _fallbackMouse;
                InputState.Change(mouse.position, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            }

            if (clicking && _pressedMouse == null)
            {
                _pressedMouse = mouse;
                _physicalLeftPressed = mouse.leftButton.isPressed;
            }

            var position = mouse.position.ReadValue();
            var target = position + direction * (Screen.height * ScreensPerSecond * Time.unscaledDeltaTime);
            target.x = Mathf.Clamp(target.x, 0, Screen.width - 1);
            target.y = Mathf.Clamp(target.y, 0, Screen.height - 1);

            if (target != position && mouse.native)
                mouse.WarpCursorPosition(target);

            var scroll = mouse.scroll.ReadValue();
            var tickSize = InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.UniformAcrossAllPlatforms
                ? 1f
                : 120f;
            scroll.y += scrollDirection * ScrollTicksPerSecond * Time.unscaledDeltaTime * tickSize;

            var leftPressed = _pressedMouse == null ? mouse.leftButton.isPressed : clicking || _physicalLeftPressed;
            var state = new MouseState
            {
                position = target,
                delta = mouse.delta.ReadValue() + target - position,
                scroll = scroll,
                displayIndex = (ushort)mouse.displayIndex.ReadValue(),
                clickCount = (ushort)mouse.clickCount.ReadValue()
            };
            state = state.WithButton(MouseButton.Left, leftPressed)
                .WithButton(MouseButton.Right, mouse.rightButton.isPressed)
                .WithButton(MouseButton.Middle, mouse.middleButton.isPressed)
                .WithButton(MouseButton.Back, mouse.backButton.isPressed)
                .WithButton(MouseButton.Forward, mouse.forwardButton.isPressed);
            InputState.Change(mouse, state);

            if (!clicking)
                _pressedMouse = null;
        }

        public void Dispose()
        {
            InputSystem.onAfterUpdate -= UpdatePointer;
            InputSystem.onEvent -= TrackPhysicalClick;
            if (_fallbackMouse != null)
                InputSystem.RemoveDevice(_fallbackMouse);
        }
    }
}
