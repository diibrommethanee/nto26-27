using System;
using _Project.Develop.Data.Dialogue;
using _Project.Develop.Data.Questing.Quests;
using _Project.Develop.Gameplay.Quests;
using _Project.Develop.Data.Npc;
using _Project.Develop.Gameplay.Dialogue;
using _Project.Develop.Gameplay.Npc;
using _Project.Develop.Gameplay.Player;
using _Project.Develop.Gameplay.Timeline;
using MessagePipe;
using UnityEngine;
using VContainer;

namespace _Project.Develop.Gameplay.NPC
{
    public class NpcInteract : MonoBehaviour, IInteractable
    {
        [SerializeField] private NpcData npcData;
        
        [SerializeField] private Transform dialogueAnchor;

        [SerializeField] private DialogueDefinition[] supersededDialogues = Array.Empty<DialogueDefinition>();
        [SerializeField] private Quest[] hintQuests = Array.Empty<Quest>();

        private DialogueDefinition _hintDialogue;
        private QuestService _quests;

        public NpcData Data => npcData;
        public Transform DialogueAnchor => dialogueAnchor;
        internal NpcDialogueExit DialogueZone => GetComponentInChildren<NpcDialogueExit>();

        private DialogueRunner _dialogueRunner;
        private DayService _dayService;
        private NpcStates _states;
        private IPublisher<NpcInteractedEvent> _interactPublisher;

        [Inject]
        public void Construct(IPublisher<NpcInteractedEvent> interactPublisher, DialogueRunner dialogueRunner,
            DayService dayService, NpcStates states, QuestService quests)
        {
            _interactPublisher = interactPublisher;
            _dialogueRunner = dialogueRunner;
            _dayService = dayService;
            
            _states = states;
            _quests = quests;
        }
        
        internal void EndDialogueOnExit()
        {
            if (_dialogueRunner.Interlocutor == npcData)
                _dialogueRunner.Interrupt();
        }

        public void Interact()
        {
            if (_dialogueRunner.IsRunning)
                return;

            var dialogue = _states[npcData].Dialogue;
            if (_dayService.DayNumber > 1 && Array.IndexOf(supersededDialogues, dialogue) >= 0)
                dialogue = GetCurrentHint() ?? dialogue;
            if (dialogue != null && !_dayService.TrySpendDialogueTime())
                return;

            _interactPublisher.Publish(new NpcInteractedEvent(npcData, dialogueAnchor));

            if (dialogue != null)
                _dialogueRunner.Start(dialogue, npcData);
        }

        private DialogueDefinition GetCurrentHint()
        {
            foreach (var progress in _quests.ActiveQuests)
            {
                if (Array.IndexOf(hintQuests, progress.Data) < 0 || progress.CurrentStep is not { } step)
                    continue;

                if (_hintDialogue == null)
                {
                    _hintDialogue = ScriptableObject.CreateInstance<DialogueDefinition>();
                    _hintDialogue.resumeAfterExit = false;
                    _hintDialogue.entryNodeId = Hash128.Compute("investigation-hint");
                    var end = Hash128.Compute("investigation-hint-end");
                    _hintDialogue.nodes.Add(new DialogueNodeData
                    {
                        id = _hintDialogue.entryNodeId,
                        nextNodeId = end,
                        character = npcData
                    });
                    _hintDialogue.nodes.Add(new EndNodeData { id = end });
                }

                ((DialogueNodeData)_hintDialogue.nodes[0]).text = step.Data.title;
                return _hintDialogue;
            }

            return null;
        }

        private void OnDestroy()
        {
            if (_hintDialogue != null)
                Destroy(_hintDialogue);
        }
    }
}
