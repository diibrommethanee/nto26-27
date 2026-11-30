using System;
using _Project.Develop.Data.Settings;
using UnityEngine;
using VContainer;

namespace _Project.Develop.UI
{
    [RequireComponent(typeof(PauseMenuView))]
    public sealed class PauseMenuSettingsController : MonoBehaviour
    {
        private PauseMenuView _view;
        private IGameSettings _settings;

        [Inject]
        private void Construct(IGameSettings settings) => _settings = settings;

        private void Awake() => _view = GetComponent<PauseMenuView>();

        private void Start()
        {
            if (_settings == null)
                throw new InvalidOperationException($"No game settings were injected into {name}.");

            _view.InvertMouseXChanged += _settings.SetInvertMouseX;
            _view.InvertMouseYChanged += _settings.SetInvertMouseY;
            _view.MouseSensitivityChanged += _settings.SetMouseSensitivity;
            _view.CursorScaleChanged += _settings.SetCursorScale;
            _view.TextSizeChanged += _settings.SetTextSizeScale;
            _view.FullscreenChanged += _settings.SetFullscreen;
            _view.MasterVolumeChanged += _settings.SetMasterVolume;
            _view.MusicVolumeChanged += _settings.SetMusicVolume;
            _view.SoundVolumeChanged += _settings.SetSoundVolume;
            _view.ResolutionNextRequested += _settings.SelectNextResolution;
            _settings.Changed += UpdateSettingsView;
            UpdateSettingsView();
        }

        private void OnDestroy()
        {
            if (_settings == null || _view == null)
                return;

            _view.InvertMouseXChanged -= _settings.SetInvertMouseX;
            _view.InvertMouseYChanged -= _settings.SetInvertMouseY;
            _view.MouseSensitivityChanged -= _settings.SetMouseSensitivity;
            _view.CursorScaleChanged -= _settings.SetCursorScale;
            _view.TextSizeChanged -= _settings.SetTextSizeScale;
            _view.FullscreenChanged -= _settings.SetFullscreen;
            _view.MasterVolumeChanged -= _settings.SetMasterVolume;
            _view.MusicVolumeChanged -= _settings.SetMusicVolume;
            _view.SoundVolumeChanged -= _settings.SetSoundVolume;
            _view.ResolutionNextRequested -= _settings.SelectNextResolution;
            _settings.Changed -= UpdateSettingsView;
        }

        private void UpdateSettingsView()
            => _view.SetSettings(_settings);
    }
}
