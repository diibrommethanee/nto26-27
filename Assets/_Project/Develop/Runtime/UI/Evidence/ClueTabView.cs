using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.UI.Evidence
{
    public class ClueTabView : MonoBehaviour
    {
        [SerializeField] private Image preview;

        public void Show(ClueView clue)
        {
            gameObject.SetActive(clue != null);
            if (clue == null) return;

            preview.sprite = clue.Artwork;
            preview.enabled = preview.sprite != null;
            transform.SetAsLastSibling();
        }
    }
}
