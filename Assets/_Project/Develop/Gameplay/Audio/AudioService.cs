using System.Collections.Generic;
using _Project.Develop.Data.Settings;
using VContainer;
using UnityEngine;

namespace _Project.Develop.Gameplay.Audio
{
    public class AudioService : MonoBehaviour, IAudioService
    {
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource musicSource;

        private readonly HashSet<AudioClip> _playedThisFrame = new();
        private int _soundFrame = -1;
        private IGameSettings _settings;

        [Inject]
        private void Construct(IGameSettings settings)
        {
            _settings = settings;
            _settings.Changed += ApplyVolume;
            ApplyVolume();
        }

        private void ApplyVolume()
        {
            sfxSource.volume = _settings.SoundVolume;
            musicSource.volume = _settings.MusicVolume;
        }

        private void OnDestroy() => _settings.Changed -= ApplyVolume;

        public void PlaySFX(AudioClip clip)
        {
            if (clip == null)
                return;

            if (_soundFrame != Time.frameCount)
            {
                _soundFrame = Time.frameCount;
                _playedThisFrame.Clear();
            }

            if (_playedThisFrame.Add(clip))
                sfxSource.PlayOneShot(clip);
        }

        public void PlaySFXAt(AudioClip clip, Vector3 position)
        {
            if (clip == null)
                return;

            AudioSource.PlayClipAtPoint(clip, position, _settings.SoundVolume);
        }

        public void PlayMusic(AudioClip clip)
        {
            if (clip == null)
                return;

            musicSource.clip = clip;
            musicSource.loop = true;
            musicSource.Play();
        }

        public void StopMusic()
        {
            musicSource.Stop();
        }
    }
}
