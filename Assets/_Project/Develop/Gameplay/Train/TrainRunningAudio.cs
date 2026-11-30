using System;
using _Project.Develop.Data.Settings;
using R3;
using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.Train
{
    public class TrainRunningAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip runningClip;
        [SerializeField, Range(0f, 1f)] private float volume = 0.6f;

        private TrainMovement _train;
        private IGameSettings _settings;
        private AudioSource _source;
        private IDisposable _speedSubscription;
        private float _speed01;

        [Inject]
        private void Construct(TrainMovement train, IGameSettings settings)
        {
            _train = train;
            _settings = settings;
        }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            if (_source == null)
                _source = gameObject.AddComponent<AudioSource>();

            _source.playOnAwake = false;
            _source.loop = true;
            _source.spatialBlend = 0f;
            _source.dopplerLevel = 0f;
            _source.clip = runningClip;
            _source.volume = 0f;
        }

        private void OnEnable()
        {
            if (_source != null && _train != null && _settings != null)
                Subscribe();
        }

        private void Start()
        {
            if (_train != null && _settings != null)
                Subscribe();
        }

        private void Update()
        {
            if (Time.timeScale <= 0.001f)
            {
                StopAudio();
                return;
            }

            if (_speed01 > 0.001f && runningClip != null && _source != null && !_source.isPlaying)
                StartAudio();
        }

        private void Subscribe()
        {
            _speedSubscription?.Dispose();
            _speedSubscription = _train.Speed01.Subscribe(ApplySpeed);
            _settings.Changed -= ApplySettings;
            _settings.Changed += ApplySettings;
        }

        private void ApplySpeed(float speed01)
        {
            _speed01 = Mathf.Clamp01(speed01);
            if (runningClip == null || _source == null)
                return;

            if (_speed01 > 0.001f && Time.timeScale > 0.001f)
            {
                StartAudio();
            }
            else
            {
                StopAudio();
            }
        }

        private void StartAudio()
        {
            if (_source == null || runningClip == null)
                return;

            if (!_source.isPlaying)
                _source.Play();
            ApplySettings();
        }

        private void StopAudio()
        {
            if (_source == null)
                return;

            if (_source.isPlaying)
                _source.Stop();
            _source.volume = 0f;
        }

        private void ApplySettings()
        {
            if (_source == null)
                return;

            _source.volume = Time.timeScale > 0.001f && _speed01 > 0.001f
                ? volume * _settings.SoundVolume * _speed01
                : 0f;
        }

        private void OnDisable()
        {
            _speedSubscription?.Dispose();
            _speedSubscription = null;
            if (_settings != null)
                _settings.Changed -= ApplySettings;
            StopAudio();
        }
    }
}
