using System;
using System.IO;
using _Project.Develop.Data.Settings;
using UnityEngine;

namespace _Project.Develop.Infrastructure.Settings
{
    internal class GameSettingsFile
    {
        private const string LegacyInvertMouseScrollKey = "Nto26-27.InvertMouseScroll";
        private readonly string _settingsPath;

        public GameSettingsFile(string path) => _settingsPath = path;

        public GameSettingsData Load(GameSettingsDefaults defaults)
        {
            if (!File.Exists(_settingsPath))
            {
                var initial = defaults.CreateData();
                if (PlayerPrefs.HasKey(LegacyInvertMouseScrollKey))
                    initial.invertMouseY = PlayerPrefs.GetInt(LegacyInvertMouseScrollKey) != 0;
                return initial;
            }

            GameSettingsData data;
            try
            {
                data = JsonUtility.FromJson<GameSettingsData>(File.ReadAllText(_settingsPath));
            }
            catch (ArgumentException exception)
            {
                Debug.LogWarning($"Settings file '{_settingsPath}' could not be parsed. Default settings will be used.\n{exception}");
                return defaults.CreateData();
            }

            if (data == null || (data.version != 1 && data.version != GameSettingsData.CurrentVersion))
            {
                Debug.LogWarning($"Settings file '{_settingsPath}' has an unsupported version. Default settings will be used.");
                return defaults.CreateData();
            }

            if (data.version == 1)
            {
                var initial = defaults.CreateData();
                data.cursorScale = initial.cursorScale;
                data.masterVolume = initial.masterVolume;
                data.textSizeScale = initial.textSizeScale;
                data.fullscreen = initial.fullscreen;
                data.version = GameSettingsData.CurrentVersion;
            }
            return data;
        }

        public void Save(GameSettingsData data) => SaveFile.Write(_settingsPath, JsonUtility.ToJson(data, true));
    }
}
