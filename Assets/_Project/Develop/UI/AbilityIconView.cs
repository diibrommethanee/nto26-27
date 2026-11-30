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
        private Vector2 _weights;
        private bool _initialized;
        private Icon _activeIcon;

        [Inject]
        private void Construct(IBufferedSubscriber<SelectedSkillChanged> skills,
            ISubscriber<ZoomModeChanged> zoom, InputController input, ISubscriber<UnlockTarget> unlocks, IBufferedSubscriber<SavingVisibilityChanged> saving)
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
            _hearing = new Icon(hearingIcon, hearingShadow);
            _smell = new Icon(smellIcon, smellShadow);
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

        private const float SelectedWeight = .75f;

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

            Vector2 target = (selected.Skill == SkillType.Hearing ? Vector2.right : Vector2.up) * SelectedWeight;
            _transition.Stop();
            if (!_initialized)
            {
                Apply(target);
                _initialized = true;
                return;
            }

            _transition = Tween.Custom(this, _weights, target, 0.22f,
                (view, value) => view.Apply(value), Ease.InOutSine, useUnscaledTime: true);
        }

        private void Apply(Vector2 weights)
        {
            _weights = weights;
            _hearing.Apply(weights.x);
            _smell.Apply(weights.y);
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
            private static readonly Color InactiveTint = new Color(.94f, .91f, .88f, .90f);

            private readonly Image _image;
            private readonly Image _shadow;
            private readonly Color _tint;
            private readonly Vector3 _baseScale;
            private Tween _press;
            private float _selectionScale = 1f;
            private float _pressScale = 1f;

            public Icon(Transform root, Image shadow)
            {
                _image = root.GetComponent<Image>();
                _tint = _image.color;
                _baseScale = root.localScale;
                _shadow = shadow;
            }

            public void SetVisibility(float alpha)
            {
                _image.canvasRenderer.SetAlpha(alpha);
                _shadow.canvasRenderer.SetAlpha(alpha);
            }

            public void Apply(float weight)
            {
                float selection = Mathf.Clamp01(weight / SelectedWeight);
                _image.color = _tint * Color.Lerp(InactiveTint, Color.white, selection);
                _selectionScale = Mathf.SmoothStep(1f, 1.04f, weight);
                ApplyScale();
            }

            public void SetActive(bool active, bool animate)
            {
                StopPress();
                float target = active ? .965f : 1f;
                if (!animate)
                {
                    SetPressScale(target);
                    return;
                }

                _press = Tween.Custom(this, _pressScale, target, active ? .08f : .18f,
                    (icon, value) => icon.SetPressScale(value),
                    active ? Ease.OutSine : Ease.InOutSine, useUnscaledTime: true);
            }

            public void StopPress() => _press.Stop();

            private void SetPressScale(float value)
            {
                _pressScale = value;
                ApplyScale();
            }

            private void ApplyScale()
            {
                _image.rectTransform.localScale = _baseScale * (_selectionScale * _pressScale);
            }
        }
    }
}
