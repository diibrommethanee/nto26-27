using _Project.Develop.Data.Questing.Rewards;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Quests;
using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.Timeline.Lighting
{
    [RequireComponent(typeof(ParticleSystem))]
    public class TrainWeather : MonoBehaviour
    {
        private enum Sky { Clear, Overcast, Rain, Storm }

        [SerializeField] private DayLighting lighting;
        [SerializeField] private UnityEngine.Camera view;
        [SerializeField, Min(1f)] private float transitionSeconds = 5f;

        [SerializeField, Range(0f, 1f)] private float rainChance = .38f;
        [SerializeField, Range(0f, 1f)] private float stormChanceDuringRain = .18f;

        [Inject] private DayService _day;
        [Inject] private Progression _progress;
        [Inject] private InputController _input;

        private int _previousMinutes;
        private int _previousDay;
        private bool _clearing;
        private Sky _sky;
        private ParticleSystem _rain;
        private Vector2 _from;
        private Vector2 _target;
        private Vector2 _current;
        private float _blend;
        private float _remaining;
        private float _nextFlash;
        private float _flash;

        private void Awake()
        {
            _rain = GetComponent<ParticleSystem>();
            ChangeSky(Sky.Clear);
        }

        private void ChangeSky(Sky sky)
        {
            _sky = sky;
            _from = _current;
            _target = sky switch
            {
                Sky.Overcast => new Vector2(.48f, 0f),
                Sky.Rain => new Vector2(.72f, .52f),
                Sky.Storm => Vector2.one,
                _ => Vector2.zero
            };
            _blend = 0f;
            _remaining = sky switch
            {
                Sky.Clear => Random.Range(75f, 150f),
                Sky.Overcast => Random.Range(20f, 40f),
                Sky.Rain => Random.Range(18f, 32f),
                _ => Random.Range(9f, 15f)
            };
            _nextFlash = Random.Range(5f, 9f);
        }

        private void AdvanceWeather()
        {
            float rainScale = _day.Phase switch { DayPhase.Morning => .6f, DayPhase.Evening => 1.2f, _ => 1f };
            float stormScale = _day.Phase switch { DayPhase.Morning => .4f, DayPhase.Evening => .75f, _ => 1f };
            // A passing front can bring rain once. Its retreat always leads back to clear skies.
            switch (_sky)
            {
                case Sky.Clear:
                    _clearing = false;
                    ChangeSky(Sky.Overcast);
                    break;
                case Sky.Overcast:
                    ChangeSky(!_clearing && Random.value < rainChance * rainScale ? Sky.Rain : Sky.Clear);
                    break;
                case Sky.Rain:
                    if (!_clearing && Random.value < stormChanceDuringRain * stormScale)
                        ChangeSky(Sky.Storm);
                    else
                        ChangeSky(Sky.Overcast);
                    _clearing = true;
                    break;
                case Sky.Storm:
                    ChangeSky(Sky.Rain);
                    break;
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            int minutes = _day.RemainingMinutes;
            int spent = _day.DayNumber == _previousDay ? Mathf.Max(0, _previousMinutes - minutes) : 0;
            _previousDay = _day.DayNumber;
            _previousMinutes = minutes;

            if (!_progress.IsOpen(UnlockTarget.Kitchen) || _input.CutsceneActive || _day.Phase == DayPhase.Ending)
                dt = 0f;
            else
                _remaining -= dt + spent * 60f / _day.StartingMinutes;

            if (_remaining <= 0f)
                AdvanceWeather();
            _blend = Mathf.Min(1f, _blend + dt / transitionSeconds);
            _current = Vector2.Lerp(_from, _target, Mathf.SmoothStep(0f, 1f, _blend));
            _nextFlash -= dt;
            if (_sky == Sky.Storm && _nextFlash <= 0f)
            {
                _flash = .48f;
                _nextFlash = Random.Range(6f, 11f);
            }
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 1.5f);
            lighting.SetWeather(Color.Lerp(Color.white, new Color(.70f, .81f, 1f), _current.x),
                1f - .36f * _current.x + _flash);

            float height = view.orthographicSize;
            float width = height * view.aspect * 2f + 6f;
            Vector3 center = view.transform.position;
            transform.position = new Vector3(center.x + 1f, center.y + height + .5f, 0f);
            var shape = _rain.shape;
            shape.scale = new Vector3(width, .15f, .1f);
            var emission = _rain.emission;
            emission.rateOverTime = width * 5f * _current.y;
        }

        private void OnDisable()
        {
            lighting.SetWeather(Color.white, 1f);
        }
    }
}
