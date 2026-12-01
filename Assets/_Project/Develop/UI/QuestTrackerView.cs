using _Project.Develop.Data.Questing.Quests;
using _Project.Develop.Data.Surfaces;
using _Project.Develop.Gameplay.Audio;
using _Project.Develop.Gameplay.Quests;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Player.Abilities;
using _Project.Develop.UI.Surface;
using Cysharp.Threading.Tasks;
using PrimeTween;
using System;
using System.Linq;
using System.Threading;
using MessagePipe;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace _Project.Develop.UI
{
    public class QuestTrackerView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private const string CompletedText = "Завершено";
        
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private TextMeshProUGUI currentStepText;
        [SerializeField] private AudioClip descriptionOpenSound;
        [SerializeField] private AudioClip questSwitchSound;

        private float _minimumTrackerWidth;
        private GameObject _descriptionSection;
        private LayoutElement _descriptionLayout;
        private CanvasGroup _descriptionFade;
        private VerticalLayoutGroup _descriptionContent;
        private Tween _descriptionTween;
        private bool _descriptionOpen;
        private bool _hoverDelayElapsed;
        private CancellationTokenSource _hoverDelay;
        private CanvasGroup _group;
        private SurfaceGraphic _cover;
        private (SurfaceGraphic graphic, SurfaceStyle style, Color tint)[] _defaultSurfaces;
        private InputController _input;
        private ISubscriber<ZoomModeChanged> _zoomMode;
        private IDisposable _zoomSubscription;
        private Tween _trackerFade;
        private IBufferedSubscriber<SelectedSkillChanged> _skills;
        private IDisposable _skillSubscription;
        private bool _abilityActive;
        private bool _zoomActive;
        private bool CanShowTracker => !_zoomActive && !_abilityActive;

        private QuestService _quests;
        private IAudioService _audio;
        private Quest _currentQuest;

        [Inject]
        public void Construct(QuestService quests, InputController input, ISubscriber<ZoomModeChanged> zoomMode,
            IBufferedSubscriber<SelectedSkillChanged> skills, IAudioService audio)
        {
            _quests = quests;
            _input = input;
            _zoomMode = zoomMode;
            _skills = skills;
            _audio = audio;
        }

        private void Start()
        {
            _minimumTrackerWidth = ((RectTransform)transform).rect.width;
            _group = GetComponent<CanvasGroup>();
            _cover = GetComponent<SurfaceGraphic>();
            _cover.ShowTextureAndPattern = false;
            _defaultSurfaces = GetComponentsInChildren<SurfaceGraphic>(true)
                .Select(graphic => (graphic, graphic.style, graphic.color))
                .ToArray();
            _cover.raycastTarget = true;
            _descriptionSection = descriptionText.transform.parent.gameObject;
            _descriptionSection.transform.SetAsLastSibling();
            _descriptionContent = _descriptionSection.GetComponent<VerticalLayoutGroup>();
            _descriptionLayout = _descriptionSection.AddComponent<LayoutElement>();
            _descriptionLayout.layoutPriority = 2;
            _descriptionFade = _descriptionSection.AddComponent<CanvasGroup>();
            _descriptionFade.alpha = 0f;
            _descriptionSection.AddComponent<RectMask2D>();
            _descriptionSection.SetActive(false);
            
            _group.alpha = 0;
            _group.blocksRaycasts = false;
            
            _zoomActive = _input.IsZoomMode;
            _skillSubscription = _skills.Subscribe(change =>
            {
                if (_abilityActive == change.IsActive) return;
                _abilityActive = change.IsActive;
                RefreshTrackerVisibility();
            });
            _quests.TrackedQuestChanged += ShowQuest;
            ShowQuest(_quests.TrackedQuest);
            _zoomSubscription = _zoomMode.Subscribe(OnZoomModeChanged);
        }

        private void ApplySurfaceStyle(SurfaceStyle style)
        {
            foreach (var surface in _defaultSurfaces)
            {
                var source = SurfaceGraphic.FillSource.Fill;
                if (style != null)
                {
                    var section = surface.graphic.transform;
                    if (section == titleText.transform.parent) source = SurfaceGraphic.FillSource.Edge;
                    else if (section == currentStepText.transform.parent) source = SurfaceGraphic.FillSource.Accent;
                    else if (section == descriptionText.transform.parent) source = SurfaceGraphic.FillSource.PatternTint;
                }
                surface.graphic.FillFrom = source;
                surface.graphic.style = style != null ? style : surface.style;
                surface.graphic.color = style != null ? Color.white : surface.tint;
            }
        }

        private void ShowQuest(QuestProgress progress)
        {
            _currentQuest = progress?.Data;
            if (_currentQuest == null)
            {
                EndHover();
                _trackerFade.Stop();
                _group.alpha = 0f;
                _group.SetInteractive(false);
                return;
            }

            ApplySurfaceStyle(_currentQuest.surfaceStyle);
            titleText.text = _currentQuest.questName;
            ResizeTitle();
            descriptionText.text = progress.IsCompleted ? string.Empty : _currentQuest.description;
            currentStepText.text = progress.CurrentStep?.Data.title ?? CompletedText;
            UpdateDescriptionVisibility();
            if (CanShowTracker && !_trackerFade.isAlive && _group.alpha < 1f)
                FadeTracker(true);
        }

        private void ResizeTitle()
        {
            var title = (RectTransform)titleText.transform.parent;
            var header = (RectTransform)title.parent;
            var tracker = (RectTransform)transform;

            float textWidth = titleText.GetPreferredValues(titleText.text, float.PositiveInfinity, float.PositiveInfinity).x;
            float titleWidth = Mathf.Ceil(textWidth + title.GetComponent<VerticalLayoutGroup>().padding.horizontal);
            float stepWidth = ((RectTransform)currentStepText.transform.parent).rect.width;
            float headerWidth = Mathf.Max(titleWidth, stepWidth);
            int trackerPadding = GetComponent<VerticalLayoutGroup>().padding.horizontal;

            title.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, titleWidth);
            header.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, headerWidth);
            tracker.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Max(_minimumTrackerWidth, headerWidth + trackerPadding));
        }

        private void OnZoomModeChanged(ZoomModeChanged message)
        {
            _zoomActive = message.IsActive;
            RefreshTrackerVisibility();
        }

        private void RefreshTrackerVisibility()
        {
            EndHover();
            _trackerFade.Stop();
            if (_currentQuest)
                FadeTracker(CanShowTracker);
        }

        private void FadeTracker(bool visible)
        {
            _group.SetInteractive(false);
            _trackerFade = Tween.Alpha(_group, visible ? 1f : 0f, visible ? 0.28f : 0.18f,
                Ease.OutCubic, useUnscaledTime: true);
            if (visible)
                _trackerFade.OnComplete(this, view => view._group.SetInteractive(true));
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;

            var previousQuest = _quests.TrackedQuest;
            _quests.TrackNextActiveQuest();
            if (_quests.TrackedQuest != previousQuest)
                _audio.PlaySFX(questSwitchSound);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_hoverDelay != null) return;
            _hoverDelay = new CancellationTokenSource();
            WaitForHoverAsync(_hoverDelay.Token).Forget();
        }

        private async UniTask WaitForHoverAsync(CancellationToken token)
        {
            if (await UniTask.Delay(200, ignoreTimeScale: true, cancellationToken: token)
                .SuppressCancellationThrow()) return;

            _hoverDelayElapsed = true;
            UpdateDescriptionVisibility();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            EndHover();
        }

        private void OnDisable() => EndHover();

        private void EndHover()
        {
            _hoverDelay?.Cancel();
            _hoverDelay?.Dispose();
            _hoverDelay = null;
            _hoverDelayElapsed = false;
            UpdateDescriptionVisibility();
        }

        private void UpdateDescriptionVisibility()
        {
            bool open = _hoverDelayElapsed && !string.IsNullOrWhiteSpace(descriptionText.text);
            if (_descriptionOpen == open) return;
            _descriptionOpen = open;
            if (open)
                _audio.PlaySFX(descriptionOpenSound);
            _descriptionTween.Stop();

            var rect = (RectTransform)_descriptionSection.transform;
            float startHeight = _descriptionSection.activeSelf ? rect.rect.height : 0f;
            float startAlpha = _descriptionFade.alpha;
            _descriptionSection.SetActive(true);
            _descriptionLayout.minHeight = 0f;
            _descriptionLayout.preferredHeight = startHeight;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            float endHeight = open ? _descriptionContent.preferredHeight : 0f;

            _descriptionTween = Tween.Custom(this, 0f, 1f, open ? .28f : .18f,
                (view, t) =>
                {
                    view._descriptionLayout.preferredHeight = Mathf.Lerp(startHeight, endHeight, t);
                    view._descriptionFade.alpha = Mathf.Lerp(startAlpha, open ? 1f : 0f, t * t);
                }, open ? Ease.OutCubic : Ease.InOutSine, useUnscaledTime: true);
            _descriptionTween.OnComplete(this, view =>
            {
                view._descriptionSection.SetActive(view._descriptionOpen);
                view._descriptionLayout.minHeight = -1f;
                view._descriptionLayout.preferredHeight = -1f;
            });
        }

        private void OnDestroy()
        {
            _descriptionTween.Stop();
            _zoomSubscription?.Dispose();
            _skillSubscription?.Dispose();
            _trackerFade.Stop();
            if (_quests != null) _quests.TrackedQuestChanged -= ShowQuest;
        }
    }
}
