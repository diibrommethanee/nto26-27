using _Project.Develop.Data;
using _Project.Develop.Data.Questing.Rewards;
using _Project.Develop.Gameplay.Dialogue;
using _Project.Develop.Gameplay.Quests;
using _Project.Develop.Gameplay.NPC;
using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.Npc
{
    [RequireComponent(typeof(NpcMovement))]
    public class FihBehaviour : MonoBehaviour, ISavable, IAfterRestore
    {
        [SerializeField] private Transform player;
        [SerializeField] private Vector2 kitchenDoor;
        [SerializeField] private Vector2 restaurantWindow;
        [Save] private FihReaction Reaction { get; set; }
        [Save] private bool Observing { get; set; }
        [Save] private float Suspicion { get; set; }
        private float _linger;
        private float _attentionCooldown;
        [Save] private float Trust { get; set; }
        [Save] private bool KitchenVisited { get; set; }
        [Save] private bool OfferedLead { get; set; }
        private float _previousPlayerX;
        private float _responseTime;
        private float _retreatPlayerX;
        private float _retreatDirection;

        [SerializeField, Min(2f)] private float maxPlayerDistance = 5f;
        private NpcMovement _movement;
        private NpcInteract _npc;
        private bool _followingPlayer;
        private float _followTargetX;
        private QuestRewards _rewards;
        private Progression _progress;
        private DialogueRunner _dialogue;
        private Vector3 _home;
        private int _step;
        private float _wait;
        private bool _travelling;

        [Inject]
        public void Construct(QuestRewards rewards, Progression progress, DialogueRunner dialogue)
        {
            _movement = GetComponent<NpcMovement>();
            _npc = GetComponent<NpcInteract>();
            _home = _movement.Feet;
            _progress = progress;
            _dialogue = dialogue;
            _rewards = rewards;
            _rewards.FihTriggered += React;
        }

        private void OnDestroy() => _rewards.FihTriggered -= React;

        public void AfterRestore()
        {
            ResetRoute(Reaction);
            _linger = 0f;
            _attentionCooldown = 6f;
        }

        private void React(FihReaction reaction)
        {
            Observing = true;
            Suspicion = reaction == FihReaction.ApproachPlayer ? 0f :
                Mathf.Clamp01(Suspicion + (reaction == FihReaction.Pace ? 0.65f : 0.2f));
            ResetRoute(reaction);
        }

        private void ResetRoute(FihReaction reaction)
        {
            Reaction = reaction;
            _movement.Stop();
            _step = 0;
            _wait = 0.6f;
            _travelling = false;
            _responseTime = 0f;
            _previousPlayerX = player.position.x;
        }

        private void Update()
        {
            if (_dialogue.IncludesSpeaker(_npc.Data) || (Observing && !_dialogue.IsRunning))
            {
                float offset = player.position.x - _movement.Feet.x;
                if (Mathf.Abs(offset) > maxPlayerDistance ||
                    (_followingPlayer && _movement.IsMoving && Mathf.Abs(offset) > maxPlayerDistance - 1f))
                {
                    var followDestination = _movement.Feet;
                    followDestination.x = player.position.x - Mathf.Sign(offset) * (maxPlayerDistance - 1f);
                    if (_followingPlayer && _movement.IsMoving && Mathf.Abs(followDestination.x - _followTargetX) < 1f)
                        return;
                    if (_progress.Accessible(_movement.Feet.x, followDestination.x) && _movement.MoveTo(followDestination))
                    {
                        _followingPlayer = true;
                        _followTargetX = followDestination.x;
                        _travelling = false;
                        return;
                    }
                }
                else if (_followingPlayer)
                {
                    if (_movement.IsMoving) _movement.Stop();
                    _followingPlayer = false;
                }
            }
            if (!Observing) return;
            if (_dialogue.IsRunning)
            {
                if (_movement.IsMoving) _movement.Stop();
                _travelling = false;
                _attentionCooldown = 4f;
                _responseTime = 0f;
                _previousPlayerX = player.position.x;
                return;
            }
            if (Reaction == FihReaction.None)
            {
                ObservePlayer();
                return;
            }
            if (_movement.IsMoving) return;
            if (_travelling)
            {
                if (Reaction == FihReaction.InspectKitchen && _step == 0 &&
                    Mathf.Abs(_movement.Feet.x - kitchenDoor.x) < 0.6f)
                    KitchenVisited = true;
                _travelling = false;
                _step++;
                _wait = Reaction == FihReaction.Pace ? 1.2f : 3f;
            }
            _wait -= Time.deltaTime;
            if (_wait > 0f) return;
            int stops = Reaction == FihReaction.Pace ? 4 : 2;
            if (_step >= stops)
            {
                Reaction = FihReaction.None;
                _attentionCooldown = 6f;
                _previousPlayerX = player.position.x;
                return;
            }

            var destination = _home;
            if (Reaction == FihReaction.Pace && _step % 2 == 0)
                destination = restaurantWindow;
            else if (_step == 0 && Reaction == FihReaction.InspectKitchen)
                destination = kitchenDoor;
            else if (_step == 0 && Reaction == FihReaction.ApproachPlayer)
                destination.x = player.position.x + (player.position.x < _movement.Feet.x ? 1.5f : -1.5f);

            if (!_progress.Accessible(_movement.Feet.x, destination.x))
                destination = restaurantWindow;
            destination = KeepNearPlayer(destination);
            _travelling = Mathf.Abs(destination.x - _movement.Feet.x) > 0.45f &&
                _progress.Accessible(_movement.Feet.x, destination.x) && _movement.MoveTo(destination);
            if (!_travelling) { _step++; _wait = 1f; }
        }

        private void ObservePlayer()
        {
            float delta = Time.deltaTime;
            float offset = player.position.x - _movement.Feet.x;
            float distance = Mathf.Abs(offset);
            float near = Mathf.Clamp01(1f - distance / 7f);
            float playerTravel = player.position.x - _previousPlayerX;
            _previousPlayerX = player.position.x;
            float approach = delta > 0f ? Mathf.Clamp(-Mathf.Sign(offset) * playerTravel / (4f * delta), -1f, 1f) * near : 0f;
            if (_responseTime > 0f)
            {
                _responseTime -= delta;
                if (_responseTime <= 0f)
                {
                    float followed = (player.position.x - _retreatPlayerX) * _retreatDirection;
                    Trust = RememberRetreat(Trust, followed, distance);
                }
            }
            _linger = Mathf.MoveTowards(_linger, near > 0.5f ? 1f : 0f, delta / 5f);
            _attentionCooldown -= delta;
            if (_movement.IsMoving || _attentionCooldown > 0f || _responseTime > 0f) return;

            var action = ChooseAction(near, approach, _linger, Suspicion, Trust);
            var destination = _home;
            float direction = offset >= 0f ? 1f : -1f;
            // Once the player earns his trust, he can show where he went to investigate.
            if (KitchenVisited && !OfferedLead && Trust >= 0.5f && distance < 5f &&
                _progress.Accessible(_movement.Feet.x, kitchenDoor.x))
            {
                OfferedLead = true;
                ResetRoute(FihReaction.InspectKitchen);
                return;
            }
            switch (action)
            {
                case SocialAction.GiveSpace:
                    destination = _movement.Feet - Vector3.right * direction * 2f;
                    break;
                case SocialAction.Meet:
                    destination = _movement.Feet + Vector3.right * direction * Mathf.Min(2f, Mathf.Max(0f, distance - 1.6f));
                    break;
                case SocialAction.CheckWindow:
                    destination = restaurantWindow;
                    break;
            }
            destination = KeepNearPlayer(destination);
            if (Mathf.Abs(destination.x - _movement.Feet.x) > 0.45f &&
                _progress.Accessible(_movement.Feet.x, destination.x) && _movement.MoveTo(destination) &&
                action == SocialAction.GiveSpace)
            {
                _retreatPlayerX = player.position.x;
                _retreatDirection = -direction;
                _responseTime = 4f;
            }
            _attentionCooldown = 5f + 3f * _linger;
        }

        private Vector3 KeepNearPlayer(Vector3 destination)
        {
            float routeRadius = maxPlayerDistance - 1f;
            float constrainedX = Mathf.Clamp(destination.x, player.position.x - routeRadius,
                player.position.x + routeRadius);
            return constrainedX == destination.x
                ? destination
                : new Vector3(constrainedX, _movement.Feet.y, destination.z);
        }

        private enum SocialAction { ReturnHome, GiveSpace, Meet, CheckWindow }

        private static float RememberRetreat(float trust, float followed, float distance)
        {
            if (followed > 1f && distance < 3.5f) return Mathf.Max(-1f, trust - 0.45f);
            if (followed < 0.35f && distance > 2.5f) return Mathf.Min(1f, trust + 0.3f);
            return trust;
        }

        // Small feed-forward policy with authored weights. Inputs are normalized.
        private static SocialAction ChooseAction(float near, float approach, float linger, float suspicion, float trust)
        {
            float pressure = Mathf.Max(0f, near + 0.65f * linger + 0.45f * suspicion - 0.65f - 0.5f * trust);
            float greeting = Mathf.Max(0f, 0.8f * near + 0.9f * approach - linger - 0.4f * suspicion + 0.5f * trust);
            float opportunity = Mathf.Max(0f, 0.9f * suspicion - near - 0.4f * approach);
            if (pressure > 0.38f && pressure >= greeting && pressure >= opportunity) return SocialAction.GiveSpace;
            if (greeting > 0.38f && greeting >= opportunity) return SocialAction.Meet;
            if (opportunity > 0.38f) return SocialAction.CheckWindow;
            return SocialAction.ReturnHome;
        }
    }
}
