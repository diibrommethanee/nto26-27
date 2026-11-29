using System;
using System.Collections.Generic;

namespace _Project.Develop.Data.Settings
{
    public interface IGameSettings
    {
        bool InvertMouseX { get; }
        bool InvertMouseY { get; }
        float MouseSensitivity { get; }
        float MouseSensitivityMin { get; }
        float MouseSensitivityMax { get; }
        float CursorScale { get; }
        float CursorScaleMin { get; }
        float CursorScaleMax { get; }
        float TextSizeScale { get; }
        float TextSizeScaleMin { get; }
        float TextSizeScaleMax { get; }
        bool Fullscreen { get; }
        float MusicVolume { get; }
        float SoundVolume { get; }
        float MasterVolume { get; }
        IReadOnlyList<DisplayResolution> AvailableResolutions { get; }
        int SelectedResolutionIndex { get; }
        string SelectedResolutionLabel { get; }

        event Action Changed;

        void SetInvertMouseX(bool inverted);
        void SetInvertMouseY(bool inverted);
        void SetMouseSensitivity(float sensitivity);
        void SetCursorScale(float scale);
        void SetTextSizeScale(float scale);
        void SetFullscreen(bool fullscreen);
        void SetMusicVolume(float volume);
        void SetSoundVolume(float volume);
        void SetMasterVolume(float volume);
        void SelectNextResolution();
        void SaveNow();
    }
}
