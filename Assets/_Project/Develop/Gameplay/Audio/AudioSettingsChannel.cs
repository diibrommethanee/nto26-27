using System;
using _Project.Develop.Data.Settings;
using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.Audio
{
    public enum AudioSettingsGroup
    {
        Music,
        Sound
    }

    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioSettingsChannel : MonoBehaviour
    {
        [SerializeField] private AudioSettingsGroup group;

        private AudioSource _audioSource;
        private IGameSettings _settings;
        private float _sourceVolume;

        [Inject]
        private void Construct(IGameSettings settings) => _settings = settings;

        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            _sourceVolume = _audioSource.volume;
        }

        private void Start()
        {
            if (_settings == null)
                throw new InvalidOperationException($"No game settings were injected into {name}.");

            _settings.Changed += ApplyVolume;
            ApplyVolume();
        }

        private void OnDestroy()
        {
            if (_settings != null)
                _settings.Changed -= ApplyVolume;
        }

        private void ApplyVolume()
        {
            var multiplier = group == AudioSettingsGroup.Music
                ? _settings.MusicVolume
                : _settings.SoundVolume;
            _audioSource.volume = _sourceVolume * multiplier;
        }
    }
}
