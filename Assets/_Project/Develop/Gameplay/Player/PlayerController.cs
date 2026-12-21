using _Project.Develop.Data.Player;
using _Project.Develop.Data.Questing.Quests;
using MessagePipe;
using _Project.Develop.Gameplay.Dialogue;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.NPC;
using _Project.Develop.Gameplay.Player.Abilities;
using _Project.Develop.Gameplay.Tea;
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
        
        private NavMeshAgent _agent;
        private NavMeshPath _path;
        private Collider2D _bodyCollider;
        private NpcInteract _pendingNpc;
        private UniTaskCompletionSource _cutsceneArrival;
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
                CancelApproach();
                if (!_agent.Warp(new Vector3(value[0], value[1], value[2])))
                    throw new System.InvalidOperationException("Cannot restore player position.");
            }
        }

        private PlayerDraftMovement _draft;

        public float FlightHeight => _stats.flightHeight;
        private bool DraftControlsMovement => _draft != null && _draft.ControlsMovement;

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
            IPublisher<QuestEventType> questActions)
        {
            _input = input;
            _dialogue = dialogue;
            _stats = stats;
            _buffService = buffService;
            _questActions = questActions;
        }

        private void Start()
        {
            _ability = GetComponent<PlayerAbility>();
            _draft = new PlayerDraftMovement(_agent, _stats, _buffService, _input.Progress,
                target => TrySetMoveTarget(target, showMarker: false, sampleRadius: 1.5f));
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

            CancelApproach();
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


        private void CancelApproach()
        {
            _pendingBed = null;
            _pendingNpc = null;
            _takingDialogueStep = false;
            var arrival = _cutsceneArrival;
            _cutsceneArrival = null;
            arrival?.TrySetCanceled();
        }

        private bool HasStopped => !_agent.pathPending &&
            (!_agent.hasPath || _agent.remainingDistance <= _agent.stoppingDistance);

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
            CancelApproach();
            if (!_agent.Warp(entrance)) throw new System.InvalidOperationException("Entrance must be on the NavMesh.");
        }

        public void ApproachNpc(NpcInteract npc)
        {
            if (DraftControlsMovement)
                return;

            if (_dialogue.IsRunning)
            {
                if (_dialogue.Interlocutor == npc.Data)
                    _dialogue.RequestContinue();
                return;
            }

            BeginNpcApproach(npc, null);
        }

        public async UniTask ApproachForCutsceneAsync(NpcInteract npc, System.Threading.CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (DraftControlsMovement || _dialogue.IsRunning)
                throw new System.InvalidOperationException($"Cannot approach {npc.name} during flight or dialogue.");

            var arrival = new UniTaskCompletionSource();
            BeginNpcApproach(npc, arrival);
            try
            {
                await arrival.Task.AttachExternalCancellation(token);
            }
            finally
            {
                // A replacement command may already own the agent's path.
                if (_cutsceneArrival == arrival)
                {
                    CancelApproach();
                    if (_agent.isOnNavMesh) _agent.ResetPath();
                }
            }
        }

        private void BeginNpcApproach(NpcInteract npc, UniTaskCompletionSource arrival)
        {
            CancelApproach();
            _groundWalkOrigin = null;
            _cutsceneArrival = arrival;
            var zone = npc.DialogueZone;
            _pendingNpc = npc;
            if (zone.Contains(_bodyCollider))
            {
                _takingDialogueStep = TryStepTowardsNpc(npc);
                if (!_takingDialogueStep) TryStartNpcDialogue(npc);
                return;
            }

            var target = zone.GetApproachPoint(transform.position, _stats.stoppingDistance);
            if (!TrySetMoveTarget(target, showMarker: arrival == null))
            {
                CancelApproach();
                if (arrival != null)
                    throw new System.InvalidOperationException($"No walkable path to {npc.name}.");
            }
        }

        internal void ApproachBed(BedDayEndInteract bed)
        {
            if (DraftControlsMovement || _dialogue.IsRunning || !bed.IsAvailable)
                return;

            if (bed.Contains(_bodyCollider))
            {
                CancelApproach();
                _groundWalkOrigin = null;
                _agent.ResetPath();
                bed.Interact();
                return;
            }

            var target = bed.GetApproachPoint(transform.position, _agent.stoppingDistance);
            if (!TrySetMoveTarget(target)) return;

            CancelApproach();
            _groundWalkOrigin = null;
            _bedDestination = _path.corners[^1];
            _pendingBed = bed;
        }

        private void FinishBedApproach()
        {
            if (!_pendingBed || !HasStopped)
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
            var arrival = _cutsceneArrival;
            _cutsceneArrival = null;
            if (_input.CutsceneActive && arrival == null) return;

            _agent.ResetPath();
            if (arrival != null) arrival.TrySetResult();
            else npc.Interact();
        }

        private void Update()
        {
            if (UpdateDraft())
            {
                _groundWalkOrigin = null;
                return;
            }

            if (_input.CutsceneActive && _cutsceneArrival == null)
            {
                _groundWalkOrigin = null;
                CancelApproach();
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
            if (_draft.ControlsMovement)
            {
                _draft.Tick(Time.deltaTime);
                IsFlying = _draft.IsRiding;
                return true;
            }

            if (_input.CutsceneActive || _dialogue.IsRunning || !_draft.TryEnter())
                return false;

            CancelApproach();
            IsFlying = true;
            FaceDirection(_draft.Direction);
            return true;
        }

        private void FinishApproachWhenStopped()
        {
            if (!_takingDialogueStep || !_pendingNpc || !HasStopped) return;

            var npc = _pendingNpc;
            _takingDialogueStep = false;
            if (!npc.DialogueZone.Contains(_bodyCollider))
            {
                CancelApproach();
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
            _draft?.Reset();
            IsFlying = false;
            CancelApproach();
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
    }
}
