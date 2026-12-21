using System;
using _Project.Develop.Data.Settings;
using _Project.Develop.Gameplay.Input;
using TMPro;
using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace _Project.Develop.UI
{
    [RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
    public class PauseMenuView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button returnButton;
        [SerializeField] private Button settingsBackButton;
        [SerializeField] private Toggle invertMouseYToggle;
        [SerializeField] private Image invertMouseYTrack;
        [SerializeField] private Toggle invertMouseXToggle;
        [SerializeField] private Image invertMouseXTrack;
        [SerializeField] private Sprite toggleOffSprite;
        [SerializeField] private Sprite toggleOnSprite;
        [SerializeField] private Slider mouseSensitivitySlider;
        [SerializeField] private Slider cursorScaleSlider;
        [SerializeField] private Slider textSizeSlider;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Image fullscreenTrack;
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider soundVolumeSlider;
        [SerializeField] private Button resolutionButton;
        [SerializeField] private TMP_Text resolutionValueText;

        public event Action ResumeRequested;
        public event Action ReturnRequested;
        public event Action<bool> InvertMouseXChanged;
        public event Action<bool> InvertMouseYChanged;
        public event Action<float> MouseSensitivityChanged;
        public event Action<float> CursorScaleChanged;
        public event Action<float> TextSizeChanged;
        public event Action<bool> FullscreenChanged;
        public event Action<float> MasterVolumeChanged;
        public event Action<float> MusicVolumeChanged;
        public event Action<float> SoundVolumeChanged;
        public event Action ResolutionNextRequested;

        public bool IsPauseRootVisible { get; private set; }
        private bool _listenersBound;
        private bool _settingsOpenedFromMainMenu;
        private CanvasGroup _settingsCanvasGroup;
        private RectTransform _settingsRect;
        private Sequence _settingsTransition;
        private Tween _visibilityTransition;
        public bool SettingsOverlayVisible => _settingsOpenedFromMainMenu;
        private Vector3 _settingsScale;
        private Vector2 _settingsPosition;
        [SerializeField] private TMP_Text _gamepadStatus;

        private const float SettingsOpenDuration = 0.28f;
        private const float SettingsOpenOffset = 24f;
        private const float SettingsClosedScale = 0.96f;

        private void Awake()
        {
            if (transform.parent != null)
                throw new InvalidOperationException("The PauseMenuView Canvas must be a scene root object.");

            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();

            if (pausePanel == null || settingsPanel == null
                || resumeButton == null || settingsButton == null || returnButton == null
                || settingsBackButton == null || invertMouseYToggle == null
                || invertMouseYTrack == null || toggleOffSprite == null || toggleOnSprite == null
                || invertMouseXToggle == null || invertMouseXTrack == null
                || fullscreenToggle == null || fullscreenTrack == null
                || mouseSensitivitySlider == null || cursorScaleSlider == null || textSizeSlider == null
                || masterVolumeSlider == null || musicVolumeSlider == null || soundVolumeSlider == null
                || resolutionButton == null || resolutionValueText == null || _gamepadStatus == null)
                throw new InvalidOperationException(
                    $"Pause menu references are not fully assigned on {name}.");

            _settingsRect = settingsPanel.transform as RectTransform;
            if (_settingsRect == null)
                throw new InvalidOperationException(
                    $"The settings panel must have a RectTransform on {name}.");
            _settingsCanvasGroup = settingsPanel.GetComponent<CanvasGroup>();
            if (_settingsCanvasGroup == null)
                _settingsCanvasGroup = settingsPanel.AddComponent<CanvasGroup>();
            _settingsScale = _settingsRect.localScale;
            _settingsPosition = _settingsRect.anchoredPosition;

            BindControls();
            ShowPause();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        private void BindControls()
        {
            resumeButton.onClick.AddListener(OnResumeClicked);
            settingsButton.onClick.AddListener(ShowSettings);
            returnButton.onClick.AddListener(OnReturnClicked);
            settingsBackButton.onClick.AddListener(OnSettingsBackClicked);
            invertMouseYToggle.onValueChanged.AddListener(OnInvertMouseYChanged);
            invertMouseXToggle.onValueChanged.AddListener(OnInvertMouseXChanged);
            mouseSensitivitySlider.onValueChanged.AddListener(OnMouseSensitivityChanged);
            cursorScaleSlider.onValueChanged.AddListener(OnCursorScaleChanged);
            textSizeSlider.onValueChanged.AddListener(OnTextSizeChanged);
            fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
            masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
            soundVolumeSlider.onValueChanged.AddListener(OnSoundVolumeChanged);
            resolutionButton.onClick.AddListener(OnResolutionNextClicked);
            _listenersBound = true;
        }

        private void OnEnable()
        {
            InputSystem.onDeviceChange += OnDeviceChanged;
            UpdateGamepadStatus();
        }

        private void OnDisable() => InputSystem.onDeviceChange -= OnDeviceChanged;

        private void OnDeviceChanged(InputDevice device, InputDeviceChange change)
        {
            if (device is Gamepad)
                UpdateGamepadStatus();
        }

        private void UpdateGamepadStatus()
        {
            _gamepadStatus.text = GamepadPointer.ConnectedGamepad is { } gamepad
                ? $"Gamepad ({gamepad.displayName})"
                : "Gamepad (not found)";
        }

        public void ShowPause()
        {
            _settingsTransition.Stop();
            _settingsOpenedFromMainMenu = false;
            IsPauseRootVisible = true;
            pausePanel.SetActive(true);
            settingsPanel.SetActive(false);
            SetSelected(resumeButton);
        }

        public void ShowSettings()
        {
            var shouldAnimate = !settingsPanel.activeSelf || canvasGroup.alpha <= 0f;
            _settingsOpenedFromMainMenu = false;
            IsPauseRootVisible = false;
            pausePanel.SetActive(false);
            settingsPanel.SetActive(true);
            SetSelected(settingsBackButton);
            if (shouldAnimate)
                AnimateSettingsOpen();
        }

        public void OpenSettingsFromMainMenu()
        {
            ShowSettings();
            _settingsOpenedFromMainMenu = true;
            SetVisible(true);
        }

        public void SetSettings(IGameSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            SetCheckbox(invertMouseYToggle, invertMouseYTrack, settings.InvertMouseY, false);
            SetCheckbox(invertMouseXToggle, invertMouseXTrack, settings.InvertMouseX, false);
            SetSlider(mouseSensitivitySlider, settings.MouseSensitivity,
                settings.MouseSensitivityMin, settings.MouseSensitivityMax);
            SetSlider(cursorScaleSlider, settings.CursorScale,
                settings.CursorScaleMin, settings.CursorScaleMax);
            SetSlider(textSizeSlider, settings.TextSizeScale,
                settings.TextSizeScaleMin, settings.TextSizeScaleMax);
            SetCheckbox(fullscreenToggle, fullscreenTrack, settings.Fullscreen, false);
            SetSlider(masterVolumeSlider, settings.MasterVolume, 0f, 1f);
            SetSlider(musicVolumeSlider, settings.MusicVolume, 0f, 1f);
            SetSlider(soundVolumeSlider, settings.SoundVolume, 0f, 1f);
            resolutionValueText.text = settings.SelectedResolutionLabel;
        }

        public void SetVisible(bool visible)
        {
            _visibilityTransition.Stop();
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible || canvasGroup.alpha > 0f;
            _visibilityTransition = Tween.Alpha(canvasGroup, visible ? 1f : 0f, .22f,
                Ease.InOutCubic, useUnscaledTime: true);
            if (!visible)
            {
                _visibilityTransition.OnComplete(this, view =>
                {
                    view.canvasGroup.blocksRaycasts = false;
                    view._settingsOpenedFromMainMenu = false;
                });
            }
        }

        private void OnResumeClicked()
        {
            ResumeRequested?.Invoke();
        }


        private void OnReturnClicked()
        {
            ReturnRequested?.Invoke();
        }

        private void OnSettingsBackClicked()
        {
            if (_settingsOpenedFromMainMenu)
            {
                SetVisible(false);
                return;
            }

            _settingsTransition.Stop();
            _settingsCanvasGroup.interactable = false;
            _settingsCanvasGroup.blocksRaycasts = false;
            _settingsTransition = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Alpha(_settingsCanvasGroup, 0f, .18f, Ease.InCubic))
                .Group(Tween.UIAnchoredPosition(_settingsRect, _settingsPosition - Vector2.up * SettingsOpenOffset,
                    .18f, Ease.InCubic));
            _settingsTransition.OnComplete(this, view => view.ShowPause());
        }

        private void OnInvertMouseXChanged(bool inverted)
        {
            InvertMouseXChanged?.Invoke(inverted);
            AnimateCheckbox(invertMouseXTrack, inverted, true);
        }

        private void OnInvertMouseYChanged(bool inverted)
        {
            InvertMouseYChanged?.Invoke(inverted);
            AnimateCheckbox(invertMouseYTrack, inverted, true);
        }

        private void OnMouseSensitivityChanged(float value)
        {
            MouseSensitivityChanged?.Invoke(value);
        }

        private void OnCursorScaleChanged(float value)
        {
            CursorScaleChanged?.Invoke(value);
        }

        private void OnTextSizeChanged(float value)
        {
            TextSizeChanged?.Invoke(value);
        }

        private void OnFullscreenChanged(bool fullscreen)
        {
            FullscreenChanged?.Invoke(fullscreen);
        }

        private void OnMasterVolumeChanged(float value)
        {
            MasterVolumeChanged?.Invoke(value);
        }

        private void OnMusicVolumeChanged(float value)
        {
            MusicVolumeChanged?.Invoke(value);
        }

        private void OnSoundVolumeChanged(float value)
        {
            SoundVolumeChanged?.Invoke(value);
        }

        private void OnResolutionNextClicked()
        {
            ResolutionNextRequested?.Invoke();
        }

        private void AnimateSettingsOpen()
        {
            _settingsTransition.Stop();
            _settingsRect.localScale = _settingsScale * SettingsClosedScale;
            _settingsRect.anchoredPosition = _settingsPosition - Vector2.up * SettingsOpenOffset;
            _settingsCanvasGroup.alpha = 0f;
            _settingsCanvasGroup.interactable = false;
            _settingsCanvasGroup.blocksRaycasts = false;

            _settingsTransition = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Scale(_settingsRect, _settingsScale, SettingsOpenDuration,
                    Ease.OutBack))
                .Group(Tween.UIAnchoredPosition(_settingsRect, _settingsPosition,
                    SettingsOpenDuration, Ease.OutCubic))
                .Group(Tween.Alpha(_settingsCanvasGroup, 1f, SettingsOpenDuration,
                    Ease.OutCubic));
            _settingsTransition.OnComplete(this, view =>
            {
                view._settingsCanvasGroup.interactable = true;
                view._settingsCanvasGroup.blocksRaycasts = true;
            });
        }

        private void SetCheckbox(Toggle toggle, Image image, bool isOn, bool animate)
        {
            toggle.SetIsOnWithoutNotify(isOn);
            AnimateCheckbox(image, isOn, animate);
        }

        private static void SetSlider(Slider slider, float value, float minimum, float maximum)
        {
            slider.minValue = minimum;
            slider.maxValue = maximum;
            slider.SetValueWithoutNotify(value);
        }

        private void AnimateCheckbox(Image image, bool isOn, bool animate)
        {
            var transform = image.rectTransform;
            Tween.StopAll(transform);
            Tween.StopAll(image);
            image.sprite = isOn ? toggleOnSprite : toggleOffSprite;

            if (!animate)
            {
                transform.localScale = Vector3.one;
                image.color = Color.white;
                return;
            }

            transform.localScale = Vector3.one;
            image.color = new Color(1f, 0.82f, 0.56f);
            Tween.PunchScale(transform, Vector3.one * 0.18f, 0.28f, 4,
                useUnscaledTime: true);
            Tween.Color(image, Color.white, 0.2f, Ease.OutCubic,
                useUnscaledTime: true);
        }

        private void OnDestroy()
        {
            _settingsTransition.Stop();
            _visibilityTransition.Stop();
            if (!_listenersBound)
                return;

            resumeButton.onClick.RemoveListener(OnResumeClicked);
            settingsButton.onClick.RemoveListener(ShowSettings);
            returnButton.onClick.RemoveListener(OnReturnClicked);
            settingsBackButton.onClick.RemoveListener(OnSettingsBackClicked);
            invertMouseYToggle.onValueChanged.RemoveListener(OnInvertMouseYChanged);
            invertMouseXToggle.onValueChanged.RemoveListener(OnInvertMouseXChanged);
            mouseSensitivitySlider.onValueChanged.RemoveListener(OnMouseSensitivityChanged);
            cursorScaleSlider.onValueChanged.RemoveListener(OnCursorScaleChanged);
            textSizeSlider.onValueChanged.RemoveListener(OnTextSizeChanged);
            fullscreenToggle.onValueChanged.RemoveListener(OnFullscreenChanged);
            masterVolumeSlider.onValueChanged.RemoveListener(OnMasterVolumeChanged);
            musicVolumeSlider.onValueChanged.RemoveListener(OnMusicVolumeChanged);
            soundVolumeSlider.onValueChanged.RemoveListener(OnSoundVolumeChanged);
            resolutionButton.onClick.RemoveListener(OnResolutionNextClicked);
            StopCheckboxAnimation(invertMouseYTrack);
            StopCheckboxAnimation(invertMouseXTrack);
            StopCheckboxAnimation(fullscreenTrack);
        }

        private static void StopCheckboxAnimation(Image image)
        {
            Tween.StopAll(image.transform);
            Tween.StopAll(image);
        }

        private static void SetSelected(Selectable selectable)
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }
    }
}
