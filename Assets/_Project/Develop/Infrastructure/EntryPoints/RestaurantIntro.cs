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
    public class RestaurantIntro : MonoBehaviour, _Project.Develop.Data.ISavable
    {
        [SerializeField] private Transform entrance;
        [SerializeField] private PlayerController player;
        [SerializeField] private CameraController trainCamera;
        [SerializeField] private NpcInteract fih;
        private InputController _input;
        private TrainMovement _train;

        [_Project.Develop.Data.Save]
        private bool HasPlayedIntro { get; set; }
        private bool _isPlaying;
        
        [Inject]
        public void Construct(InputController input, TrainMovement train)
        {
            _input = input;
            _train = train;
        }

        private void Start()
        {
            if (!HasPlayedIntro)
                Play();
        }
        
        public void Play()
        {
            if (HasPlayedIntro || _isPlaying)
                return;

            PlayAsync(destroyCancellationToken).Forget();
        }

        public void Skip()
        {
            if (HasPlayedIntro || _isPlaying)
                return;

            player.PlaceBesideNpc(fih, entrance.position);
            HasPlayedIntro = true;
        }

        private async UniTask PlayAsync(CancellationToken cancellationToken)
        {
            _isPlaying = true;

            _input.SetCutsceneActive(true);
            _train.HoldAtStation();

            try
            {
                player.PlaceAtEntrance(entrance.position);
                trainCamera.BeginEntranceShot(entrance.position.x, fih.DialogueAnchor);

                await player.ApproachForCutsceneAsync(fih, cancellationToken);

                fih.Interact();
                HasPlayedIntro = true;
            }
            finally
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    _train.DepartStation();
                    trainCamera.EndEntranceShot();
                }
                _input.SetCutsceneActive(false);
                _isPlaying = false;
            }
        }
    }
}
