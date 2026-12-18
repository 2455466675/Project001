using System;
using System.Linq;
using GameFramework.Framework.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.FrameworkEditor
{
    // 在新 Unity 项目中生成纯框架宿主，保留已有场景和构建配置。
    public static class FrameworkConsoleProject
    {
        private const string StartPath = "Assets/FrameworkStart.unity";
        private const string OptionsPath = "Assets/FrameworkOptions.asset";

        [MenuItem("Framework/Create/Headless Hot Update Host")]
        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(StartPath))
            {
                throw new InvalidOperationException("FrameworkStart.unity 已存在。");
            }
            if (System.IO.File.Exists(StartPath))
            {
                throw new InvalidOperationException("FrameworkStart.unity 路径已被占用。");
            }

            var options = AssetDatabase.LoadAssetAtPath<FrameworkOptions>(OptionsPath);
            if (!options)
            {
                if (System.IO.File.Exists(OptionsPath))
                {
                    throw new InvalidOperationException("FrameworkOptions.asset 路径已被其他资产占用。");
                }
                options = ScriptableObject.CreateInstance<FrameworkOptions>();
                AssetDatabase.CreateAsset(options, OptionsPath);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var host = new GameObject("FrameworkRunner").AddComponent<HotUpdateRunner>();
                host.options = options;
                if (!EditorSceneManager.SaveScene(scene, StartPath))
                {
                    throw new InvalidOperationException("无法保存 FrameworkStart.unity。");
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }

            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(item => item.path == StartPath))
            {
                scenes.Add(new EditorBuildSettingsScene(StartPath, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(StartPath);
            Debug.Log("[Framework] 已创建无 UI 启动场景 " + StartPath);
        }
    }
}
