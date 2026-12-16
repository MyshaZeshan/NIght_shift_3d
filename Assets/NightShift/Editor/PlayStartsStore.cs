using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// Pressing Play while Unity's empty SampleScene is open starts the store instead.
/// Any other scene plays normally. Also makes the store the first scene in a built game.
/// </summary>
[InitializeOnLoad]
static class PlayStartsStore
{
    const string Sample = "Assets/Scenes/SampleScene.unity";

    static PlayStartsStore()
    {
        EditorApplication.delayCall += () => { Apply(SceneManager.GetActiveScene()); AddToBuild(); };
        EditorSceneManager.activeSceneChangedInEditMode += (_, now) => Apply(now);
    }

    static void Apply(Scene scene)
    {
        EditorSceneManager.playModeStartScene =
            scene.path == Sample ? AssetDatabase.LoadAssetAtPath<SceneAsset>(StoreBuilder.ScenePath) : null;
    }

    static void AddToBuild()
    {
        var scenes = EditorBuildSettings.scenes;
        if (scenes.Any(s => s.path == StoreBuilder.ScenePath)) return;
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(StoreBuilder.ScenePath, true) }
            .Concat(scenes.Where(s => s.path != Sample)).ToArray();
    }
}