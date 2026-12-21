using _Project.Develop.Data.Questing.Quests;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(QuestStep))]
public class QuestStepDrawer : PropertyDrawer
{
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        => EditorGUI.GetPropertyHeight(property, label, true);

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var path = property.propertyPath;
        var start = path.LastIndexOf('[') + 1;
        if (start > 0 && path.EndsWith("]") &&
            int.TryParse(path.Substring(start, path.Length - start - 1), out var index))
            label = new GUIContent($"Step {index + 1}");

        EditorGUI.PropertyField(position, property, label, true);
    }
}
