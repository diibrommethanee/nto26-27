using System.Collections.Generic;
using System.Linq;
using _Project.Develop.Gameplay.Evidence;
using _Project.Develop.Gameplay.Audio;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Timeline;
using MessagePipe;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;
using UnityCamera = UnityEngine.Camera;

using _Project.Develop.Data.Questing.Rewards;

namespace _Project.Develop.Gameplay.Player.Abilities
{
    public class PlayerAbility : MonoBehaviour
    {
        private const SkillType InitialSkill = SkillType.Hearing;

        [SerializeField] private AudioClip switchSound;
        [SerializeField] private AudioClip enterSound;
        [SerializeField] private AudioClip exitSound;

        private InputController _input;
        private IAudioService _audio;
        private DayService _dayService;
        private UnityCamera _camera;

        private IPlayerAbility[] _abilities;
        private int _selectedIndex;
        private IPlayerAbility _active;
        private IBufferedPublisher<SelectedSkillChanged> _selectedSkillPublisher;
        private bool _subscribed;

        public SkillType SelectedSkill => _abilities == null ? InitialSkill : _abilities[_selectedIndex].Skill;
        public SkillType? ActiveSkill => _active?.Skill;

        [Inject]
        private void Construct(InputController input,
            IReadOnlyList<IPlayerAbility> abilities,
            IBufferedPublisher<SelectedSkillChanged> selectedSkillPublisher,
            DayService dayService, IAudioService audio)
        {
            _input = input;
            _audio = audio;
            _dayService = dayService;
            _abilities = abilities.ToArray();
            _selectedIndex = System.Array.FindIndex(_abilities, ability => ability.Skill == InitialSkill);
            if (_selectedIndex < 0)
                throw new System.InvalidOperationException("The initial hearing ability must be registered.");
            _selectedSkillPublisher = selectedSkillPublisher;
            if (isActiveAndEnabled) Subscribe();
        }

        private void Start()
        {
            _camera = UnityCamera.main;
            PublishSelectedSkill();
        }

        private void OnEnable()
        {
            if (_input != null) Subscribe();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _input.Actions.Player.SwitchSkill.performed += OnSwitchSkill;
            _input.Actions.Player.UseSkill.performed += OnUseSkill;
            _subscribed = true;
        }

        private void OnDisable()
        {
            if (!_subscribed) return;
            _input.Actions.Player.SwitchSkill.performed -= OnSwitchSkill;
            _input.Actions.Player.UseSkill.performed -= OnUseSkill;
            _subscribed = false;
            SetActiveSkill(null);
        }

        private bool Available(int index) => _input.Progress.IsOpen(_abilities[index].Skill == SkillType.Hearing ? UnlockTarget.Hearing : UnlockTarget.Smell);

        private void OnSwitchSkill(InputAction.CallbackContext _)
        {
            if (_active != null)
            {
                SetActiveSkill(null);
                return;
            }

            if (!Available((_selectedIndex + 1) % _abilities.Length)) return;
            _selectedIndex = (_selectedIndex + 1) % _abilities.Length;
            _audio.PlaySFX(switchSound);
            PublishSelectedSkill();
        }

        private void PublishSelectedSkill() =>
            _selectedSkillPublisher.Publish(new SelectedSkillChanged(SelectedSkill, ActiveSkill == SelectedSkill));

        private void OnUseSkill(InputAction.CallbackContext _)
        {
            UseSkillAsync().Forget();
        }

        private async UniTask UseSkillAsync()
        {
            await UniTask.Yield(PlayerLoopTiming.LastUpdate, destroyCancellationToken);
            if (!isActiveAndEnabled || !_input.Actions.Player.UseSkill.enabled)
                return;

            if (_input.IsPointerOverUI || IsPointerOverCollectableClue())
                return;

            if (ActiveSkill != SelectedSkill && !Available(_selectedIndex))
                OnSwitchSkill(default);
            ToggleSkill(_selectedIndex);
        }

        public void ToggleSkill(SkillType skill)
        {
            if (!isActiveAndEnabled || !_input.Actions.Player.UseSkill.enabled)
                return;

            int index = System.Array.FindIndex(_abilities, ability => ability.Skill == skill);
            if (index >= 0)
                ToggleSkill(index);
        }

        private void ToggleSkill(int index)
        {
            var ability = _abilities[index];
            if (_active == ability)
            {
                SetActiveSkill(null);
                return;
            }

            if (!Available(index) || !_dayService.TrySpendAbilityTime())
                return;

            _selectedIndex = index;
            SetActiveSkill(ability);
        }

        public void StopHearing()
        {
            if (ActiveSkill == SkillType.Hearing) SetActiveSkill(null);
        }

        private void SetActiveSkill(IPlayerAbility ability)
        {
            if (_active == ability) return;

            var previous = _active;
            _active = ability;
            _input.SetAbilityActive(ability != null);
            previous?.SetActive(false);
            ability?.SetActive(true);
            if (isActiveAndEnabled)
                _audio.PlaySFX(ability != null ? enterSound : exitSound);
            PublishSelectedSkill();
        }

        internal bool CanCollectClueAt(Collider2D collider)
        {
            var clue = collider.GetComponentInParent<IWorldClue>();
            return clue != null && clue.CanCollect(ActiveSkill);
        }

        private bool IsPointerOverCollectableClue()
        {
            var mouse = _input.PointerPosition;
            var ray = _camera.ScreenPointToRay(mouse);
            foreach (var hit in Physics2D.GetRayIntersectionAll(ray, Mathf.Infinity))
            {
                if (hit.collider != null && CanCollectClueAt(hit.collider))
                    return true;
            }

            return false;
        }
    }
}
