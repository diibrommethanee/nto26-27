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

            var filter = gameObject.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 1450f;
            filter.lowpassResonanceQ = 1f;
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
            float target = Time.timeScale > 0.001f ? volume * _settings.SoundVolume * _speed01 : 0f;
            _source.volume = Mathf.MoveTowards(_source.volume, target, Time.unscaledDeltaTime * 0.22f);

            if (target > 0f && !_source.isPlaying)
                _source.Play();
            else if (_source.volume == 0f && _source.isPlaying)
                _source.Stop();
        }

        private void Subscribe()
        {
            _speedSubscription?.Dispose();
            _speedSubscription = _train.Speed01.Subscribe(speed => _speed01 = Mathf.Clamp01(speed));
        }

        private void OnDisable()
        {
            _speedSubscription?.Dispose();
            _speedSubscription = null;
            _source.Stop();
            _source.volume = 0f;
        }
    }
}
