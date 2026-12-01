using System.Linq;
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
        QuestService quests;
        EvidenceService evidence;
        NpcStates states;
        DialogueRunner dialogue;
        IPublisher<ForceDayPhase> phases;
        ICheckpointService checkpoints;
        bool dirty = true;
        bool finished;

        [Inject]
        void Construct(QuestService q, EvidenceService e, NpcStates n, DialogueRunner d,
            IPublisher<ForceDayPhase> p, ICheckpointService saves)
        {
            quests=q; evidence=e; states=n; dialogue=d; phases=p; checkpoints=saves;
            quests.ActiveTargetsChanged += Changed;
        }

        void Changed() => dirty = true;
        void OnDestroy() { if (quests != null) quests.ActiveTargetsChanged -= Changed; }

        void LateUpdate()
        {
            if (dialogue.IsRunning) return;
            if (dirty)
            {
                dirty=false;
                for (var index = 1; index < cases.Length; index++)
                {
                    if (!quests.CompletedQuests.Any(progress => progress.Data == cases[index - 1]))
                        continue;

                    if (quests.StartQuest(cases[index]) && index == 1)
                        states[baker].Mood = -30;
                }
                for(int i=0;i<cases.Length;i++)
                {
                    var q=quests.ActiveQuests.FirstOrDefault(x=>x.Data==cases[i]);
                    if (q != null || quests.CompletedQuests.Any(progress => progress.Data == cases[i]))
                        evidence.UnlockHypothesis(pages[i]);

                    if (q?.CurrentStep.Data.eventType == QuestEventType.DayEnded)
                        phases.Publish(new ForceDayPhase(DayPhase.Evening));
                }
            }
            int step(Quest q) => quests.ActiveQuests.FirstOrDefault(p=>p.Data==q)?.CurrentStepIndex ?? -1;
            var a=step(cases[0]); var b=step(cases[1]); var c=step(cases[2]);
            // The notebook can already contain the conclusion when a save is loaded.
            // Keep the follow-up available until the baker gives the dispenser clue.
            if (b >= 0 && evidence.HasSolvedHypothesis(pages[1]) &&
                cases[1].steps[3].target is Clue dispenserClue && !evidence.HasClue(dispenserClue))
                states[baker].Dialogue = pages[1].reward.dialogue;
            else if (c == 0)
                states[baker].Dialogue = cases[1].reward.dialogue;

            kitchen.SetActive(a==0);
            search.SetActive(b==2);
            grille.SetActive(c==1 && evidence.HasClue(key) && !evidence.HasClue(openedGrille));
            diary.SetActive(c==1 && evidence.HasClue(openedGrille));
            journal.SetActive(c==2 && evidence.HasClue(recognition));
            bool complete=quests.CompletedQuests.Any(q=>q.Data==cases[2]);
            shelf.SetActive(complete);
            if(complete && !finished){finished=true; SaveEnding();}
        }

        async void SaveEnding() => await checkpoints.SaveAsync();
    }
}

