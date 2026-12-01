using System.Collections.Generic;
using _Project.Develop.Data.Evidence;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.UI.Evidence
{
    internal class HypothesisAnswerSlot
    {
        private readonly TMP_Dropdown _dropdown;
        private readonly List<Clue> _options = new();

        public Clue Selection => _dropdown.value > 0 ? _options[_dropdown.value - 1] : null;

        public HypothesisAnswerSlot(TMP_Dropdown dropdown)
        {
            _dropdown = dropdown;
            FitLabel(dropdown.captionText);
            FitLabel(dropdown.itemText);
            var layout = dropdown.GetComponent<LayoutElement>();
            if (!layout) layout = dropdown.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = 184f;
        }

        private static void FitLabel(TMP_Text label)
        {
            label.enableAutoSizing = true;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = 10f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        public void Refresh(Hypothesis hypothesis, int index, IReadOnlyList<Clue> collected,
            Clue selected, HashSet<Clue> usedClues, bool solved)
        {
            Close();
            _options.Clear();
            var labels = new List<string> { "______" };
            foreach (var clue in collected)
            {
                if (!clue.FitsSlot(hypothesis, index) || (clue != selected && usedClues.Contains(clue)))
                    continue;

                _options.Add(clue);
                labels.Add(clue.fillWord);
            }

            _dropdown.ClearOptions();
            _dropdown.AddOptions(labels);
            _dropdown.SetValueWithoutNotify(_options.IndexOf(selected) + 1);
            _dropdown.RefreshShownValue();
            _dropdown.interactable = !solved && _options.Count > 0;
        }

        public void Close()
        {
            if (_dropdown.IsExpanded)
                _dropdown.Hide();
        }
    }
}


