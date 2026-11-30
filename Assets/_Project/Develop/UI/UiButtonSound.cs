using _Project.Develop.Gameplay.Audio;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace _Project.Develop.UI
{
    [RequireComponent(typeof(Button))]
    public class UIButtonSound : MonoBehaviour
    {
        [SerializeField] private AudioClip clickSound;

        private IAudioService _audioService;
        private Button _button;

        [Inject]
        private void Construct(IAudioService audioService)
        {
            _audioService = audioService;
        }

        private void Awake()
        {
            _button = GetComponent<Button>();
            _button.onClick.AddListener(PlayClick);
        }

        private void OnDestroy()
        {
            _button.onClick.RemoveListener(PlayClick);
        }

        private void PlayClick()
        {

            if (clickSound == null)
            {
                return;
            }

            if (_audioService == null)
            {
                return;
            }

            _audioService.PlaySFX(clickSound);
        }
    }
}