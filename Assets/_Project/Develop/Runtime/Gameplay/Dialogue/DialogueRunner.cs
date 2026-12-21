using System;
using System.Collections.Generic;
using System.Linq;
using _Project.Develop.Data.Dialogue;
using _Project.Develop.Data.Npc;
using _Project.Develop.Gameplay.Npc;
using MessagePipe;
using UnityEngine;

namespace _Project.Develop.Gameplay.Dialogue
{
    public class DialogueRunner
    {
        private const int MaxAutomaticSteps = 128;

        private readonly Dictionary<Hash128, NodeData> _nodes = new();
        private readonly Dictionary<Type, IDialogueNodeHandler> _handlers = new();
        private class SuspendedDialogue
        {
            public DialogueDefinition Dialogue;
            public Hash128 ResumeNode;
            public DialogueNodeData PreviousDialogue;
            public bool TalkedPublished;
            public bool ReturnPending;

            public bool ShouldPlayReturn(DialogueDefinition requested) =>
                Dialogue == requested && ReturnPending &&
                requested.returnDialogue != null && requested.returnDialogue != requested;
        }

        private readonly Dictionary<NpcData, SuspendedDialogue> _suspended = new();
        private readonly NpcStates _states;
        private readonly IPublisher<DialogueEnded> _endedPublisher;
        private readonly IPublisher<NpcTalkedEvent> _talkedPublisher;
        private readonly IPublisher<DialogueChoicesShown> _choicesPublisher;
        private IReadOnlyList<ChoiceOptionData> _choices;
        private NpcData _npc;
        private DialogueDefinition _dialogue;
        private bool _talkedPublished;
        private bool _playingReturnDialogue;

        private Hash128 _nextNodeId;
        private NodeData _waitingNode;
        private bool _processing;

        public NpcData Interlocutor => _npc;
        public bool IsRunning { get; private set; }
        public bool IsChoosing => _choices != null;
        public bool IncludesSpeaker(NpcData speaker) => IsRunning &&
            (_npc == speaker || _nodes.Values.OfType<DialogueNodeData>().Any(node => node.character == speaker));
        public event Action ContinueRequested;

        public DialogueRunner(IEnumerable<IDialogueNodeHandler> handlers, IPublisher<DialogueEnded> endedPublisher,
            IPublisher<NpcTalkedEvent> talkedPublisher, IPublisher<DialogueChoicesShown> choicesPublisher, NpcStates states)
        {
            _states = states;
            _endedPublisher = endedPublisher;
            _talkedPublisher = talkedPublisher;
            _choicesPublisher = choicesPublisher;

            foreach (var handler in handlers)
            {
                if (!_handlers.TryAdd(handler.NodeType, handler))
                {
                    throw new InvalidOperationException($"Duplicate dialogue handler for {handler.NodeType.Name}.");
                }
            }
        }

        public void Start(DialogueDefinition dialogue, NpcData npc = null)
        {
            if (_processing)
            {
                Debug.LogWarning("Cannot start dialogue while processing a node.");
                return;
            }
            
            if (IsRunning)
            {
                Debug.LogWarning("Cannot start dialogue: another dialogue is active.");
                return;
            }

            _nodes.Clear();

            if (dialogue == null || dialogue.nodes == null)
            {
                Debug.LogError("Cannot start dialogue: invalid definition.");
                return;
            }

            SuspendedDialogue checkpoint = null;
            if (npc != null) _suspended.TryGetValue(npc, out checkpoint);
            var playReturn = checkpoint?.ShouldPlayReturn(dialogue) == true;
            if (playReturn)
                dialogue = dialogue.returnDialogue;

            if (!TryLoadNodes(dialogue))
                return;

            _nextNodeId = dialogue.entryNodeId;
            _dialogue = dialogue;
            _npc = npc;
            _playingReturnDialogue = playReturn;
            _talkedPublished = playReturn;
            if (checkpoint != null && !playReturn)
            {
                _suspended.Remove(npc);
                if (checkpoint.Dialogue == dialogue && dialogue.resumeAfterExit)
                    ResumeAtCheckpoint(checkpoint);
            }

            IsRunning = true;

            ProcessNodes();
        }

        private bool TryLoadNodes(DialogueDefinition dialogue)
        {
            foreach (var node in dialogue.nodes)
            {
                if (node == null || !_nodes.TryAdd(node.id, node))
                {
                    Debug.LogError("Cannot start dialogue: null node or duplicate node ID.");
                    _nodes.Clear();
                    return false;
                }
            }

            if (!_nodes.ContainsKey(dialogue.entryNodeId))
            {
                Debug.LogError("Cannot start dialogue: entry node was not found.");
                _nodes.Clear();
                return false;
            }

            return true;
        }

