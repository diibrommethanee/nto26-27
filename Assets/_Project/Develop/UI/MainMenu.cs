using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private Button play;
        [SerializeField] private Button settings;
        [SerializeField] private PauseMenuView pauseMenuView;
        [SerializeField] private Image background;
        [SerializeField] private Image scenery;
        [SerializeField] private RectTransform candle;
        [SerializeField, Range(0f, 1f)] private float candleIntensity = .65f;
        [SerializeField] private Shader backdropShader;
        [SerializeField] private Sprite starSprite;
        [SerializeField, Range(0f, 2f)] private float starIntensity = .85f;
        private static readonly int Clock = Shader.PropertyToID("_Clock");
        private static readonly int StarIntensity = Shader.PropertyToID("_StarIntensity");
        private static readonly int StarTex = Shader.PropertyToID("_StarTex");
        private static readonly int StarUV = Shader.PropertyToID("_StarUV");
        private static readonly int StarAspect = Shader.PropertyToID("_StarAspect");
        private static readonly int CandleLight = Shader.PropertyToID("_CandleLight");
        private static readonly int Scenery = Shader.PropertyToID("_Scenery");
        private Material backdrop;
        private Material sceneryMaterial;
        private CanvasGroup menuCanvas;
        private Canvas canvas;
        private bool opening;
        private Tween backdropFade;

        private void Awake()
        {
            if (play == null || settings == null || pauseMenuView == null || background == null
                || scenery == null || candle == null || backdropShader == null || starSprite == null)
                throw new System.InvalidOperationException(
                    $"Main menu references are not assigned on {name}.");

            DontDestroyOnLoad(gameObject);
            background.gameObject.SetActive(true);
            DontDestroyOnLoad(pauseMenuView.gameObject);
            backdrop = new Material(backdropShader);
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(starSprite);
            backdrop.SetTexture(StarTex, starSprite.texture);
            backdrop.SetVector(StarUV, uv);
            backdrop.SetFloat(StarAspect, starSprite.rect.width / starSprite.rect.height);
            background.material = backdrop;
            sceneryMaterial = new Material(backdrop);
            sceneryMaterial.SetFloat(Scenery, 1f);
            scenery.material = sceneryMaterial;
            canvas = GetComponent<Canvas>();
            menuCanvas = GetComponent<CanvasGroup>();
            menuCanvas.alpha = 0f;
            backdropFade = Tween.Alpha(menuCanvas, 1f, .45f, Ease.OutCubic, useUnscaledTime: true);
            play.onClick.AddListener(Open);
            settings.onClick.AddListener(OpenSettings);
        }

        public void QuitGame()
        {
            Application.Quit();
            print("Quit Game");
        }

        private void LateUpdate()
        {
            backdrop.SetFloat(Clock, Time.unscaledTime);
            backdrop.SetFloat(StarIntensity, starIntensity);
            sceneryMaterial.SetFloat(Clock, Time.unscaledTime);

            var rect = candle.rect;
            var wick = candle.TransformPoint(new Vector3(rect.center.x, Mathf.Lerp(rect.yMin, rect.yMax, .87f)));
            var screen = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, wick);
            var light = new Vector4(screen.x / Screen.width, screen.y / Screen.height, candleIntensity, 0f);
            backdrop.SetVector(CandleLight, light);
            sceneryMaterial.SetVector(CandleLight, light);
        }

        private void Open()
        {
            if (opening || pauseMenuView.SettingsOverlayVisible)
                return;

            opening = true;
            menuCanvas.interactable = false;
            backdropFade.Stop();
            backdropFade = Tween.Alpha(menuCanvas, 0f, .42f, Ease.InOutCubic, useUnscaledTime: true);
            backdropFade.OnComplete(this, menu =>
            {
                Time.timeScale = 1f;
                Destroy(menu.gameObject);
            });
        }

        private void OpenSettings()
        {
            if (opening || pauseMenuView.SettingsOverlayVisible)
                return;

            pauseMenuView.gameObject.SetActive(true);
            pauseMenuView.OpenSettingsFromMainMenu();
        }

        private void OnDestroy()
        {
            if (play != null)
                play.onClick.RemoveListener(Open);
            if (settings != null)
                settings.onClick.RemoveListener(OpenSettings);
            backdropFade.Stop();
            Destroy(backdrop);
            Destroy(sceneryMaterial);
            if (pauseMenuView != null)
                Destroy(pauseMenuView.gameObject);
        }
    }
}