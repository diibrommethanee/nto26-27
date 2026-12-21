using System;
using System.Collections.Generic;
using _Project.Develop.Data.Settings;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Quests;
using MessagePipe;
using NUnit.Framework;

namespace _Project.Tests
{
    public class InputControllerTests
    {
        private class NullZoomPublisher : IPublisher<ZoomModeChanged>
        {
            public void Publish(ZoomModeChanged message) { }
        }

        private class MemorySettings : IGameSettings
        {
            public bool InvertMouseX { get; set; }
            public bool InvertMouseY { get; set; }
            public float MouseSensitivity { get; set; } = 1f;
            public float MouseSensitivityMin => 0.1f;
            public float MouseSensitivityMax => 3f;
            public float CursorScale { get; set; } = 1f;
            public float CursorScaleMin => 0.75f;
            public float CursorScaleMax => 1.5f;
            public float TextSizeScale { get; set; } = 1f;
            public float TextSizeScaleMin => 0.8f;
            public float TextSizeScaleMax => 1.5f;
            public bool Fullscreen { get; set; } = true;
            public float MusicVolume => 1f;
            public float SoundVolume => 1f;
            public float MasterVolume => 1f;
            public IReadOnlyList<DisplayResolution> AvailableResolutions { get; } =
                Array.Empty<DisplayResolution>();
            public int SelectedResolutionIndex => -1;
            public string SelectedResolutionLabel => string.Empty;

            public event Action Changed;

            public void SetInvertMouseX(bool inverted)
            {
                InvertMouseX = inverted;
                Changed?.Invoke();
            }

            public void SetInvertMouseY(bool inverted)
            {
                InvertMouseY = inverted;
                Changed?.Invoke();
            }

            public void SetMouseSensitivity(float sensitivity)
            {
                MouseSensitivity = sensitivity;
                Changed?.Invoke();
            }

            public void SetCursorScale(float scale)
            {
                CursorScale = scale;
                Changed?.Invoke();
            }

            public void SetTextSizeScale(float scale)
            {
                TextSizeScale = scale;
                Changed?.Invoke();
            }

            public void SetFullscreen(bool fullscreen)
            {
                Fullscreen = fullscreen;
                Changed?.Invoke();
            }

            public void SetMusicVolume(float volume)
            {
                Changed?.Invoke();
            }

            public void SetMasterVolume(float volume)
            {
                Changed?.Invoke();
            }

            public void SetSoundVolume(float volume)
            {
                Changed?.Invoke();
            }

            public void SelectNextResolution() => Changed?.Invoke();
            public void SaveNow() { }
        }

        [Test]
        public void StartingDuringCutsceneKeepsGameplayDisabled()
        {
            var input = CreateController();
            try
            {
                input.SetCutsceneActive(true);
                input.Start();
                Assert.That(input.Actions.Player.enabled, Is.False);
                Assert.That(input.Actions.Camera.enabled, Is.False);
                Assert.That(input.Actions.UI.Pause.enabled, Is.True);

                input.SetCutsceneActive(false);
                Assert.That(input.Actions.Player.enabled, Is.True);
                Assert.That(input.Actions.Camera.Mode.enabled, Is.True);
                Assert.That(input.Actions.Camera.Zoom.enabled, Is.False);
            }
            finally { ReleaseController(input); }
        }

        [Test]
        public void NotebookBlocksPlayerUntilBothNotebookAndPauseAreClosed()
        {
            var input = CreateController();
            try
            {
                input.Start();
                input.SetNotebookOpen(true);
                input.SetPaused(true);
                input.SetPaused(false);
                Assert.That(input.Actions.Player.enabled, Is.False);

                input.SetNotebookOpen(false);
                Assert.That(input.Actions.Player.enabled, Is.True);
            }
            finally { ReleaseController(input); }
        }

        private static InputController CreateController() =>
            new InputController(new NullZoomPublisher(), new Progression(_ => { }, Array.Empty<CarriageRegion>()), new MemorySettings());

        private static void ReleaseController(InputController input)
        {
            // Generated PlayerInputActions.Dispose uses Destroy, which only works in Play Mode.
            input.Actions.Disable();
            UnityEngine.Object.DestroyImmediate(input.Actions.asset);
        }

        [Test]
        public void PauseDisablesGameplayActionsButLeavesPauseInputEnabled()
        {
            var input = CreateController();
            try
            {
                input.Start();
                input.SetPaused(true);

                Assert.That(input.Actions.Player.enabled, Is.False);
                Assert.That(input.Actions.Camera.enabled, Is.False);
                Assert.That(input.Actions.UI.enabled, Is.True);
                Assert.That(input.Actions.UI.Pause.enabled, Is.True);

                input.SetPaused(false);

                Assert.That(input.Actions.Player.enabled, Is.True);
                Assert.That(input.Actions.Camera.Mode.enabled, Is.True);
                Assert.That(input.Actions.UI.Pause.enabled, Is.True);
            }
            finally { ReleaseController(input); }
        }

        [Test]
        public void ResumingDoesNotReenableGameplayActionsDuringACutscene()
        {
            var input = CreateController();
            try
            {
                input.Start();
                input.SetCutsceneActive(true);
                input.SetPaused(true);
                input.SetPaused(false);

                Assert.That(input.Actions.Player.enabled, Is.False);
                Assert.That(input.Actions.Camera.enabled, Is.False);

                input.SetCutsceneActive(false);

                Assert.That(input.Actions.Player.enabled, Is.True);
                Assert.That(input.Actions.Camera.Mode.enabled, Is.True);
            }
            finally { ReleaseController(input); }
        }

        [Test]
        public void MouseSettingsInvertAndScaleInputPerAxis()
        {
            var settings = new MemorySettings
            {
                InvertMouseX = true,
                InvertMouseY = false,
                MouseSensitivity = 2f
            };
            var input = new InputController(new NullZoomPublisher(), new Progression(_ => { }, Array.Empty<CarriageRegion>()), settings);

            try
            {
                Assert.That(input.ApplyMouseSettings(new UnityEngine.Vector2(1f, -2f)),
                    Is.EqualTo(new UnityEngine.Vector2(-2f, -4f)));

                settings.InvertMouseY = true;
                Assert.That(input.ApplyMouseSettings(new UnityEngine.Vector2(1f, -2f)),
                    Is.EqualTo(new UnityEngine.Vector2(-2f, 4f)));
            }
            finally { ReleaseController(input); }
        }
    }
}
