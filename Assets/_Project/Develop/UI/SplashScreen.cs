using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public class SplashScreen : MonoBehaviour
    {
        [SerializeField] private GameObject mainMenu;
        [SerializeField] private List<CanvasGroup> elements = new();
        [SerializeField] private Image sky;
        [SerializeField] private Material skyMaterial;
        [SerializeField, Min(.01f)] private float fadeDuration = .5f;
        [SerializeField, Min(0f)] private float displayDuration = 1.5f;

        private static bool shown;
        private static readonly int Clock = Shader.PropertyToID("_Clock");
        private static readonly int Chapter = Shader.PropertyToID("_Chapter");
        private Material skyInstance;
        private Sequence sequence;
        private float startTime;
        private Image startupCover;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => shown = false;

        private void Awake()
        {
            mainMenu.SetActive(true);
            if (shown)
            {
                Destroy(gameObject);
                return;
            }

            shown = true;
            DontDestroyOnLoad(gameObject);
            mainMenu.GetComponent<CanvasGroup>().interactable = false;
            skyInstance = new Material(skyMaterial);
            sky.material = skyInstance;
            startTime = Time.unscaledTime;
            var cover = new GameObject("Startup Cover", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)cover.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            startupCover = cover.GetComponent<Image>();
            startupCover.color = new Color32(219, 216, 243, 255);
            startupCover.raycastTarget = false;
            foreach (var element in elements)
            {
                element.alpha = 0f;
                element.interactable = false;
                element.blocksRaycasts = false;
            }
        }

        private System.Collections.IEnumerator Start()
        {
            if (!skyInstance) yield break;

            while (!Application.isEditor && !UnityEngine.Rendering.SplashScreen.isFinished)
                yield return null;

            startTime = Time.unscaledTime;
            sequence = Sequence.Create(useUnscaledTime: true);
            sequence.Chain(Tween.Custom(1f, 0f, .4f, alpha => startupCover.color =
                new Color(219f / 255f, 216f / 255f, 243f / 255f, alpha), Ease.InOutSine));
            sequence.ChainCallback(() => Destroy(startupCover.gameObject));
            for (int i = 0; i < elements.Count; i++)
            {
                var logo = elements[i];
                var scale = logo.transform.localScale;
                logo.transform.localScale = scale * .91f;
                sequence.Chain(Tween.Alpha(logo, 1f, fadeDuration, Ease.InOutSine))
                    .Group(Tween.Scale(logo.transform, scale, fadeDuration + displayDuration, Ease.OutCubic));
                if (i == 1)
                    sequence.Group(Tween.Custom(0f, 1f, fadeDuration, value => skyInstance.SetFloat(Chapter, value)));
                sequence.Chain(Tween.Alpha(logo, 0f, fadeDuration, Ease.InOutSine));
            }
            sequence.Chain(Tween.Alpha(GetComponent<CanvasGroup>(), 0f, .55f, Ease.InOutSine));
            sequence.ChainCallback(() =>
            {
                mainMenu.GetComponent<CanvasGroup>().interactable = true;
                Destroy(gameObject);
            });
        }

        private void Update()
        {
            if (skyInstance) skyInstance.SetFloat(Clock, Time.unscaledTime - startTime);
        }

        private void OnDestroy()
        {
            sequence.Stop();
            Destroy(skyInstance);
        }
    }
}
