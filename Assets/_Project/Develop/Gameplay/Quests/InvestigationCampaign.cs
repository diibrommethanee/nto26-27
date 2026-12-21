using System.Linq;
using System;
using Cysharp.Threading.Tasks;
using _Project.Develop.Data;
using _Project.Develop.Data.Evidence;
using _Project.Develop.Data.Npc;
using _Project.Develop.Data.Questing.Quests;
using _Project.Develop.Gameplay.Dialogue;
using _Project.Develop.Gameplay.Evidence;
using _Project.Develop.Gameplay.Npc;
using _Project.Develop.Gameplay.Timeline;
using MessagePipe;
using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.Quests
{
    public class InvestigationCampaign : MonoBehaviour
    {
        public Quest[] cases;
        public Hypothesis[] pages;
        public GameObject kitchen, search, grille, diary, journal, shelf;
        public NpcData baker;
        public Clue key, openedGrille, recognition;
        private const int BakerCase = 1;
        private const int FinalCase = 2;
        private const int DispenserStep = 3;

        private QuestService _quests;
        private EvidenceService _evidence;
        private NpcStates _states;
        private DialogueRunner _dialogue;
        private IPublisher<ForceDayPhase> _phases;
        private ICheckpointService _checkpoints;
        private IDisposable _dialogueEnded;
        private bool _questsChanged = true;
        private bool _sceneChanged = true;
        private bool _finished;

        [Inject]
        private void Construct(QuestService quests, EvidenceService evidence, NpcStates states,
            DialogueRunner dialogue, IPublisher<ForceDayPhase> phases, ICheckpointService checkpoints,
            ISubscriber<DialogueEnded> dialogueEnded)
        {
            _quests = quests;
            _evidence = evidence;
            _states = states;
            _dialogue = dialogue;
            _phases = phases;
            _checkpoints = checkpoints;
            _quests.ActiveTargetsChanged += InvalidateQuests;
            _evidence.Restored += InvalidateQuests;
            _evidence.ClueCollected += OnClueCollected;
            _evidence.HypothesisPassed += OnHypothesisPassed;
            _dialogueEnded = dialogueEnded.Subscribe(_ => _sceneChanged = true);
        }

        private void OnDestroy()
        {
            if (_dialogueEnded == null) return;
            _dialogueEnded.Dispose();
            _quests.ActiveTargetsChanged -= InvalidateQuests;
            _evidence.Restored -= InvalidateQuests;
            _evidence.ClueCollected -= OnClueCollected;
            _evidence.HypothesisPassed -= OnHypothesisPassed;
        }

        private void InvalidateQuests() => _questsChanged = true;
        private void OnClueCollected(Clue clue, Vector3? world, Vector2? board) => _sceneChanged = true;
        private void OnHypothesisPassed(Hypothesis hypothesis) => _sceneChanged = true;

        private void LateUpdate()
        {
            if ((!_questsChanged && !_sceneChanged) || _dialogue.IsRunning) return;

            // Rewards can schedule another pass for the next frame.
            if (_questsChanged)
            {
                _questsChanged = false;
                AdvanceCases();
            }

            _sceneChanged = false;
            RefreshScene();
        }

        private bool Completed(int index) => _quests.CompletedQuests.Any(q => q.Data == cases[index]);
        private QuestProgress Active(int index) => _quests.ActiveQuests.FirstOrDefault(q => q.Data == cases[index]);

        private void AdvanceCases()
        {
            for (int index = 1; index < cases.Length; index++)
            {
                if (!Completed(index - 1)) continue;
                if (_quests.StartQuest(cases[index]) && index == BakerCase)
                    _states[baker].Mood = -30;
            }

            for (int index = 0; index < cases.Length; index++)
            {
                var quest = Active(index);
                if (quest != null || Completed(index))
                    _evidence.UnlockHypothesis(pages[index]);
                if (quest?.CurrentStep?.Data.eventType == QuestEventType.DayEnded)
                    _phases.Publish(new ForceDayPhase(DayPhase.Evening));
            }
        }

        private void RefreshScene()
        {
            int? bakerStep = Active(BakerCase)?.CurrentStepIndex;
            int? finalStep = Active(FinalCase)?.CurrentStepIndex;
            RefreshBakerDialogue(bakerStep.HasValue, finalStep);

            kitchen.SetActive(Active(0)?.CurrentStepIndex == 0);
            search.SetActive(bakerStep == 2);
            bool opened = _evidence.HasClue(openedGrille);
            grille.SetActive(finalStep == 1 && _evidence.HasClue(key) && !opened);
            diary.SetActive(finalStep == 1 && opened);
            journal.SetActive(finalStep == 2 && _evidence.HasClue(recognition));

            bool complete = Completed(FinalCase);
            shelf.SetActive(complete);
            if (!complete || _finished) return;
            _finished = true;
            _checkpoints.SaveAsync().AsUniTask().Forget();
        }

        private void RefreshBakerDialogue(bool investigatingBaker, int? finalStep)
        {
            // A restored notebook may already contain the conclusion but lack the dispenser clue.
            if (investigatingBaker && _evidence.HasSolvedHypothesis(pages[BakerCase]) &&
                cases[BakerCase].steps[DispenserStep].target is Clue dispenser && !_evidence.HasClue(dispenser))
                _states[baker].Dialogue = pages[BakerCase].reward.dialogue;
            else if (finalStep == 0)
                _states[baker].Dialogue = cases[BakerCase].reward.dialogue;
        }
    }
}

