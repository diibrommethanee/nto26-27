using System;

namespace _Project.Develop.Data.Settings
{
    [Serializable]
    public sealed class GameSettingsData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public bool invertMouseX;
        public bool invertMouseY;
        public float mouseSensitivity = 1f;
        public float cursorScale = 1f;
        public float musicVolume = 1f;
        public float soundVolume = 0.4f;
        public float masterVolume = 1f;
        public float textSizeScale = 1f;
        public bool fullscreen = true;
        public int resolutionWidth;
        public int resolutionHeight;
    }
}
