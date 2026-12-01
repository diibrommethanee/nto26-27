using UnityEngine;

namespace _Project.Develop.Data.Settings
{
    [CreateAssetMenu(fileName = "GameSettingsDefaults", menuName = "Configs/Game Settings Defaults")]
    public sealed class GameSettingsDefaults : ScriptableObject
    {
        [SerializeField] private bool invertMouseX;
        [SerializeField] private bool invertMouseY;
        [SerializeField, Min(0.01f)] private float mouseSensitivity = 1f;
        [SerializeField, Range(0.5f, 2f)] private float cursorScale = 1f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float soundVolume = 0.4f;
        [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
        [SerializeField, Range(0.75f, 1.5f)] private float textSizeScale = 1f;
        [SerializeField] private bool fullscreen = true;
        [SerializeField, Min(0)] private int resolutionWidth;
        [SerializeField, Min(0)] private int resolutionHeight;
        [SerializeField, Min(0.01f)] private float mouseSensitivityMin = 0.1f;
        [SerializeField, Min(0.01f)] private float mouseSensitivityMax = 3f;
        [SerializeField, Range(0.5f, 2f)] private float cursorScaleMin = 0.75f;
        [SerializeField, Range(0.5f, 2f)] private float cursorScaleMax = 1.5f;
        [SerializeField, Range(0.5f, 2f)] private float textSizeScaleMin = 0.8f;
        [SerializeField, Range(0.5f, 2f)] private float textSizeScaleMax = 1.5f;

        public float MouseSensitivityMin => mouseSensitivityMin;
        public float MouseSensitivityMax => mouseSensitivityMax;
        public float CursorScaleMin => cursorScaleMin;
        public float CursorScaleMax => cursorScaleMax;
        public float TextSizeScaleMin => textSizeScaleMin;
        public float TextSizeScaleMax => textSizeScaleMax;

        public GameSettingsData CreateData() => new()
        {
            version = GameSettingsData.CurrentVersion,
            invertMouseX = invertMouseX,
            invertMouseY = invertMouseY,
            mouseSensitivity = mouseSensitivity,
            cursorScale = cursorScale,
            musicVolume = musicVolume,
            soundVolume = soundVolume,
            masterVolume = masterVolume,
            textSizeScale = textSizeScale,
            fullscreen = fullscreen,
            resolutionWidth = resolutionWidth,
            resolutionHeight = resolutionHeight
        };
    }
}
