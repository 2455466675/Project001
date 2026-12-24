using System;
using System.IO;
using System.Linq;
using GameFramework.Framework.Runtime;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.FrameworkEditor
{
    public static class FrameworkProject
    {
        public const string StartPath = "Assets/FrameworkStart.unity";
        public const string SamplePath = "Assets/FrameworkSample.unity";

        [MenuItem("Framework/Create/Minimal")]
        public static void Minimal() => Generate<FrameworkRunner>("Minimal");

        // Only add example scenes to a project. Never discard an open scene or replace a user asset.
        public static void Generate<T>(string profile) where T : FrameworkRunner
        {
            if (File.Exists(StartPath) || File.Exists(SamplePath))
            {
                throw new InvalidOperationException("Framework scenes already exist.");
            }
            bool fresh = SceneManager.sceneCount == 1 && string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
            if (fresh && SceneManager.GetActiveScene().isDirty)
            {
                throw new InvalidOperationException("Save the active scene before generating the sample.");
            }
            var options = AssetDatabase.LoadAssetAtPath<FrameworkOptions>("Assets/FrameworkOptions.asset");
            if (!options)
            {
                if (File.Exists("Assets/FrameworkOptions.asset"))
                {
                    throw new IOException("Options path occupied");
                }
                options = ScriptableObject.CreateInstance<FrameworkOptions>();
                options.dataFolder = profile;
                AssetDatabase.CreateAsset(options,"Assets/FrameworkOptions.asset");
            }
            Create(SamplePath, false);
            Create(StartPath, true);
            var entries = EditorBuildSettings.scenes.ToList();
            entries.Add(new EditorBuildSettingsScene(StartPath,true));
            entries.Add(new EditorBuildSettingsScene(SamplePath,true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(StartPath);

            void Create(string path, bool start)
            {
                var previous = SceneManager.GetActiveScene();
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,fresh ? NewSceneMode.Single : NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                try
                {
                    if (start)
                    {
                        var camera = new GameObject("Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
                        camera.clearFlags = CameraClearFlags.SolidColor;
                        camera.backgroundColor = new Color32(16,25,39,255);
                        var host = new GameObject(profile).AddComponent<T>();
                        host.options = options;
                    }
                    if (!EditorSceneManager.SaveScene(scene,path))
                    {
                        throw new IOException(path);
                    }
                }
                finally
                {
                    if (!fresh)
                    {
                        SceneManager.SetActiveScene(previous);
                        EditorSceneManager.CloseScene(scene,true);
                    }
                }
            }
        }

        [MenuItem("Framework/Validate sample")]
        public static void Validate()
        {
            var options = AssetDatabase.LoadAssetAtPath<FrameworkOptions>("Assets/FrameworkOptions.asset");
            if (!options || string.IsNullOrWhiteSpace(options.dataFolder) ||
                !File.Exists(StartPath) || !File.Exists(SamplePath) ||
                Path.GetFileNameWithoutExtension(SamplePath) != options.sampleScene)
            {
                throw new InvalidOperationException("Generate the sample and check the startup options.");
            }
            Debug.Log("Framework sample paths valid");
        }

        [MenuItem("Framework/Build Windows sample")]
        public static void Build()
        {
            Validate();
            var report = BuildPipeline.BuildPlayer(new [] {StartPath, SamplePath},
                "Builds/Windows/Framework.exe",BuildTarget.StandaloneWindows64,BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception(report.summary.result.ToString());
            }
        }

        [MenuItem("Framework/Runtime diagnostics")]
        public static void Inspect()
        {
            var runner = UnityEngine.Object.FindFirstObjectByType<FrameworkRunner>();
            var app = runner ? runner.App : null;
            if (app == null) { Debug.Log("No running instance"); return; }
            string assetEntries = app.Assets is AssetService assets ? assets.Entries.ToString() : "unknown";
            Debug.Log($"State {app.Scope.State} | Assets {assetEntries} | Timers {app.UI.Count+app.Real.Count+app.Game.Count+app.Fixed.Count}");
        }
    }
}
