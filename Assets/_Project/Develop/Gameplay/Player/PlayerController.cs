using _Project.Develop.Data.Player;
using _Project.Develop.Data.Questing.Quests;
using MessagePipe;
using _Project.Develop.Gameplay.Dialogue;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Environment;
using _Project.Develop.Gameplay.NPC;
using _Project.Develop.Gameplay.Player.Abilities;
using _Project.Develop.Gameplay.Tea;
using _Project.Develop.Gameplay.Audio;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using VContainer;
using UnityCamera = UnityEngine.Camera;

namespace _Project.Develop.Gameplay.Player
{
    [RequireComponent(typeof(NavMeshAgent), typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour, _Project.Develop.Data.ISavable, IPlayerController
    {
        [SerializeField] private ParticleSystem moveTargetParticles;
        [SerializeField] private AudioClip emptyClickSound;
        
        [Header("Footsteps")]
        [SerializeField] private AudioSource footstepsSource;
        [SerializeField] private AudioClip[] footstepClips;
        [SerializeField, Min(0f)] private float minFootstepSpeed = 0.1f;

        private int _lastFootstepIndex = -1;
        
        private NavMeshAgent _agent;
        private NavMeshPath _path;
        private Collider2D _bodyCollider;
        private NpcInteract _pendingNpc;
        private BedDayEndInteract _pendingBed;
        private Vector3 _bedDestination;
        private bool _takingDialogueStep;
        
        private PlayerStats _stats;
        private InputController _input;
        private DialogueRunner _dialogue;
        private PlayerAbility _ability;
        private UnityCamera _camera;
        private Vector2 _moveStartPosition;
        private Vector2? _groundWalkOrigin;
        private IPublisher<QuestEventType> _questActions;
        private IAudioService _audioService;
        private const float WalkedDistance = .35f;
        private bool _moveStartedDuringChoice;
        private NextDayBuffService _buffService;
        
        [_Project.Develop.Data.Save]
        private float[] SavedPosition
        {
            get => new[] { transform.position.x, transform.position.y, transform.position.z };
            set
            {
                _groundWalkOrigin = null;
                _pendingBed = null;
                if (!_agent.Warp(new Vector3(value[0], value[1], value[2])))
                    throw new System.InvalidOperationException("Cannot restore player position.");
            }
        }

        private bool _ridingDraft;
        private const float DraftLaunchDuration = .30f;
        private const float DraftLandingDuration = .6f;
        private float _draftElapsed;
        private float _draftExitX;
        private float _draftDirection;
        private float _landingTime;
        private float _exitSpeed;
        private bool _walkingAutoBraking;
        private bool _insideDraft;

        public float FlightHeight => _stats.flightHeight;
        private bool DraftControlsMovement => _ridingDraft || _landingTime > 0f;

        public bool IsFlying { get; private set; }
        public Vector2 Velocity => _agent.velocity;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            
            _agent.updateRotation = false;
            _agent.updateUpAxis = false;
            
            _bodyCollider = GetComponent<Collider2D>();
            _path = new NavMeshPath();
        }

        [Inject]
        private void Construct(InputController input, DialogueRunner dialogue, PlayerStats stats, NextDayBuffService buffService,
            IPublisher<QuestEventType> questActions, IAudioService audioService)
        {
            _input = input;
            _dialogue = dialogue;
            _stats = stats;
            _buffService = buffService;
            _questActions = questActions;
            _audioService = audioService;
        }

        private void Start()
        {
            _ability = GetComponent<PlayerAbility>();
            _agent.speed = _buffService.MovementSpeed(_stats.speed);
            _agent.acceleration = _stats.acceleration;
            _agent.stoppingDistance = _stats.stoppingDistance;
            _camera = UnityCamera.main;

            _input.Actions.Player.MoveTo.started += OnMoveStarted;
            _input.Actions.Player.MoveTo.performed += OnMoveTo;
        }

        private void OnMoveStarted(InputAction.CallbackContext _)
        {
            _moveStartPosition = _input.PointerPosition;
            _moveStartedDuringChoice = _dialogue.IsChoosing;
        }

        private void OnMoveTo(InputAction.CallbackContext _)
        {
            if (_moveStartedDuringChoice)
                return;

            var mousePosition = _input.PointerPosition;
            if (Vector2.Distance(_moveStartPosition, mousePosition) >= _stats.startMovePixels)
                return;

            MoveToAsync(mousePosition).Forget();
        }
        
        private async UniTask MoveToAsync(Vector2 mousePosition)
        {
            await UniTask.Yield(PlayerLoopTiming.LastUpdate, destroyCancellationToken);

            if (DraftControlsMovement || _input.CutsceneActive || _input.IsPointerOverUI)
                return;
            
            if (!_camera.pixelRect.Contains(mousePosition))
                return;

            var ray = _camera.ScreenPointToRay(mousePosition);
            if (HitsInteractionTarget(ray)) return;

            var plane = new Plane(Vector3.forward, transform.position);

            if (!plane.Raycast(ray, out var distance))
                return;

            _audioService?.PlaySFX(emptyClickSound);

            _pendingNpc = null;
            _pendingBed = null;
            var target = ray.GetPoint(distance);
            if (TrySetMoveTarget(target) && !IsFlying)
                _groundWalkOrigin = transform.position;
        }

        private bool HitsInteractionTarget(Ray ray)
        {
            var hits = Physics2D.GetRayIntersectionAll(ray, Mathf.Infinity);
            foreach (var hit in hits)
            {
                if (hit.collider == null)
                    continue;

                if (hit.collider.GetComponentInParent<IInteractable>() != null)
                    return true;

                if (_ability.CanCollectClueAt(hit.collider))
                    return true;
            }

            return false;
        }

        private bool TrySetMoveTarget(Vector3 destination, bool showMarker = true, float sampleRadius = 0.6f)
        {
            if (!_input.Progress.Accessible(transform.position.x, destination.x)) return false;
            if (!NavMesh.SamplePosition(destination, out var hit, sampleRadius, _agent.areaMask) ||
                !_agent.CalculatePath(hit.position, _path) ||
                _path.status != NavMeshPathStatus.PathComplete || !_agent.SetPath(_path))
                return false;

            if (!showMarker)
                return true;

            moveTargetParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            moveTargetParticles.transform.position = hit.position;
            moveTargetParticles.Play();
            return true;
        }


        private System.Action _onCutsceneArrival;

        public void PlaceBesideNpc(NpcInteract npc, Vector3 from)
        {
            var point = npc.DialogueZone.GetApproachPoint(from, _stats.stoppingDistance);
            if (!NavMesh.SamplePosition(point, out var hit, 0.6f, _agent.areaMask))
                throw new System.InvalidOperationException($"No walkable approach to {npc.name}.");
            PlaceAtEntrance(hit.position);
        }

        public void PlaceAtEntrance(Vector3 entrance)
        {
            _groundWalkOrigin = null;
            _pendingBed = null;
            if (!_agent.Warp(entrance)) throw new System.InvalidOperationException("Entrance must be on the NavMesh.");
        }

        public void ApproachNpc(NpcInteract npc, System.Action onCutsceneArrival = null)
        {
            if (DraftControlsMovement)
                return;

            if (_dialogue.IsRunning)
            {
                if (_dialogue.Interlocutor == npc.Data)
                    _dialogue.RequestContinue();
                return;
            }

            _groundWalkOrigin = null;
            _pendingBed = null;
            _onCutsceneArrival = onCutsceneArrival;
            var zone = npc.DialogueZone;
            _pendingNpc = npc;
            _takingDialogueStep = false;
            if (zone.Contains(_bodyCollider))
            {
                _takingDialogueStep = TryStepTowardsNpc(npc);
                if (!_takingDialogueStep) TryStartNpcDialogue(npc);
                return;
            }

            var target = zone.GetApproachPoint(transform.position, _stats.stoppingDistance);
            if (!TrySetMoveTarget(target, showMarker: onCutsceneArrival == null))
            {
                _pendingNpc = null;
                _onCutsceneArrival = null;
                if (onCutsceneArrival != null)
                    throw new System.InvalidOperationException($"No walkable path to {npc.name}.");
            }
        }

        internal void ApproachBed(BedDayEndInteract bed)
        {
            if (DraftControlsMovement || _dialogue.IsRunning || !bed.IsAvailable)
                return;

            if (!bed.Contains(_bodyCollider))
            {
                var target = bed.GetApproachPoint(transform.position, _agent.stoppingDistance);
                if (!TrySetMoveTarget(target))
                    return;

                _bedDestination = _path.corners[^1];
                _pendingBed = bed;
            }
            else
            {
                _pendingBed = null;
                _agent.ResetPath();
            }

            _pendingNpc = null;
            _groundWalkOrigin = null;
            if (!_pendingBed)
                bed.Interact();
        }

        private void FinishBedApproach()
        {
            if (!_pendingBed || _agent.pathPending)
                return;

            if (_agent.hasPath && _agent.remainingDistance > _agent.stoppingDistance)
                return;

            var bed = _pendingBed;
            _pendingBed = null;
            if (!bed.IsAvailable || _dialogue.IsRunning ||
                Vector3.Distance(_agent.nextPosition, _bedDestination) > _agent.stoppingDistance + .05f)
                return;

            _agent.ResetPath();
            bed.Interact();
        }

        private bool TryStepTowardsNpc(NpcInteract npc)
        {
            var towardsNpc = npc.transform.position.x - transform.position.x;
            if (Mathf.Abs(towardsNpc) <= 0.01f || towardsNpc * transform.localScale.x <= 0f)
                return false;

            var step = Mathf.Max(0.35f, _agent.stoppingDistance * 2f);
            var destination = transform.position + Vector3.right * Mathf.Sign(towardsNpc) * step;
            if (TrySetMoveTarget(destination, showMarker: false)) return true;

            FaceDirection(towardsNpc);
            return false;
        }

        internal void TryStartNpcDialogue(NpcInteract npc)
        {
            if (_pendingNpc != npc || _takingDialogueStep)
                return;

            _pendingNpc = null;
            var onArrival = _onCutsceneArrival;
            _onCutsceneArrival = null;
            if (_input.CutsceneActive && onArrival == null) return;

            _agent.ResetPath();
            if (onArrival != null) onArrival();
            else npc.Interact();
        }

        private void Update()
        {
            if (UpdateDraft())
            {
                _groundWalkOrigin = null;
                return;
            }

            if (_input.CutsceneActive && _onCutsceneArrival == null)
            {
                _groundWalkOrigin = null;
                _pendingNpc = null;
                _pendingBed = null;
                if (_agent.hasPath)
                    _agent.ResetPath();
                return;
            }

            var keyboard = Keyboard.current;
            if (!_input.CutsceneActive && keyboard != null && keyboard.lKey.wasPressedThisFrame)
                IsFlying = !IsFlying;

            if (!Mathf.Approximately(Velocity.x, 0f))
                FaceDirection(Velocity.x);

            ReportGroundWalk();
            FinishApproachWhenStopped();
            FinishBedApproach();
        }

        public void PlayFootstep()
        {
            if (footstepsSource == null || footstepClips == null || footstepClips.Length == 0)
                return;

            if (IsFlying || DraftControlsMovement || Velocity.magnitude < minFootstepSpeed)
                return;
            int index = Random.Range(0, footstepClips.Length);

            if (footstepClips.Length > 1 && index == _lastFootstepIndex)
                index = (index + Random.Range(1, footstepClips.Length)) % footstepClips.Length;

            _lastFootstepIndex = index;

            var clip = footstepClips[index];

            if (clip != null)
                footstepsSource.PlayOneShot(clip);
        }
        
        private void ReportGroundWalk()
        {
            if (_groundWalkOrigin is not Vector2 origin) return;

            if (!IsFlying && ((Vector2)transform.position - origin).sqrMagnitude >= WalkedDistance * WalkedDistance)
            {
                _groundWalkOrigin = null;
                _questActions.Publish(QuestEventType.Walked);
            }
            else if (IsFlying || (!_agent.pathPending && !_agent.hasPath))
            {
                _groundWalkOrigin = null;
            }
        }

        private bool UpdateDraft()
        {
            if (_ridingDraft)
            {
                _draftElapsed += Time.deltaTime;
                _agent.speed = _stats.flightSpeed * Mathf.Lerp(.15f, 1f, _draftElapsed / DraftLaunchDuration);
                bool crossedExit = (transform.position.x - _draftExitX) * _draftDirection >= 0f;
                bool reachedEnd = !_agent.pathPending &&
                    (!_agent.hasPath || _agent.remainingDistance <= _agent.stoppingDistance);
                bool hasDraft = DraftWindow.TryGetSpan(transform.position, out float left, out float right);
                if (hasDraft && !crossedExit)
                {
                    float exit = _draftDirection < 0f ? left : right;
                    if (exit != _draftExitX)
                    {
                        _draftExitX = exit;
                        hasDraft = TrySetDraftTarget(exit, _draftDirection);
                        reachedEnd = !hasDraft;
                    }
                }
                if (crossedExit || !hasDraft || reachedEnd)
                {
                    _exitSpeed = (hasDraft || crossedExit) ? Mathf.Max(0f, Velocity.x * _draftDirection) : 0f;
                    _agent.ResetPath();
                    _agent.autoBraking = _walkingAutoBraking;
                    _agent.velocity = Vector3.right * (_draftDirection * _exitSpeed);

                    _ridingDraft = false;
                    IsFlying = false;
                    _landingTime = DraftLandingDuration;
                    _draftElapsed = 0f;
                }
                return true;
            }

            if (_landingTime > 0f)
            {
                _landingTime -= Time.deltaTime;
                float speed = _draftDirection * _exitSpeed * Mathf.Clamp01(_landingTime / DraftLandingDuration);
                bool accessible = _input.Progress.Accessible(transform.position.x, transform.position.x + speed * Time.deltaTime);
                if (!accessible)
                    _exitSpeed = 0f;
                _agent.velocity = Vector3.right * (accessible ? speed : 0f);

                if (_landingTime <= 0f)
                {
                    _agent.ResetPath();
                    _agent.speed = _buffService.MovementSpeed(_stats.speed);
                }
                return true;
            }

            if (_input.CutsceneActive || _dialogue.IsRunning || !_agent.isOnNavMesh)
                return false;

            if (DraftWindow.TryGetSpan(transform.position, out float start, out float end))
            {
                if (_insideDraft)
                    return false;

                var direction = Velocity.x;
                if (Mathf.Approximately(direction, 0f))
                    direction = -transform.localScale.x;

                var destination = transform.position;
                destination.x = direction < 0f ? start : end;
                // Opening both windows while standing at an exit should carry the player inward.
                if (Mathf.Abs(destination.x - transform.position.x) <= _agent.stoppingDistance)
                {
                    direction = -direction;
                    destination.x = direction < 0f ? start : end;
                }
                _draftDirection = Mathf.Sign(direction);
                _draftExitX = destination.x;
                if (!TrySetDraftTarget(destination.x, _draftDirection))
                    return false;

                _insideDraft = true;
                _ridingDraft = true;
                _walkingAutoBraking = _agent.autoBraking;
                _agent.autoBraking = false;
                _pendingNpc = null;
                _pendingBed = null;
                _draftElapsed = 0f;
                _agent.speed = _stats.flightSpeed * .15f;
                IsFlying = true;
                FaceDirection(direction);
                return true;
            }

            _insideDraft = false;
            return false;
        }

        private bool TrySetDraftTarget(float exit, float direction)
        {
            var destination = transform.position;
            destination.x = exit + direction * Mathf.Min(_stats.flightSpeed * .2f, 1.5f);
            return TrySetMoveTarget(destination, showMarker: false, sampleRadius: 1.5f);
        }

        private void FinishApproachWhenStopped()
        {
            if (!_takingDialogueStep || !_pendingNpc || _agent.pathPending) return;
            if (_agent.hasPath && _agent.remainingDistance > _agent.stoppingDistance) return;

            var npc = _pendingNpc;
            _takingDialogueStep = false;
            if (!npc.DialogueZone.Contains(_bodyCollider))
            {
                _pendingNpc = null;
                return;
            }

            var towardsNpc = npc.transform.position.x - transform.position.x;
            if (Mathf.Abs(towardsNpc) > 0.01f)
                FaceDirection(towardsNpc);
            TryStartNpcDialogue(npc);
        }

        private void FaceDirection(float horizontalDirection)
        {
            var scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * -Mathf.Sign(horizontalDirection);
            transform.localScale = scale;
        }

        private void OnDisable()
        {
            _groundWalkOrigin = null;
            if (_ridingDraft)
                _agent.autoBraking = _walkingAutoBraking;
            if (DraftControlsMovement)
                _agent.speed = _buffService.MovementSpeed(_stats.speed);

            _ridingDraft = false;
            _landingTime = 0f;
            _insideDraft = false;
            IsFlying = false;
            _pendingNpc = null;
            _pendingBed = null;
            if (_agent.isOnNavMesh)
                _agent.ResetPath();
        }

        private void OnDestroy()
        {
            _input.Actions.Player.MoveTo.started -= OnMoveStarted;
            _input.Actions.Player.MoveTo.performed -= OnMoveTo;
        }
    }
    
    public interface IPlayerController
    {
        bool IsFlying { get; }
        float FlightHeight { get; }
        Vector2 Velocity { get; }
        void PlayFootstep();
    }
}
