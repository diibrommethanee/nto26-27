using System;
using MessagePipe;
using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.Dialogue
{
    public class DialogueSceneEventTarget : MonoBehaviour
    {
        private enum Action
        {
            Show,
            Hide,
            Toggle
        }

        [SerializeField] private string eventId;
        [SerializeField] private GameObject target;
        [SerializeField] private Action action = Action.Show;

        private ISubscriber<DialogueSceneEvent> _subscriber;
        private IDisposable _subscription;

        [Inject]
        private void Construct(ISubscriber<DialogueSceneEvent> subscriber)
        {
            _subscriber = subscriber;
            if (isActiveAndEnabled)
                Subscribe();
        }

        private void OnEnable()
        {
            if (_subscriber != null)
                Subscribe();
        }

        private void OnDisable()
        {
            _subscription?.Dispose();
            _subscription = null;
        }

        private void Subscribe()
        {
            _subscription?.Dispose();
            _subscription = _subscriber.Subscribe(Handle);
        }

        private void Handle(DialogueSceneEvent message)
        {
            if (string.IsNullOrWhiteSpace(eventId) || message.eventId != eventId.Trim())
                return;

            var targetObject = target != null ? target : gameObject;
            switch (action)
            {
                case Action.Show:
                    targetObject.SetActive(true);
                    break;
                case Action.Hide:
                    targetObject.SetActive(false);
                    break;
                case Action.Toggle:
                    targetObject.SetActive(!targetObject.activeSelf);
                    break;
            }
        }
    }
}
