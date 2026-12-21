using System.Collections.Generic;
using System.Linq;
using System.Text;
using _Project.Develop.Gameplay.Evidence;
using _Project.Develop.Gameplay.Quests;
using _Project.Develop.Gameplay.Timeline;
using TMPro;
using UnityEngine;

namespace _Project.Develop.UI.Timeline
{
    internal class DayReport
    {
        private readonly DayService _day;
        private readonly QuestService _quests;
        private readonly EvidenceService _evidence;

        public DayReport(DayService day, QuestService quests, EvidenceService evidence)
        {
            _day = day;
            _evidence = evidence;
            _quests = quests;
        }

        public void Populate(TMP_Text notebookSummary)
        {
            notebookSummary.fontStyle &= ~FontStyles.Italic;
            notebookSummary.alignment = TextAlignmentOptions.TopLeft;
            notebookSummary.color = new Color32(58, 41, 32, 255);
            notebookSummary.overflowMode = TextOverflowModes.Page;
            notebookSummary.pageToDisplay = 1;
            notebookSummary.text = BuildDayReport(_day.DayNumber,
                _quests.CompletedToday.Select(quest => quest.Data.questName),
                _evidence.CollectedToday.Select(clue => clue.title));
        }

        private static string BuildDayReport(int day, IEnumerable<string> quests, IEnumerable<string> clues)
        {
            var text = new StringBuilder($"<size=70%><color=#765744>ДЕНЬ {day}</color></size>\n");
            text.Append("<size=145%><b>Итоги дня</b></size>\n\n");
            AppendSection(text, "Завершённые дела", quests, "Сегодня дел не завершено.");
            text.AppendLine();
            AppendSection(text, "Новые улики", clues, "Сегодня новых улик нет.");
            return text.ToString();
        }

        private static void AppendSection(StringBuilder report, string heading, IEnumerable<string> titles, string empty)
        {
            var entries = titles.ToArray();
            report.AppendLine($"<b><color=#765744>{heading} · {entries.Length}</color></b>");
            if (entries.Length == 0)
                report.AppendLine(empty);

            foreach (var title in entries)
                report.AppendLine($"— <noparse>{title}</noparse>");
        }
    }
}
