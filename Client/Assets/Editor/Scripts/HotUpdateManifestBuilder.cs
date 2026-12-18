using System;
using System.IO;
using System.Linq;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using HybridCLR.Editor;
using UnityEditor;
using UnityEngine;

public static class HotUpdateManifestBuilder
{
    private const string AssetPath = "Assets/Bundles/Common/HotUpdateManifest.json";

    [MenuItem("Tools/HotUpdate/Generate Manifest")]
    public static void Generate()
    {
        // 项目指定入口。依赖顺序与 HybridCLR 配置一致，避免维护第二份程序集列表。
        var manifest = new HotManifest
        {
            hotAssemblies = SettingsUtil.HotUpdateAssemblyNamesExcludePreserved.ToArray(),
            aotAssemblies = SettingsUtil.AOTAssemblyNames.ToArray(),
            entryAssemblyName = "Game.Hot",
            entryClassName = "GameFramework.Hot.GameHotEntry"
        };
        manifest.Validate();
        var entry = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == manifest.entryAssemblyName)?.GetType(manifest.entryClassName);
        if (entry == null || entry.IsAbstract || !typeof(IGameFlowFactory).IsAssignableFrom(entry) ||
            entry.GetConstructor(Type.EmptyTypes) == null)
        {
            throw new InvalidOperationException("无效的流程入口 " + manifest.entryClassName);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
        File.WriteAllText(AssetPath, JsonUtility.ToJson(manifest, true));
        AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
        Debug.Log("[构建] 已生成热更清单 " + string.Join(", ", manifest.hotAssemblies));
    }
}
