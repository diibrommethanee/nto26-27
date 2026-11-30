using UnityEngine;
using UnityEngine.EventSystems;

namespace _Project.Develop.UI.Cursors
{
    public class CursorToolTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private UICursor.CursorMode mode;

        private UICursor _cursor;

        internal UICursor.CursorMode Mode => mode;

        private void Awake() => _cursor = FindAnyObjectByType<UICursor>();

        public void OnPointerEnter(PointerEventData eventData) => _cursor.Hover(this);

        public void OnPointerExit(PointerEventData eventData) => _cursor.Leave(this);

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                _cursor.Press(this);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                _cursor.Release(this);
        }

        public void Enable() => enabled = true;

        public void Disable() => enabled = false;

        private void OnDisable()
        {
            if (_cursor)
            {
                _cursor.Leave(this);
                _cursor.Release(this);
            }
        }
    }
}
