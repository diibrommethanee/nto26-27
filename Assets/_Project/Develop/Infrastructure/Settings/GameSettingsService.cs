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
    public sealed class GameSettingsService : IGameSettings, IDisposable
    {
        private const string SettingsFileName = "game-settings.json";
        private const string LegacyInvertMouseScrollKey = "Nto26-27.InvertMouseScroll";
        private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(350);

        private readonly GameSettingsDefaults _defaults;
        private readonly string _settingsPath;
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

            _settingsPath = Path.Combine(Application.persistentDataPath, SettingsFileName);
            var data = Load();
            _data = data;
            Normalize(_data);
            _availableResolutions = BuildAvailableResolutions();

            ApplyMasterVolume();
            ApplyResolution();

            SceneManager.sceneLoaded += OnSceneLoaded;
            Application.quitting += SaveNow;
        }

        public void SetInvertMouseX(bool inverted)
        {
            if (_data.invertMouseX == inverted)
                return;

            _data.invertMouseX = inverted;
            NotifyChanged();
        }

        public void SetInvertMouseY(bool inverted)
        {
            if (_data.invertMouseY == inverted)
                return;

            _data.invertMouseY = inverted;
            NotifyChanged();
        }

        public void SetMouseSensitivity(float sensitivity)
        {
            sensitivity = Mathf.Clamp(sensitivity, MouseSensitivityMin, MouseSensitivityMax);
            if (Mathf.Approximately(_data.mouseSensitivity, sensitivity))
                return;

            _data.mouseSensitivity = sensitivity;
            NotifyChanged();
        }

        public void SetCursorScale(float scale)
        {
            scale = Mathf.Clamp(scale, CursorScaleMin, CursorScaleMax);
            if (Mathf.Approximately(_data.cursorScale, scale))
                return;

            _data.cursorScale = scale;
            NotifyChanged();
        }

        public void SetTextSizeScale(float scale)
        {
            scale = Mathf.Clamp(scale, TextSizeScaleMin, TextSizeScaleMax);
            if (Mathf.Approximately(_data.textSizeScale, scale))
                return;

            _data.textSizeScale = scale;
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

        public void SetMusicVolume(float volume)
        {
            volume = Mathf.Clamp01(volume);
            if (Mathf.Approximately(_data.musicVolume, volume))
                return;

            _data.musicVolume = volume;
            NotifyChanged();
        }

        public void SetMasterVolume(float volume)
        {
            volume = Mathf.Clamp01(volume);
            if (Mathf.Approximately(_data.masterVolume, volume))
                return;

            _data.masterVolume = volume;
            ApplyMasterVolume();
            NotifyChanged();
        }

        public void SetSoundVolume(float volume)
        {
            volume = Mathf.Clamp01(volume);
            if (Mathf.Approximately(_data.soundVolume, volume))
                return;

            _data.soundVolume = volume;
            NotifyChanged();
        }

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
            WriteSettingsFile();
        }

        public void Dispose()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Application.quitting -= SaveNow;
            SaveNow();
        }

        private GameSettingsData Load()
        {
            if (!File.Exists(_settingsPath))
            {
                var defaults = _defaults.CreateData();
                if (PlayerPrefs.HasKey(LegacyInvertMouseScrollKey))
                    defaults.invertMouseY = PlayerPrefs.GetInt(LegacyInvertMouseScrollKey) != 0;
                return defaults;
            }

            try
            {
                var data = JsonUtility.FromJson<GameSettingsData>(File.ReadAllText(_settingsPath));
                if (data == null
                    || (data.version != 1 && data.version != GameSettingsData.CurrentVersion))
                {
                    Debug.LogWarning(
                        $"Settings file '{_settingsPath}' has an unsupported version. Default settings will be used.");
                    return _defaults.CreateData();
                }

                if (data.version == 1)
                {
                    var defaults = _defaults.CreateData();
                    data.cursorScale = defaults.cursorScale;
                    data.masterVolume = defaults.masterVolume;
                    data.textSizeScale = defaults.textSizeScale;
                    data.fullscreen = defaults.fullscreen;
                    data.version = GameSettingsData.CurrentVersion;
                }

                return data;
            }
            catch (ArgumentException exception)
            {
                Debug.LogWarning(
                    $"Settings file '{_settingsPath}' could not be parsed. Default settings will be used.\n{exception}");
                return _defaults.CreateData();
            }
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
                    WriteSettingsFile();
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

        private void WriteSettingsFile()
        {
            var directory = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var temporaryPath = _settingsPath + ".tmp";
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(_data, true));

            if (File.Exists(_settingsPath))
                File.Replace(temporaryPath, _settingsPath, null);
            else
                File.Move(temporaryPath, _settingsPath);
        }
    }
}
