using System.IO;
using _Project.Develop.Infrastructure.EntryPoints;
using _Project.Develop.Infrastructure.Settings;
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
        DeleteSave(CheckpointService.SavePath);
        DeleteSave(GameSettingsService.SettingsPath);
        Debug.Log("Checkpoint and game settings cleared.");
    }

    private static void DeleteSave(string path)
    {
        File.Delete(path + ".tmp");
        File.Delete(path);
    }

    [MenuItem(MenuPath, true)]
    private static bool CanClear() => !EditorApplication.isPlayingOrWillChangePlaymode;
}
