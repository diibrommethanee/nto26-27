using System;
using _Project.Develop.Gameplay.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace _Project.Develop.UI.Cursors
{
    public class CursorInput : IDisposable
    {
        private readonly PlayerInputActions _actions = new();
        private readonly UICursor _cursor;

        public Vector2 MousePosition => _actions.UI.Point.ReadValue<Vector2>();

        public CursorInput(UICursor cursor)
        {
            _cursor = cursor;
            _actions.UI.Click.performed += OnClick;
            _actions.UI.Click.canceled += OnClick;
            _actions.UI.Point.Enable();
            _actions.UI.Click.Enable();
        }

        private void OnClick(InputAction.CallbackContext context)
        {
            _cursor.SetState(context.ReadValueAsButton() ? UICursor.CursorState.Click : UICursor.CursorState.Idle);
        }

        public void Dispose()
        {
            _actions.UI.Click.performed -= OnClick;
            _actions.UI.Click.canceled -= OnClick;
            _actions.Disable();
            _actions.Dispose();
        }
    }
}
