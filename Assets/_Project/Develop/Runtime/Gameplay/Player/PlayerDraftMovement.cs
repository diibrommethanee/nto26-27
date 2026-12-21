using System;
using _Project.Develop.Data.Player;
using _Project.Develop.Gameplay.Environment;
using _Project.Develop.Gameplay.Quests;
using _Project.Develop.Gameplay.Tea;
using UnityEngine;
using UnityEngine.AI;

namespace _Project.Develop.Gameplay.Player
{
    internal class PlayerDraftMovement
    {
        private const float LaunchDuration = .3f;
        private const float LandingDuration = .6f;
        private const float LaunchSpeedFraction = .15f;

        private readonly NavMeshAgent _agent;
        private readonly PlayerStats _stats;
        private readonly NextDayBuffService _buffs;
        private readonly Progression _progress;
        private readonly Func<Vector3, bool> _setTarget;

        private bool _inside;
        private bool _walkingAutoBraking;
        private float _elapsed;
        private float _exitX;
        private float _exitSpeed;
        private float _landingTime;

        public bool IsRiding { get; private set; }
        public bool ControlsMovement => IsRiding || _landingTime > 0f;
        public float Direction { get; private set; }

        public PlayerDraftMovement(NavMeshAgent agent, PlayerStats stats, NextDayBuffService buffs,
            Progression progress, Func<Vector3, bool> setTarget)
        {
            _agent = agent;
            _stats = stats;
            _buffs = buffs;
            _progress = progress;
            _setTarget = setTarget;
        }

        public bool TryEnter()
        {
            if (!_agent.isOnNavMesh) return false;
            var position = _agent.transform.position;
            if (!DraftWindow.TryGetSpan(position, out float left, out float right))
            {
                _inside = false;
                return false;
            }

            // A new ride requires leaving the previous span first.
            if (_inside) return false;

            float velocity = _agent.velocity.x;
            Direction = Mathf.Sign(Mathf.Approximately(velocity, 0f) ? -_agent.transform.localScale.x : velocity);
            float exit = Direction < 0f ? left : right;
            if (Mathf.Abs(exit - position.x) <= _agent.stoppingDistance)
            {
                Direction = -Direction;
                exit = Direction < 0f ? left : right;
            }
            if (!TrySetExit(exit)) return false;

            _inside = true;
            IsRiding = true;
            _walkingAutoBraking = _agent.autoBraking;
            _agent.autoBraking = false;
            _elapsed = 0f;
            _agent.speed = _stats.flightSpeed * LaunchSpeedFraction;
            return true;
        }

        private bool TrySetExit(float exit)
        {
            var target = _agent.transform.position;
            target.x = exit + Direction * Mathf.Min(_stats.flightSpeed * .2f, 1.5f);
            if (!_setTarget(target)) return false;
            _exitX = exit;
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!IsRiding)
            {
                UpdateLanding(deltaTime);
                return;
            }

            _elapsed += deltaTime;
            _agent.speed = _stats.flightSpeed * Mathf.Lerp(LaunchSpeedFraction, 1f, _elapsed / LaunchDuration);
            var position = _agent.transform.position;
            if ((position.x - _exitX) * Direction >= 0f)
            {
                BeginLanding(true);
                return;
            }

            if (!DraftWindow.TryGetSpan(position, out float left, out float right))
            {
                BeginLanding(false);
                return;
            }

            float exit = Direction < 0f ? left : right;
            if (exit != _exitX)
            {
                if (!TrySetExit(exit)) BeginLanding(false);
                return;
            }

            if (!_agent.pathPending && (!_agent.hasPath || _agent.remainingDistance <= _agent.stoppingDistance))
                BeginLanding(true);
        }

        private void BeginLanding(bool keepMomentum)
        {
            _exitSpeed = keepMomentum ? Mathf.Max(0f, _agent.velocity.x * Direction) : 0f;
            _agent.ResetPath();
            _agent.autoBraking = _walkingAutoBraking;
            _agent.velocity = Vector3.right * (Direction * _exitSpeed);
            IsRiding = false;
            _landingTime = LandingDuration;
        }

        private void UpdateLanding(float deltaTime)
        {
            _landingTime -= deltaTime;
            float speed = Direction * _exitSpeed * Mathf.Clamp01(_landingTime / LandingDuration);
            float x = _agent.transform.position.x;
            if (!_progress.Accessible(x, x + speed * deltaTime))
            {
                _exitSpeed = 0f;
                speed = 0f;
            }
            _agent.velocity = Vector3.right * speed;
            if (_landingTime > 0f) return;
            _agent.ResetPath();
            _agent.speed = _buffs.MovementSpeed(_stats.speed);
        }

        public void Reset()
        {
            if (IsRiding) _agent.autoBraking = _walkingAutoBraking;
            if (ControlsMovement) _agent.speed = _buffs.MovementSpeed(_stats.speed);
            IsRiding = false;
            _landingTime = 0f;
            _inside = false;
        }
    }
}
