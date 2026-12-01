using UnityEngine;

namespace _Project.Develop.Gameplay.Audio
{
    public class AudioService : IAudioService
    {
        private readonly AudioManager _audioManager;

        public AudioService(AudioManager audioManager)
        {
            _audioManager = audioManager;
        }

        public void PlaySFX(AudioClip clip)
        {
            _audioManager.PlaySFX(clip);
        }

        public void PlaySFXAt(AudioClip clip, Vector3 position)
        {
            _audioManager.PlaySFXAt(clip, position);
        }

        public void PlayMusic(AudioClip clip)
        {
            _audioManager.PlayMusic(clip);
        }

        public void StopMusic()
        {
            _audioManager.StopMusic();
        }
    }
}