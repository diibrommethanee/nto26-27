using System;
using System.Collections.Generic;
using _Project.Develop.Data.Npc;
using _Project.Develop.Data.Questing.Quests;
using _Project.Develop.Data.Questing.Rewards;
using _Project.Develop.Data.Tea;
using _Project.Develop.Gameplay.Dialogue;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Tea;
using _Project.Develop.UI.Tea;
using MessagePipe;
using PrimeTween;
using UnityEngine;

namespace _Project.Develop.UI.Timeline
{
    internal class NpcTeaSession : IDisposable
    {
        private readonly NpcTeaBrewingView _view;
        private readonly GameObject _stage;
        private readonly CanvasGroup _group;
        private readonly Canvas _hud;
        private readonly InputController _input;
        private readonly DialogueRunner _dialogue;
        private readonly NpcTeaService _tea;
        private readonly IPublisher<QuestEventType> _quests;
        private Tween _fade;
        private bool _hudWasEnabled;

        public bool Active { get; private set; }

        public NpcTeaSession(NpcTeaBrewingView view, GameObject stage, CanvasGroup group, Canvas hud,
            InputController input, DialogueRunner dialogue, NpcTeaService tea, IPublisher<QuestEventType> quests)
        {
            _view = view;
            _stage = stage;
            _group = group;
            _hud = hud;
            _input = input;
            _dialogue = dialogue;
            _tea = tea;
            _quests = quests;
            _view.NpcCompleted += Complete;
        }

        public bool CanServe(NpcData npc) =>
            !Active && _input.Progress.IsOpen(UnlockTarget.Tea) && _tea.CanServe(npc);

        public void Begin(NpcData npc)
        {
            Active = true;
            _hudWasEnabled = _hud.enabled;
            if (_dialogue.IsRunning) _dialogue.Stop();
            _input.SetCutsceneActive(true);
            _hud.enabled = false;
            _stage.SetActive(true);
            _group.gameObject.SetActive(true);
            _view.BeginForNpc(npc);
            _group.alpha = 0f;
            _group.interactable = false;
            _fade = Tween.Alpha(_group, 1f, .65f, Ease.InOutSine, useUnscaledTime: true)
                .OnComplete(() => _group.interactable = true);
        }

        private void Complete(NpcData npc, IReadOnlyList<TeaIngredientType> ingredients)
        {
            if (!Active || !_group.interactable) return;
            _group.interactable = false;
            bool served = _tea.TryServe(npc, ingredients);
            _fade = Tween.Alpha(_group, 0f, .45f, Ease.InOutSine, useUnscaledTime: true)
                .OnComplete(() =>
                {
                    Hide();
                    if (served) _quests.Publish(QuestEventType.TeaServed);
                });
        }

        public void Hide()
        {
            _fade.Stop();
            _view.HideImmediate();
            _group.gameObject.SetActive(false);
            _stage.SetActive(false);
            if (!Active) return;
            Active = false;
            _hud.enabled = _hudWasEnabled;
            _input.SetCutsceneActive(false);
        }

        public void Dispose()
        {
            _fade.Stop();
            _view.NpcCompleted -= Complete;
        }
    }
}
