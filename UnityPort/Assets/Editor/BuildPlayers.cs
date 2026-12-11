using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OutpostZero.Editor
{
    public static class BuildPlayers
    {
        const string ScenePath = "Assets/OutpostZero.unity";

        [MenuItem("Outpost Zero/Build Windows")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/OutpostZero.exe");

        [MenuItem("Outpost Zero/Build Web")]
        public static void Web()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            Build(BuildTarget.WebGL, "Builds/Web");
        }

        [MenuItem("Outpost Zero/Create or Open Game Scene")]
        public static void OpenScene()
        {
            EnsureScene();
            EditorSceneManager.OpenScene(ScenePath);
        }

        static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Unable to save " + ScenePath);
            if (setup.Length > 0 && Array.TrueForAll(setup, entry => !string.IsNullOrEmpty(entry.path))) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        static void Build(BuildTarget target, string output)
        {
            EnsureScene();
            PlayerSettings.companyName = "OutpostZero";
            PlayerSettings.productName = "OutpostZero";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            if (target == BuildTarget.StandaloneWindows64)
                PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = target,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"{target} build {report.summary.result}. Errors: {report.summary.totalErrors}");
            Debug.Log($"{target} build succeeded: {Path.GetFullPath(output)}");
        }
    }
}
