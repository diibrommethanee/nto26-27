using System;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Player.Abilities;
using MessagePipe;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

using _Project.Develop.Data.Questing.Rewards;

namespace _Project.Develop.UI
{
    public class AbilityIconView : MonoBehaviour
    {
        [SerializeField] private Transform hearingIcon;
        [SerializeField] private Image hearingShadow;
        [SerializeField] private Transform smellIcon;
        [SerializeField] private Image smellShadow;

        private InputController _input;
        private IDisposable _unlock;
        private Tween _reveal;
        private void Start() => SetVisibility(_visibility);
        private void RefreshAccess() => SetVisibility(_visibility);
        private Icon _hearing;
        private Icon _smell;
        private IDisposable _skillSubscription;
        private Tween _transition;
        private Tween _hudFade;
        private IDisposable _hudVisibilitySubscription;
        private float _visibility;
        private float _selection;
        private SkillType _selectedSkill;
        private bool _initialized;
        private Icon _activeIcon;

        [Inject]
        private void Construct(IBufferedSubscriber<SelectedSkillChanged> skills,
            ISubscriber<ZoomModeChanged> zoom, InputController input, ISubscriber<UnlockTarget> unlocks, IBufferedSubscriber<SavingVisibilityChanged> saving,
            PlayerAbility abilities)
        {
            _input = input;
            input.Progress.Restored += RefreshAccess;
            _unlock = unlocks.Subscribe(target =>
            {
                if (target != UnlockTarget.Hearing && target != UnlockTarget.Smell) return;
                _reveal.Stop();
                _reveal = Tween.Custom(this, 0f, 1f, .26f, (view, amount) =>
                {
                    view.SetVisibility(view._visibility);
                    (target == UnlockTarget.Hearing ? view._hearing : view._smell).SetVisibility(view._visibility * amount);
                });
            });
            _hearing = new Icon(hearingIcon, hearingShadow, () => abilities.ToggleSkill(SkillType.Hearing));
            _smell = new Icon(smellIcon, smellShadow, () => abilities.ToggleSkill(SkillType.Smell));
            SetVisibility(input.IsZoomMode ? 0f : 1f);
            _hudVisibilitySubscription = new HudVisibilitySubscription(zoom, saving, input.IsZoomMode, SetHidden);
            _skillSubscription = skills.Subscribe(OnSelectedSkillChanged);
        }

        private void SetHidden(bool hidden, bool saveTransition)
        {
            _hudFade.Stop();
            _hudFade = Tween.Custom(this, _visibility, hidden ? 0f : 1f,
                saveTransition ? .075f : hidden ? .18f : .3f, (view, alpha) => view.SetVisibility(alpha),
                Ease.InOutSine, useUnscaledTime: true);
        }

        private void SetVisibility(float alpha)
        {
            _visibility = alpha;
            _hearing.SetVisibility(_input.Progress.IsOpen(UnlockTarget.Hearing) ? alpha : 0f);
            _smell.SetVisibility(_input.Progress.IsOpen(UnlockTarget.Smell) ? alpha : 0f);
        }

        private void OnSelectedSkillChanged(SelectedSkillChanged selected)
        {
            Icon icon = selected.Skill == SkillType.Hearing ? _hearing : _smell;
            Icon activeIcon = selected.IsActive ? icon : null;
            if (_activeIcon != activeIcon)
            {
                _activeIcon?.SetActive(false, _initialized);
                activeIcon?.SetActive(true, _initialized);
                _activeIcon = activeIcon;
            }

            if (_initialized && _selectedSkill == selected.Skill) return;

            _selectedSkill = selected.Skill;
            float target = selected.Skill == SkillType.Hearing ? 0f : 1f;
            if (!_initialized)
            {
                _initialized = true;
                ApplySelection(target);
                return;
            }

            _transition.Stop();
            _transition = Tween.Custom(this, _selection, target, .14f,
                (view, value) => view.ApplySelection(value), Ease.OutCubic, useUnscaledTime: true);
        }

        private void ApplySelection(float value)
        {
            _selection = value;
            _hearing.SetSelection(1f - value);
            _smell.SetSelection(value);
        }

        private void OnDestroy()
        {
            _transition.Stop();
            if (_input != null) _input.Progress.Restored -= RefreshAccess;
            _unlock?.Dispose();
            _reveal.Stop();
            _skillSubscription?.Dispose();
            _hudFade.Stop();
            _hearing?.StopPress();
            _smell?.StopPress();
            _hudVisibilitySubscription?.Dispose();
        }

        private class Icon
        {
            private static readonly Color InactiveTint = new Color(.80f, .80f, .80f, 1f);

            private readonly Image _image;
            private readonly Image _shadow;
            private readonly Color _tint;
            private readonly Vector3 _baseScale;
            private Tween _press;
            private Vector2 _appearance = new Vector2(0f, 1f);
            private float _selectionScale = 1f;

            public Icon(Transform root, Image shadow, UnityEngine.Events.UnityAction onClick)
            {
                _image = root.GetComponent<Image>();
                var button = root.gameObject.AddComponent<Button>();
                button.targetGraphic = _image;
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(onClick);
                _tint = _image.color;
                _baseScale = root.localScale;
                _shadow = shadow;
                ApplyAppearance(_appearance);
            }

            public void SetVisibility(float alpha)
            {
                _image.raycastTarget = alpha > 0f;
                _image.canvasRenderer.SetAlpha(alpha);
                _shadow.canvasRenderer.SetAlpha(alpha);
            }

            public void SetSelection(float amount)
            {
                _selectionScale = Mathf.Lerp(.94f, 1f, amount);
                ApplyScale();
            }

            public void SetActive(bool active, bool animate)
            {
                StopPress();
                var target = new Vector2(active ? 1f : 0f, 1f);
                if (!animate)
                {
                    ApplyAppearance(target);
                    return;
                }

                if (active)
                {
                    Vector2 start = _appearance;
                    _press = Tween.Custom(this, 0f, 1f, .16f, (icon, progress) =>
                    {
                        const float peakTime = .34f;
                        var peak = new Vector2(1f, 1.08f);
                        Vector2 value = progress < peakTime
                            ? Vector2.Lerp(start, peak, Mathf.SmoothStep(0f, 1f, progress / peakTime))
                            : Vector2.Lerp(peak, target, Mathf.SmoothStep(0f, 1f, (progress - peakTime) / (1f - peakTime)));
                        icon.ApplyAppearance(value);
                    }, Ease.Linear, useUnscaledTime: true);
                    return;
                }

                _press = Tween.Custom(this, _appearance, target, .12f,
                    (icon, value) => icon.ApplyAppearance(value), Ease.OutSine, useUnscaledTime: true);
            }

            public void StopPress()
            {
                _press.Stop();
            }

            private void ApplyAppearance(Vector2 appearance)
            {
                _appearance = appearance;
                _image.color = _tint * Color.Lerp(InactiveTint, Color.white, appearance.x);
                ApplyScale();
            }

            private void ApplyScale()
            {
                _image.rectTransform.localScale = _baseScale * (_selectionScale * _appearance.y);
            }
        }
    }
}
