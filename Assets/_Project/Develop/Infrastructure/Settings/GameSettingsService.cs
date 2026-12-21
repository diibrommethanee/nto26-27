using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using _Project.Develop.Data.Settings;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace _Project.Develop.Infrastructure.Settings
{
    public class GameSettingsService : IGameSettings, IDisposable
    {
        public static string SettingsPath => Path.Combine(Application.persistentDataPath, "game-settings.json");
        private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(350);

        private readonly GameSettingsDefaults _defaults;
        private readonly GameSettingsFile _file;
        private readonly List<DisplayResolution> _availableResolutions;
        private readonly GameSettingsData _data;
        private CancellationTokenSource _saveCancellation;

        public bool InvertMouseX => _data.invertMouseX;
        public bool InvertMouseY => _data.invertMouseY;
        public float MouseSensitivity => _data.mouseSensitivity;
        public float MouseSensitivityMin => _defaults.MouseSensitivityMin;
        public float MouseSensitivityMax => _defaults.MouseSensitivityMax;
        public float CursorScale => _data.cursorScale;
        public float CursorScaleMin => _defaults.CursorScaleMin;
        public float CursorScaleMax => _defaults.CursorScaleMax;
        public float TextSizeScale => _data.textSizeScale;
        public float TextSizeScaleMin => _defaults.TextSizeScaleMin;
        public float TextSizeScaleMax => _defaults.TextSizeScaleMax;
        public bool Fullscreen => _data.fullscreen;
        public float MusicVolume => _data.musicVolume;
        public float SoundVolume => _data.soundVolume;
        public float MasterVolume => _data.masterVolume;
        public IReadOnlyList<DisplayResolution> AvailableResolutions => _availableResolutions;
        public int SelectedResolutionIndex => _availableResolutions.FindIndex(
            resolution => resolution.Width == _data.resolutionWidth
                          && resolution.Height == _data.resolutionHeight);
        public string SelectedResolutionLabel => SelectedResolutionIndex >= 0
            ? _availableResolutions[SelectedResolutionIndex].Label
            : $"{_data.resolutionWidth} x {_data.resolutionHeight}";

        public event Action Changed;

        public GameSettingsService(GameSettingsDefaults defaults)
        {
            _defaults = defaults != null
                ? defaults
                : throw new ArgumentNullException(nameof(defaults));

            if (_defaults.MouseSensitivityMax < _defaults.MouseSensitivityMin
                || _defaults.CursorScaleMax < _defaults.CursorScaleMin
                || _defaults.TextSizeScaleMax < _defaults.TextSizeScaleMin)
                throw new InvalidOperationException("Game settings maximum values must be greater than or equal to their minimum values.");

            _file = new GameSettingsFile(SettingsPath);
            _data = _file.Load(_defaults);
            Normalize(_data);
            _availableResolutions = BuildAvailableResolutions();

            ApplyMasterVolume();
            ApplyResolution();

            SceneManager.sceneLoaded += OnSceneLoaded;
            Application.quitting += SaveNow;
        }

        public void SetInvertMouseX(bool inverted) => SetToggle(ref _data.invertMouseX, inverted);
        public void SetInvertMouseY(bool inverted) => SetToggle(ref _data.invertMouseY, inverted);

        private void SetToggle(ref bool field, bool value)
        {
            if (field == value) return;
            field = value;
            NotifyChanged();
        }

        public void SetMouseSensitivity(float sensitivity) =>
            SetSlider(ref _data.mouseSensitivity, Mathf.Clamp(sensitivity, MouseSensitivityMin, MouseSensitivityMax));

        public void SetCursorScale(float scale) =>
            SetSlider(ref _data.cursorScale, Mathf.Clamp(scale, CursorScaleMin, CursorScaleMax));

        public void SetTextSizeScale(float scale) =>
            SetSlider(ref _data.textSizeScale, Mathf.Clamp(scale, TextSizeScaleMin, TextSizeScaleMax));

        private void SetSlider(ref float field, float value)
        {
            if (Mathf.Approximately(field, value)) return;
            field = value;
            NotifyChanged();
        }

        public void SetFullscreen(bool fullscreen)
        {
            if (_data.fullscreen == fullscreen)
                return;

            _data.fullscreen = fullscreen;
            ApplyResolution();
            NotifyChanged();
        }

        public void SetMusicVolume(float volume) => SetSlider(ref _data.musicVolume, Mathf.Clamp01(volume));

        public void SetMasterVolume(float volume)
        {
            volume = Mathf.Clamp01(volume);
            if (Mathf.Approximately(_data.masterVolume, volume))
                return;

            _data.masterVolume = volume;
            ApplyMasterVolume();
            NotifyChanged();
        }

        public void SetSoundVolume(float volume) => SetSlider(ref _data.soundVolume, Mathf.Clamp01(volume));

        public void SelectNextResolution()
        {
            if (_availableResolutions.Count == 0)
                return;

            var nextIndex = (SelectedResolutionIndex + 1 + _availableResolutions.Count)
                            % _availableResolutions.Count;
            var resolution = _availableResolutions[nextIndex];
            if (_data.resolutionWidth == resolution.Width && _data.resolutionHeight == resolution.Height)
                return;

            _data.resolutionWidth = resolution.Width;
            _data.resolutionHeight = resolution.Height;
            ApplyResolution();
            NotifyChanged();
        }

        public void SaveNow()
        {
            CancelPendingSave();
            _file.Save(_data);
        }

        public void Dispose()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Application.quitting -= SaveNow;
            SaveNow();
        }

        private void Normalize(GameSettingsData data)
        {
            data.version = GameSettingsData.CurrentVersion;
            data.mouseSensitivity = Mathf.Clamp(data.mouseSensitivity, MouseSensitivityMin, MouseSensitivityMax);
            data.cursorScale = Mathf.Clamp(data.cursorScale, CursorScaleMin, CursorScaleMax);
            data.textSizeScale = Mathf.Clamp(data.textSizeScale, TextSizeScaleMin, TextSizeScaleMax);
            data.musicVolume = Mathf.Clamp01(data.musicVolume);
            data.soundVolume = Mathf.Clamp01(data.soundVolume);
            data.masterVolume = Mathf.Clamp01(data.masterVolume);

            if (data.resolutionWidth > 0 && data.resolutionHeight > 0)
                return;

            var currentResolution = Screen.currentResolution;
            data.resolutionWidth = currentResolution.width > 0 ? currentResolution.width : Screen.width;
            data.resolutionHeight = currentResolution.height > 0 ? currentResolution.height : Screen.height;
        }

        private List<DisplayResolution> BuildAvailableResolutions()
        {
            var result = new List<DisplayResolution>();
            foreach (var resolution in Screen.resolutions)
                AddResolutionIfMissing(result, resolution.width, resolution.height);

            AddResolutionIfMissing(result, _data.resolutionWidth, _data.resolutionHeight);
            AddResolutionIfMissing(result, Screen.width, Screen.height);

            return result
                .OrderBy(resolution => resolution.Width)
                .ThenBy(resolution => resolution.Height)
                .ToList();
        }

        private static void AddResolutionIfMissing(
            ICollection<DisplayResolution> resolutions,
            int width,
            int height)
        {
            if (width <= 0 || height <= 0
                || resolutions.Any(resolution => resolution.Width == width && resolution.Height == height))
                return;

            resolutions.Add(new DisplayResolution(width, height));
        }

        private void ApplyResolution()
        {
            if (_data.resolutionWidth <= 0 || _data.resolutionHeight <= 0)
                return;

            var mode = _data.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.width == _data.resolutionWidth
                && Screen.height == _data.resolutionHeight
                && Screen.fullScreenMode == mode)
                return;

            Screen.SetResolution(_data.resolutionWidth, _data.resolutionHeight, mode);
        }

        private void ApplyMasterVolume() => AudioListener.volume = _data.masterVolume;

        private void OnSceneLoaded(Scene _, LoadSceneMode __) => Changed?.Invoke();

        private void NotifyChanged()
        {
            ScheduleSave();
            Changed?.Invoke();
        }

        private void ScheduleSave()
        {
            CancelPendingSave();
            var cancellation = new CancellationTokenSource();
            _saveCancellation = cancellation;
            SaveAfterDelayAsync(cancellation).Forget();
        }

        private async UniTask SaveAfterDelayAsync(CancellationTokenSource cancellation)
        {
            try
            {
                await UniTask.Delay(
                    SaveDelay,
                    DelayType.UnscaledDeltaTime,
                    cancellationToken: cancellation.Token);
                if (!cancellation.IsCancellationRequested)
                    _file.Save(_data);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (ReferenceEquals(_saveCancellation, cancellation))
                    _saveCancellation = null;
                cancellation.Dispose();
            }
        }

        private void CancelPendingSave()
        {
            var cancellation = _saveCancellation;
            if (cancellation == null)
                return;

            _saveCancellation = null;
            cancellation.Cancel();
        }
    }
}
