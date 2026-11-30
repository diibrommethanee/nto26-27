using _Project.Develop.Data.Surfaces;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.UI
{
    public class IndicatorBrooch : MonoBehaviour
    {
        public const float TipX = 23f;

        public void Build(SurfaceStyle style)
        {
            var brush = Resources.Load<Texture2D>("CameraFeedback/Brush");
            var ink = Color.Lerp(style.fill, style.edge, 0.35f);
            var chalk = Color.Lerp(style.accent, new Color32(251, 247, 243, 255), 0.46f);
            ink.a *= 0.68f;

            // A rotated corner of the camera frame: ink under chalk.
            foreach (int sign in new[] { -1, 1 })
            {
                var tail = new Vector2(-9f, sign * 19f);
                var tip = new Vector2(TipX - 4f, 0f);
                var arm = tip - tail;
                var center = (tail + tip) * 0.5f;
                float angle = Mathf.Atan2(arm.y, arm.x) * Mathf.Rad2Deg;
                Mark("Shadow", center + Vector2.down * 2f, new Vector2(arm.magnitude + 4f, 17f), angle,
                    brush, new Color(0f, 0f, 0f, 0.28f));
                transform.GetChild(transform.childCount - 1).SetAsFirstSibling();
                var wash = ink;
                wash.a *= 0.28f;
                Mark("Ink wash", center, new Vector2(arm.magnitude + 4f, 17f), angle, brush, wash);
                Mark("Ink stroke", center, new Vector2(arm.magnitude, 12f), angle, brush, ink);
                Mark("Chalk stroke", center, new Vector2(arm.magnitude, 7f), angle, brush, chalk);
            }

            Mark("Inner diamond", new Vector2(-6f, 0f), new Vector2(8f, 8f), 45f, null, ink);
        }

        private void Mark(string label, Vector2 center, Vector2 size, float angle, Texture texture, Color tint)
        {
            var mark = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage))
                .GetComponent<RawImage>();
            var rect = mark.rectTransform;
            rect.SetParent(transform, false);
            rect.anchoredPosition = center;
            rect.sizeDelta = size;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            mark.texture = texture;
            mark.color = tint;
            mark.raycastTarget = false;
        }
    }
}