        private void ResumeAtCheckpoint(SuspendedDialogue checkpoint)
        {
            if (!_nodes.TryGetValue(checkpoint.ResumeNode, out var node) || node is EndNodeData)
                return;

            _nextNodeId = checkpoint.ResumeNode;
            _talkedPublished = checkpoint.TalkedPublished;
            if (_handlers[typeof(DialogueNodeData)] is DialogueNodeHandler handler)
                handler.PreviousDialogue = checkpoint.PreviousDialogue;
        }

        public void Continue()
        {
            if (!IsRunning || _waitingNode == null || _processing)
                return;

            var completedNode = _waitingNode;
            _waitingNode = null;

            _processing = true;
            try
            {
                if (_handlers[completedNode.GetType()] is IDialogueContinuationHandler handler)
                {
                    handler.Complete(completedNode);
                }
            }
            finally
            {
                _processing = false;
            }

            if (IsRunning)
                ProcessNodes();
        }

        public void RequestContinue()
        {
            ContinueRequested?.Invoke();
        }

        public void Choose(int index)
        {
            if (!IsChoosing || _processing)
                return;

            if (index < 0 || index >= _choices.Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            _nextNodeId = _choices[index].nextNodeId;
            _choices = null;
            ProcessNodes();
        }

        public void Interrupt()
        {
            if (!IsRunning || _processing)
                return;

            if (_waitingNode != null && _nodes.TryGetValue(_nextNodeId, out var next) && next is EndNodeData)
            {
                Continue();
                return;
            }

            if (!_playingReturnDialogue && _npc != null && (_waitingNode != null || IsChoosing) &&
                (_dialogue.resumeAfterExit || _dialogue.returnDialogue != null))
            {
                var previousDialogue = (_handlers[typeof(DialogueNodeData)] as DialogueNodeHandler)?.PreviousDialogue;
                _suspended[_npc] = new SuspendedDialogue
                {
                    Dialogue = _dialogue,
                    ResumeNode = _waitingNode?.id ?? _nextNodeId,
                    PreviousDialogue = previousDialogue,
                    TalkedPublished = _talkedPublished,
                    ReturnPending = _dialogue.returnDialogue != null
                };
            }

            Stop();
        }

        public void Stop()
        {
            if (!IsRunning)
                return;

            IsRunning = false;
            _waitingNode = null;
            _choices = null;
            _nextNodeId = default;
            _npc = null;
            _dialogue = null;
            _playingReturnDialogue = false;
            _nodes.Clear();

            _endedPublisher.Publish(new DialogueEnded());
        }

        private void ProcessNodes()
        {
            _processing = true;

            try
            {
                for (int i = 0; i < MaxAutomaticSteps; i++)
                {
                    if (!IsRunning) return;

                    var step = ExecuteNextNode(out var node);
                    if (!IsRunning) return;

                    if (step.kind == DialogueStepKind.GoTo)
                    {
                        _nextNodeId = step.nextNodeId;
                        continue;
                    }

                    PauseOrFinish(node, step);
                    return;
                }

                throw new InvalidOperationException("Dialogue exceeded the automatic step limit. Check for a loop.");
            }
            catch
            {
                Stop();
                throw;
            }
            finally
            {
                _processing = false;
            }
        }

        private DialogueStep ExecuteNextNode(out NodeData node)
        {
            if (!_nodes.TryGetValue(_nextNodeId, out node))
                throw new InvalidOperationException($"Dialogue node '{_nextNodeId}' was not found.");
            if (!_handlers.TryGetValue(node.GetType(), out var handler))
                throw new InvalidOperationException($"No dialogue handler registered for {node.GetType().Name}.");
            return handler.Handle(node);
        }

        private void PauseOrFinish(NodeData node, DialogueStep step)
        {
            switch (step.kind)
            {
                case DialogueStepKind.Wait:
                    _waitingNode = node;
                    _nextNodeId = step.nextNodeId;
                    if (step.publishTalked) PublishTalked();
                    break;

                case DialogueStepKind.Choose:
                    _choices = step.choices;
                    _waitingNode = null;
                    _choicesPublisher.Publish(new DialogueChoicesShown(_choices));
                    break;

                case DialogueStepKind.End:
                    FinishDialogue(step.setDialogue);
                    break;

                default:
                    throw new InvalidOperationException($"Unsupported dialogue step: {step.kind}.");
            }
        }

        private void FinishDialogue(DialogueDefinition nextDialogue)
        {
            if (_npc != null && nextDialogue != null)
            {
                _states[_npc].Dialogue = nextDialogue;
                _suspended.Remove(_npc);
            }
            else if (_playingReturnDialogue)
            {
                _suspended[_npc].ReturnPending = false;
            }

            PublishTalked();
            Stop();
        }

        private void PublishTalked()
        {
            if (_talkedPublished || _npc == null)
                return;
            
            _talkedPublished = true;
            _talkedPublisher.Publish(new NpcTalkedEvent(_npc));
        }
    }
}
