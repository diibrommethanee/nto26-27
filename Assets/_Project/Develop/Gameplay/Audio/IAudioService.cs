using UnityEngine;

namespace _Project.Develop.Gameplay.Audio
{
    public interface IAudioService
    {
        void PlaySFX(AudioClip clip);
        void PlaySFXAt(AudioClip clip, Vector3 position);
        void PlayMusic(AudioClip clip);
        void StopMusic();
    }
}