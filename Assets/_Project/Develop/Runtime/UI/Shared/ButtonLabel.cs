using TMPro;
using UnityEngine.UI;

namespace _Project.Develop.UI
{
    internal static class ButtonLabel
    {
        public static string Read(Button button)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            return label != null ? label.text : button.GetComponentInChildren<Text>(true)?.text;
        }

        public static void Set(Button button, string text)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.text = text;
            else if (button.GetComponentInChildren<Text>(true) is Text legacy)
                legacy.text = text;
        }
    }
}
