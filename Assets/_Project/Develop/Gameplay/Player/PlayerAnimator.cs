using UnityEngine;

namespace _Project.Develop.Gameplay.Player
{
    [RequireComponent(typeof(Animator))]
    public class PlayerAnimator : MonoBehaviour
    {
        private const float LiftStartNormalizedTime = .12f;
        private static readonly int Takeoff = Animator.StringToHash("Takeoff");
        private static readonly int Flight = Animator.StringToHash("Flight");
        private static readonly int Landing = Animator.StringToHash("Landing");
        private static readonly int Flying = Animator.StringToHash("Flying");
        private static readonly int Walk = Animator.StringToHash("Walk");
        
        [SerializeField] private ParticleSystem footstepSparks;

        private float _groundY;
        private float _lift;
        private Animator _anim;
        private IPlayerController _player;

        private void Awake()
        {
            _groundY = transform.localPosition.y;
            _anim = GetComponent<Animator>();
            _player = GetComponentInParent<IPlayerController>();
        }

        private void Update()
        {
            var flying = _player.IsFlying;
            _anim.SetBool(Flying, flying);
            var walking = !flying && _lift == 0f && _player.Velocity.sqrMagnitude > 0.0001f;
            _anim.SetBool(Walk, walking);

            if (walking && _lift == 0f && !footstepSparks.isPlaying)
                footstepSparks.Play();
            else if ((!walking || _lift > 0f) && footstepSparks.isPlaying)
                footstepSparks.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void LateUpdate()
        {
            var state = _anim.GetCurrentAnimatorStateInfo(0);
            if (_anim.IsInTransition(0))
            {
                var next = _anim.GetNextAnimatorStateInfo(0);
                if (next.shortNameHash == Takeoff || next.shortNameHash == Landing)
                    state = next;
            }

            if (state.shortNameHash == Takeoff)
                _lift = Mathf.InverseLerp(LiftStartNormalizedTime, 1f, state.normalizedTime);
            else if (state.shortNameHash == Flight)
                _lift = 1f;
            else if (state.shortNameHash == Landing)
                _lift = 1f - Mathf.Clamp01(state.normalizedTime);
            else
                _lift = 0f;

            var position = transform.localPosition;
            position.y = _groundY + Mathf.SmoothStep(0f, _player.FlightHeight, _lift);
            transform.localPosition = position;
        }

        public void OnFootstepAnimationEvent()
        {
            _player?.PlayFootstep();
        }
    }
}
