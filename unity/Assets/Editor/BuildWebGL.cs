using System.IO;
using GravityCourier.Game;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GravityCourier.EditorTools
{
    /// <summary>
    /// Makes the one scene the game needs and builds the WebGL player into ../site/play.
    /// From a terminal:
    ///   Unity -batchmode -quit -projectPath unity -executeMethod GravityCourier.EditorTools.BuildWebGL.Build -logFile -
    /// </summary>
    public static class BuildWebGL
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Gravity Courier/Make main scene")]
        public static void MakeScene()
        {
            if (File.Exists(ScenePath)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("Gravity Courier").AddComponent<GameMain>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        [MenuItem("Gravity Courier/Build WebGL into site/play")]
        public static void Build()
        {
            MakeScene();
            PlayerSettings.productName = "Gravity Courier";
            PlayerSettings.companyName = "LukasCS";
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 800;
            // GitHub Pages does not send the headers that compressed Unity builds need, so build uncompressed.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;

            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../site/play"));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"WebGL build {report.summary.result}, {report.summary.totalSize} bytes, into {output}");
            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
