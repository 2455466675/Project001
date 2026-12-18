using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using HybridCLR;
using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    [Serializable]
    public sealed class HotManifest
    {
        public string[] aotAssemblies, hotAssemblies;
        public string entryAssemblyName, entryClassName;

        public void Validate()
        {
            if (hotAssemblies == null || string.IsNullOrWhiteSpace(entryClassName) ||
                Array.IndexOf(hotAssemblies, entryAssemblyName) < 0)
            {
                throw new ArgumentException("Missing hot entry assembly or type");
            }
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in new[] { aotAssemblies ?? Array.Empty<string>(), hotAssemblies })
            {
                foreach (var name in group)
                {
                    if (string.IsNullOrWhiteSpace(name) || !names.Add(name))
                    {
                        throw new ArgumentException("Invalid or duplicate assembly: " + name);
                    }
                }
            }
        }
    }

    /// <summary>
    /// 从资源服务读取热更清单和程序集并加载入口。地址解析规则由组合根提供，
    /// 未提供时按“程序集名 + .dll”读取；必须在内容准备阶段完成后调用。
    /// </summary>
    public sealed class HybridCLRCodeLoader : FrameworkService, IFrameworkCodeLoader
    {
        private readonly IAssetService assets;
        private readonly string manifestAddress;
        private readonly IFrameworkLogger logger;
        private readonly Func<string, string> resolveAssemblyAddress;

        /// <summary>
        /// 创建 HybridCLR 代码加载器。logger 可省略；resolveAssemblyAddress 用于覆盖程序集地址规则。
        /// </summary>
        public HybridCLRCodeLoader(IAssetService assets, string manifestAddress, IFrameworkLogger logger, Func<string, string> resolveAssemblyAddress = null)
        {
            this.assets = assets ?? throw new ArgumentNullException(nameof(assets));
            if (string.IsNullOrWhiteSpace(manifestAddress))
            {
                throw new ArgumentException("Manifest address must not be empty.", nameof(manifestAddress));
            }
            this.manifestAddress = manifestAddress;
            this.logger = logger;
            this.resolveAssemblyAddress = resolveAssemblyAddress ?? (name => name + ".dll");
        }

        async UniTask<T> IFrameworkCodeLoader.LoadAsync<T>(CancellationToken cancellationToken)
        {
            logger?.Info("[热更清单] 读取 " + manifestAddress);

            byte[] data = await ReadContentAsync(manifestAddress, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            HotManifest manifest = JsonUtility.FromJson<HotManifest>(Encoding.UTF8.GetString(data));
            if (manifest == null)
            {
                throw new InvalidOperationException("Hot manifest is empty: " + manifestAddress);
            }

            return await LoadAsync<T>(manifest, cancellationToken);
        }

        private async UniTask<T> LoadAsync<T>(HotManifest manifest, CancellationToken token) where T : class
        { 
            token.ThrowIfCancellationRequested();
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }
            manifest.Validate();
            logger?.Info($"[热更清单] AOT {manifest.aotAssemblies?.Length ?? 0}，热更 {manifest.hotAssemblies.Length}，入口 {manifest.entryClassName}");
            Assembly entry = null;
#if UNITY_EDITOR
            logger?.Info("[热更代码] Editor 使用已编译程序集，跳过 AOT 补充和 DLL 重复装载");
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var name in manifest.hotAssemblies)
            {
                var assembly = Array.Find(assemblies, item => item.GetName().Name == name);
                if (assembly == null)
                {
                    throw new InvalidOperationException("Missing Editor assembly " + name);
                }
                if (name == manifest.entryAssemblyName)
                {
                    entry = assembly;
                }
                logger?.Info("[热更代码] Editor 已解析 " + name);
            }
            await UniTask.Yield(token);
#else
            foreach (var name in manifest.aotAssemblies ?? Array.Empty<string>())
            {
                logger?.Info("[热更代码] 补充 AOT 元数据 " + name);
                var data = await ReadAssembly(name,token);
                token.ThrowIfCancellationRequested();
                var result = RuntimeApi.LoadMetadataForAOTAssembly(data, HomologousImageMode.SuperSet);
                if (result != LoadImageErrorCode.OK)
                {
                    throw new InvalidOperationException(name + ": " + result);
                }
            }
            foreach (var name in manifest.hotAssemblies)
            {
                logger?.Info("[热更代码] 装载 " + name + ".dll");
                var bytes = await ReadAssembly(name,token);
                token.ThrowIfCancellationRequested();
                var assembly = Assembly.Load(bytes);
                if (assembly.GetName().Name != name)
                {
                    throw new InvalidOperationException("Assembly mismatch " + name);
                }
                if (name == manifest.entryAssemblyName)
                {
                    entry = assembly;
                }
            }
#endif
            token.ThrowIfCancellationRequested();
            var type = entry?.GetType(manifest.entryClassName, false);
            if (type == null || type.IsAbstract || !typeof(T).IsAssignableFrom(type))
            {
                throw new InvalidOperationException("Invalid entry " + manifest.entryClassName);
            }
            return (T)Activator.CreateInstance(type);
        }

        private UniTask<byte[]> ReadAssembly(string name, CancellationToken cancellationToken)
        {
            return ReadContentAsync(resolveAssemblyAddress(name), cancellationToken);
        }

        private async UniTask<byte[]> ReadContentAsync(string address, CancellationToken cancellationToken)
        {
            using IAssetHandle<TextAsset> handle = await assets.LoadAsync<TextAsset>(address, cancellationToken);
            TextAsset asset = handle.Asset;
            if (asset == null)
            {
                throw new InvalidOperationException("Asset service returned no TextAsset: " + address);
            }
            return asset.bytes;
        }
    }
}
