using _Project.Develop.Data.Evidence;
using _Project.Develop.Data.Npc;
using _Project.Develop.Data.Settings;
using _Project.Develop.Data.Surfaces;
using _Project.Develop.Gameplay.NPC;
using _Project.Develop.Gameplay.Npc;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Audio;
using PrimeTween;
using _Project.Develop.Gameplay.Dialogue;
using _Project.Develop.UI.Timeline;
using _Project.Develop.UI.Evidence;
using _Project.Develop.UI.Surface;
using System;
using System.Collections.Generic;
using MessagePipe;
using TMPEffects.CharacterData;
using TMPEffects.Components;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace _Project.Develop.UI.Dialogue
{
    public class DialogueView : MonoBehaviour
    {
        [SerializeField] private TMP_Text characterText;
        [SerializeField] private TMP_Text contentText;
        [SerializeField] private RectTransform choicesContainer;

        [Header("Typing sound")]
        [SerializeField] private AudioClip typingSound;
        [SerializeField] private AudioClip buttonHoverSound;
        [SerializeField] private AudioClip skipSound;
        [SerializeField, Min(1)] private int charactersPerTypingSound = 3;
        
        [SerializeField] private EvidenceView notebook;

        [Header("World dialogue")]
        [SerializeField] private Canvas worldCanvas;
        [SerializeField] private TMP_Text worldCharacter;
        [SerializeField] private TMP_Text worldContent;
        [SerializeField] private Button worldContinue;
        [SerializeField] private RectTransform worldBlob;
        [SerializeField] private NpcData playerSpeaker;
        [SerializeField] private Transform playerDialogueAnchor;

        private const float MinWorldBlobHeight = 110f;
        private int _worldLineShownFrame = -1;
        private TMPWriter _worldWriter;
        private SurfaceGraphic _worldSurface;
        private SurfaceStyle _defaultWorldStyle;
        private CanvasGroup _worldGroup;
        private InputController _input;
        private IGameSettings _settings;
        private readonly Dictionary<TMP_Text, float> _baseFontSizes = new();
        private float _appliedTextSizeScale = 1f;
        private ISubscriber<ZoomModeChanged> _zoomMode;
        private IBufferedSubscriber<SavingVisibilityChanged> _saving;
        private IDisposable _hudVisibilitySubscription;
        private Tween _hudFade;
        private float _hudAlpha;
        private bool _hudHidden;
        private bool _panelVisible;
        private Tween _blobEntrance;
        private Vector3 _canvasWorldScale;
        private TMPWriter ActiveWriter => worldCanvas ? _worldWriter : _contentWriter;
        private Clue _lineClue;
        private IAudioService _audioService;
        private int _charactersSinceTypingSound;
        private bool _skipTypingSound;

        private CanvasGroup _group;
        private Button _continueButton;
        private DayEndingCutscene _dayEndingCutscene;

        private TMPWriter _contentWriter;
        private Button _choiceTemplate;

        private DialogueRunner _runner;
        [SerializeField] private _Project.Develop.Gameplay.Camera.CameraController dialogueCamera;
        private NpcInteractedEvent _interaction;
        private IDisposable _interactionSubscription;
        private IDisposable _dialogueSubscription;
        private IDisposable _endedSubscription;
        
        private readonly List<Button> _choiceButtons = new();
        private IDisposable _choicesSubscription;

        [Inject]
        public void Construct(DialogueRunner runner, ISubscriber<DialogueShown> dialogueSubscriber,
            ISubscriber<DialogueEnded> endedSubscriber, ISubscriber<DialogueChoicesShown> choicesSubscriber,
            ISubscriber<NpcInteractedEvent> interactionSubscriber,
            InputController input, ISubscriber<ZoomModeChanged> zoomMode,
            IBufferedSubscriber<SavingVisibilityChanged> saving,
            IGameSettings settings, IAudioService audioService)
        {
            _runner = runner;
            _runner.ContinueRequested += OnContinueClicked;
            _input = input;
            _zoomMode = zoomMode;
            _saving = saving;
            _settings = settings;
            _audioService = audioService;
            _interactionSubscription = interactionSubscriber.Subscribe(message => _interaction = message);
            _dialogueSubscription = dialogueSubscriber.Subscribe(OnDialogueShown);
            _endedSubscription = endedSubscriber.Subscribe(OnDialogueEnded);
            _choicesSubscription = choicesSubscriber.Subscribe(OnChoicesShown);
        }

        private void Start()
        {
            _group = GetComponent<CanvasGroup>();
            _choiceTemplate = choicesContainer.GetComponentInChildren<Button>(true);
            _settings.Changed += ApplyTextSize;
            ApplyTextSize();
            _dayEndingCutscene = FindAnyObjectByType<DayEndingCutscene>();
            _hudHidden = _input.IsZoomMode;
            _hudAlpha = _hudHidden ? 0f : 1f;
            SetVisible(false);

            if (worldCanvas)
            {
                _canvasWorldScale = worldCanvas.transform.lossyScale;
                worldContent.verticalAlignment = VerticalAlignmentOptions.Top;
                _worldWriter = worldContent.GetComponent<TMPWriter>();
                _worldWriter.OnCharacterShown.AddListener(OnWorldCharacterShown);
                _worldWriter.OnSkipWriter.AddListener(OnWorldWriterSkipped);
                _worldSurface = worldBlob.GetComponent<SurfaceGraphic>();
                var bubbleMaterial = _worldSurface.defaultMaterial;
                // Reserve stencil bit 7 for the visible speech-bubble silhouette.
                bubbleMaterial.SetInt("_Stencil", 128);
                bubbleMaterial.SetInt("_StencilWriteMask", 128);
                bubbleMaterial.SetInt("_StencilOp", (int)UnityEngine.Rendering.StencilOp.Replace);
                bubbleMaterial.EnableKeyword("UNITY_UI_ALPHACLIP");
                _defaultWorldStyle = _worldSurface.style;
                if (!worldCanvas.TryGetComponent(out _worldGroup))
                    _worldGroup = worldCanvas.gameObject.AddComponent<CanvasGroup>();
                worldContinue.onClick.AddListener(OnContinueClicked);
                HideWorldLine();
            }
            else
            {
                _continueButton = GetComponent<Button>();
                _contentWriter = contentText.GetComponent<TMPWriter>();
                _contentWriter.OnCharacterShown.AddListener(OnContentCharacterShown);
                ClearText();
                _continueButton.onClick.AddListener(OnContinueClicked);
            }

            ApplyHudAlpha(_hudAlpha);
            _hudVisibilitySubscription = new HudVisibilitySubscription(_zoomMode, _saving, _input.IsZoomMode, SetHudHidden);
        }

        private void OnDialogueShown(DialogueShown message)
        {
            _charactersSinceTypingSound = 0;
            ClearChoices();
            
            if (dialogueCamera && _runner.Interlocutor && _interaction.Npc == _runner.Interlocutor)
                dialogueCamera.Dialogue.Begin(playerDialogueAnchor, _interaction.DialogueAnchor);
            var dialogue = message.dialogue;
            _lineClue = dialogue.clue;
            var text = DialogueMarkup.Format(dialogue.text, _lineClue && notebook);
            var speakerName = !string.IsNullOrWhiteSpace(dialogue.overrideName) ? dialogue.overrideName
                : dialogue.character != null ? dialogue.character.displayName
                    : string.Empty;

            if (worldCanvas)
            {
                SetVisible(false);
                ShowWorldLine(dialogue.character, speakerName, text);
                return;
            }

            _contentWriter.StopWriter();
            characterText.text = speakerName;
            SetVisible(true);

            _contentWriter.SetText(text);
            _contentWriter.StartWriter();
        }

        private void ShowWorldLine(NpcData speaker, string speakerName, string text)
        {
            var lineSpeaker = speaker != null ? speaker : _runner.Interlocutor;
            var speakerStyle = lineSpeaker != null ? lineSpeaker.surfaceStyle : null;
            _worldSurface.style = speakerStyle != null ? speakerStyle : _defaultWorldStyle;

            var isPlayerSpeaking = speaker != null && speaker == playerSpeaker;
            var anchor = isPlayerSpeaking ? playerDialogueAnchor
                : FindAnchor(lineSpeaker);
            if (anchor == null)
            {
                HideWorldLine();
                return;
            }

            PlaceWorldBubble(anchor, followAnchor: !isPlayerSpeaking);
            worldCharacter.text = speakerName;
            worldCharacter.gameObject.SetActive(!string.IsNullOrEmpty(speakerName));
            worldBlob.sizeDelta = new Vector2(
                Mathf.Clamp(worldContent.GetPreferredValues(text).x + 64f, 270f, 520f),
                MinWorldBlobHeight);

            _blobEntrance.Stop();
            worldBlob.localScale = Vector3.one * 0.94f;
            _blobEntrance = Tween.Scale(worldBlob, 1f, 0.19f, Ease.OutCubic);
            if (_worldWriter.IsWriting) _worldWriter.StopWriter();
            _worldWriter.SetText(text);
            worldContent.ForceMeshUpdate();
            _worldLineShownFrame = Time.frameCount;
            _worldWriter.RestartWriter();
        }

        private void PlaceWorldBubble(Transform anchor, bool followAnchor)
        {
            var canvasTransform = worldCanvas.transform;
            canvasTransform.SetParent(null, true);
            canvasTransform.SetPositionAndRotation(anchor.position, Quaternion.identity);
            canvasTransform.localScale = _canvasWorldScale;
            if (followAnchor)
                canvasTransform.SetParent(anchor, true);

            var anchorParent = anchor.parent;
            var opensRight = anchorParent == null || anchor.position.x >= anchorParent.position.x;
            worldBlob.pivot = new Vector2(opensRight ? 0f : 1f, 0f);
            worldBlob.anchoredPosition = Vector2.zero;
            worldCanvas.gameObject.SetActive(true);
        }

        private void OnWorldCharacterShown(TMPWriter writer, CharData character)
        {
            PlayTypingSound(worldContent, character);
            var index = character.info.index;
            if (worldContent.textInfo.characterInfo[index].isVisible)
                ResizeWorldBlob(index);
        }

        private void OnContentCharacterShown(TMPWriter writer, CharData character)
        {
            PlayTypingSound(contentText, character);
        }

        private float _nextTypingSoundAt;

        private void PlayTypingSound(TMP_Text text, CharData character)
        {
            if (_skipTypingSound || typingSound == null || _audioService == null)
                return;

            int index = character.info.index;
            if (index < 0 || index >= text.textInfo.characterCount || !text.textInfo.characterInfo[index].isVisible)
                return;

            _charactersSinceTypingSound++;
            if (_charactersSinceTypingSound < Mathf.Max(1, charactersPerTypingSound))
                return;

            if (Time.unscaledTime < _nextTypingSoundAt)
                return;

            _charactersSinceTypingSound = 0;
            _nextTypingSoundAt = Time.unscaledTime + 0.13f;
            _audioService.PlaySFX(typingSound);
        }

        private void OnWorldWriterSkipped(TMPWriter writer, int endIndex)
        {
            var characters = worldContent.textInfo.characterInfo;
            var index = endIndex - 1;
            while (index >= 0 && !characters[index].isVisible)
                index--;

            if (index >= 0)
                ResizeWorldBlob(index);
        }

        private void ResizeWorldBlob(int characterIndex)
        {
            var textInfo = worldContent.textInfo;
            var lineIndex = textInfo.characterInfo[characterIndex].lineNumber;
            var textHeight = textInfo.lineInfo[0].ascender - textInfo.lineInfo[lineIndex].descender;
            var height = Mathf.Max(MinWorldBlobHeight, textHeight + 80f);
            if (!Mathf.Approximately(worldBlob.rect.height, height))
                worldBlob.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        private Transform FindAnchor(NpcData speaker)
        {
            if (!speaker) return null;
            if (speaker == _interaction.Npc)
                return _interaction.DialogueAnchor;

            foreach (var npc in FindObjectsByType<NpcInteract>(FindObjectsInactive.Exclude))
                if (npc && npc.gameObject.activeInHierarchy && npc.Data == speaker)
                    return npc.DialogueAnchor;
            return null;
        }

        private void SetHudHidden(bool hidden, bool saveTransition)
        {
            if (_hudHidden == hidden)
                return;

            _hudHidden = hidden;
            _hudFade.Stop();
            ApplyHudAlpha(_hudAlpha);

            var target = _hudHidden ? 0f : 1f;
            if (_hudAlpha == target)
                return;

            _hudFade = Tween.Custom(this, _hudAlpha, target, _hudHidden ? .22f : .3f,
                (view, alpha) => view.ApplyHudAlpha(alpha), Ease.InOutSine, useUnscaledTime: true);
        }

        private void ApplyHudAlpha(float alpha)
        {
            _hudAlpha = alpha;
            var canInteract = !_hudHidden && alpha >= .999f;

            _group.alpha = _panelVisible ? alpha : 0f;
            _group.SetInteractive(_panelVisible && canInteract);

            if (_worldGroup != null)
            {
                _worldGroup.alpha = alpha;
                _worldGroup.SetInteractive(canInteract);
            }
        }

        private void HideWorldLine()
        {
            if (!worldCanvas) return;
            _blobEntrance.Stop();
            if (_worldWriter.IsWriting) _worldWriter.StopWriter();
            worldCanvas.gameObject.SetActive(false);
        }

        private bool CanOfferTea => _dayEndingCutscene != null && _dayEndingCutscene.CanServeTea(_interaction.Npc);

        private void OnOfferTeaClicked()
        {
            if (CanOfferTea) _dayEndingCutscene.BeginNpcTea(_interaction.Npc);
        }

        private void OnChoicesShown(DialogueChoicesShown message)
        {
            ClearChoices();
            HideWorldLine();
            if (!worldCanvas)
            {
                _contentWriter.StopWriter();
                contentText.enabled = false;
            }

            for (var i = 0; i < message.choices.Count; i++)
            {
                var index = i;
                AddChoiceButton(message.choices[index].text, () => _runner.Choose(index));
            }

            if (CanOfferTea) AddChoiceButton("ÃÅ¸Ã‘â‚¬ÃÂµÃÂ´ÃÂ»ÃÂ¾ÃÂ¶ÃÂ¸Ã‘â€šÃ‘Å’ Ã‘â€¡ÃÂ°ÃÂ¹", OnOfferTeaClicked);

            SetVisible(true);
        }

        private void AddChoiceButton(string label, UnityEngine.Events.UnityAction onClick)
        {
            var button = Instantiate(_choiceTemplate, choicesContainer);
            button.GetComponentInChildren<TMP_Text>(true).text = label;
            button.onClick.AddListener(() =>
            {
                _audioService.PlaySFX(skipSound);
                onClick();
            });
            BindChoiceHoverSound(button);
            _choiceButtons.Add(button);
            button.gameObject.SetActive(true);
            ApplyTextSize();
        }

        private void BindChoiceHoverSound(Button button)
        {
            if (buttonHoverSound == null)
                return;

            var trigger = button.GetComponent<EventTrigger>();
            if (trigger == null)
                trigger = button.gameObject.AddComponent<EventTrigger>();

            var entry = trigger.triggers.Find(item => item.eventID == EventTriggerType.PointerEnter);
            if (entry == null)
            {
                entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                trigger.triggers.Add(entry);
            }

            entry.callback.AddListener(_ => _audioService?.PlaySFX(buttonHoverSound));
        }

        private void ClearChoices()
        {
            foreach (var button in _choiceButtons)
            {
                button.gameObject.SetActive(false);
                Destroy(button.gameObject);
            }

            _choiceButtons.Clear();
            if (!worldCanvas) contentText.enabled = true;
        }

        private void OnDialogueEnded(DialogueEnded message)
        {
            if (dialogueCamera) dialogueCamera.Dialogue.End();
            _interaction = default;
            ClearChoices();
            SetVisible(false);
            HideWorldLine();
            if (!worldCanvas) ClearText();
        }

        private void OnContinueClicked()
        {
            if (!_runner.IsRunning || _runner.IsChoosing || _worldLineShownFrame == Time.frameCount)
                return;

            var writer = ActiveWriter;
            if (writer.IsWriting)
            {
                if (skipSound != null)
                    _audioService?.PlaySFX(skipSound);

                _skipTypingSound = true;
                try
                {
                    writer.SkipWriter();
                }
                finally
                {
                    _skipTypingSound = false;
                }
                return;
            }
            
            _audioService.PlaySFX(skipSound);

            if (notebook && _lineClue)
            {
                notebook.ContinueWithClueText(_lineClue, worldCanvas ? worldContent : contentText, _runner.Continue);
                return;
            }

            _runner.Continue();
        }

        private void SetVisible(bool visible)
        {
            _panelVisible = visible;
            ApplyHudAlpha(_hudAlpha);
        }
        
        private void ClearText()
        {
            characterText.text = string.Empty;
            
            _contentWriter.StopWriter();
            _contentWriter.SetText(string.Empty);
        }

        private void OnDestroy()
        {
            _interactionSubscription?.Dispose();
            _dialogueSubscription?.Dispose();
            _endedSubscription?.Dispose();
            _choicesSubscription?.Dispose();
            if (_settings != null)
                _settings.Changed -= ApplyTextSize;
            _hudVisibilitySubscription?.Dispose();
            _runner.ContinueRequested -= OnContinueClicked;
            _hudFade.Stop();

            if (_continueButton) _continueButton.onClick.RemoveListener(OnContinueClicked);
            if (worldContinue) worldContinue.onClick.RemoveListener(OnContinueClicked);
            if (_worldWriter)
            {
                _worldWriter.OnCharacterShown.RemoveListener(OnWorldCharacterShown);
                _worldWriter.OnSkipWriter.RemoveListener(OnWorldWriterSkipped);
            }
            if (_contentWriter)
                _contentWriter.OnCharacterShown.RemoveListener(OnContentCharacterShown);
            _blobEntrance.Stop();
        }

        private void ApplyTextSize()
        {
            if (_settings == null)
                return;

            ApplyTextSize(characterText);
            ApplyTextSize(contentText);
            ApplyTextSize(worldCharacter);
            ApplyTextSize(worldContent);
            foreach (var text in choicesContainer.GetComponentsInChildren<TMP_Text>(true))
                ApplyTextSize(text);

            _appliedTextSizeScale = _settings.TextSizeScale;
        }

        private void ApplyTextSize(TMP_Text text)
        {
            if (!text)
                return;

            if (!_baseFontSizes.TryGetValue(text, out var baseSize))
            {
                baseSize = text.fontSize / _appliedTextSizeScale;
                _baseFontSizes.Add(text, baseSize);
            }

            text.fontSize = baseSize * _settings.TextSizeScale;
        }
    }
}
