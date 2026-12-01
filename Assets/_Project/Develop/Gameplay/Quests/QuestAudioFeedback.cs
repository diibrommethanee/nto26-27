using System;
using _Project.Develop.Gameplay.Audio;
using MessagePipe;
using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.Quests
{
    public sealed class QuestAudioFeedback : MonoBehaviour
    {
        [SerializeField] private AudioClip acceptedSound;
        [SerializeField] private AudioClip completedSound;

        private IAudioService _audioService;
        private IDisposable _startedSubscription;
        private IDisposable _completedSubscription;

        [Inject]
        private void Construct(
            ISubscriber<QuestStartedEvent> startedSubscriber,
            ISubscriber<QuestCompletedEvent> completedSubscriber,
            IAudioService audioService)
        {
            _audioService = audioService;
            _startedSubscription = startedSubscriber.Subscribe(_ => Play(acceptedSound));
            _completedSubscription = completedSubscriber.Subscribe(_ => Play(completedSound));
        }

        private void Play(AudioClip clip)
        {
            if (clip != null)
                _audioService?.PlaySFX(clip);
        }

        private void OnDestroy()
        {
            _startedSubscription?.Dispose();
            _completedSubscription?.Dispose();
        }
    }
}
