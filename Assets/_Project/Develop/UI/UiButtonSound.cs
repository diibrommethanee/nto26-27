using _Project.Develop.Gameplay.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace _Project.Develop.UI
{
    [RequireComponent(typeof(Button))]
    public class UIButtonSound : MonoBehaviour, IPointerEnterHandler
    {
        [SerializeField] private AudioClip clickSound;
        [SerializeField] private AudioClip hoverSound;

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

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (hoverSound != null)
                _audioService?.PlaySFX(hoverSound);
        }
    }
}
