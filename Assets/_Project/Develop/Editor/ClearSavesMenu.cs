using System.IO;
using _Project.Develop.Infrastructure.EntryPoints;
using UnityEditor;
using UnityEngine;

internal static class ClearSavesMenu
{
    private const string SkipPath = "Tools/Skip Tutorial";
    private const string SkipKey = "nto26-27.SkipTutorial";

    [MenuItem(SkipPath)]
    private static void ToggleSkip() => EditorPrefs.SetBool(SkipKey, !EditorPrefs.GetBool(SkipKey));

    [MenuItem(SkipPath, true)]
    private static bool ValidateSkip()
    {
        Menu.SetChecked(SkipPath, EditorPrefs.GetBool(SkipKey));
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private const string MenuPath = "Tools/Clear Saves";

    [MenuItem(MenuPath)]
    private static void Clear()
    {
        string path = CheckpointService.SavePath;
        File.Delete(path + ".tmp");
        File.Delete(path);
        Debug.Log("Checkpoint cleared: " + path);
    }

    [MenuItem(MenuPath, true)]
    private static bool CanClear() => !EditorApplication.isPlayingOrWillChangePlaymode;
}
