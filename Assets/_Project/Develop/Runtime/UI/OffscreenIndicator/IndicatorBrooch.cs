using _Project.Develop.Data.Surfaces;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.UI
{
    public class IndicatorBrooch : MonoBehaviour
    {
        public const float TipX = 23f;

        [SerializeField] private RawImage[] washes;
        [SerializeField] private RawImage[] strokes;
        [SerializeField] private RawImage[] highlights;

        public void ApplyStyle(SurfaceStyle style)
        {
            var ink = Color.Lerp(style.fill, style.edge, 0.35f);
            ink.a *= 0.68f;
            var wash = ink;
            wash.a *= 0.28f;
            var chalk = Color.Lerp(style.accent, new Color32(251, 247, 243, 255), 0.46f);

            foreach (var image in washes) image.color = wash;
            foreach (var image in strokes) image.color = ink;
            foreach (var image in highlights) image.color = chalk;
        }
    }
}
