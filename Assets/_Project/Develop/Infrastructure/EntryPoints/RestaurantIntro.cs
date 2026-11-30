using System.Threading;
using Cysharp.Threading.Tasks;
using _Project.Develop.Gameplay.Camera;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.NPC;
using _Project.Develop.Gameplay.Player;
using _Project.Develop.Gameplay.Train;
using UnityEngine;
using VContainer;

namespace _Project.Develop.Infrastructure.EntryPoints
{
    public class RestaurantIntro : MonoBehaviour
    {
        [SerializeField] private Transform entrance;
        [SerializeField] private PlayerController player;
        [SerializeField] private CameraController trainCamera;
        [SerializeField] private NpcInteract fih;
        private InputController _input;
        private TrainMovement _train;

        [Inject]
        public void Construct(InputController input, TrainMovement train)
        {
            _input = input;
            _train = train;
        }

        public void Skip() => player.PlaceBesideNpc(fih, entrance.position);

        public void Play() => PlayAsync(destroyCancellationToken).Forget();

        private async UniTask PlayAsync(CancellationToken cancellationToken)
        {
            _input.SetCutsceneActive(true);
            _train.HoldAtStation();
            player.PlaceAtEntrance(entrance.position);
            trainCamera.BeginEntranceShot(entrance.position.x, fih.DialogueAnchor);
            var arrival = new UniTaskCompletionSource();
            player.ApproachNpc(fih, () => arrival.TrySetResult());
            await arrival.Task.AttachExternalCancellation(cancellationToken);
            _train.DepartStation();
            trainCamera.EndEntranceShot();
            fih.Interact();
            _input.SetCutsceneActive(false);
        }
    }
}
