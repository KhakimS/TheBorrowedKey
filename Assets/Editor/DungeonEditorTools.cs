using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BorrowedKey.Editor
{
    // Small editor helpers. Levels are built by hand: rooms are objects/prefabs under "Escape from the Dungeon",
    // configured in the Inspector (DungeonRoom), in the order of the Rooms list on DungeonGame.
    public static class DungeonEditorTools
    {
        public const string ScenePath = "Assets/Scenes/EscapeFromTheDungeon.unity";

        // Open the game scene when Unity starts with an empty, untitled scene.
        [InitializeOnLoadMethod]
        static void OnLoad()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                var active = SceneManager.GetActiveScene();
                if (active.isDirty || active.path.Length != 0) return;
                if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
            };
        }

        [MenuItem("Dungeon/Build Windows player")]
        public static void BuildWindows()
        {
            string project = Path.GetDirectoryName(Application.dataPath);
            string folder = Path.Combine(project, "Builds", "Windows");
            Directory.CreateDirectory(folder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(folder, "TheBorrowedKey.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build: " + report.summary.result);
        }
    }
}
