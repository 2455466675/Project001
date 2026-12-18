using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Framework.Tests
{
    public sealed class HybridCLRCodeLoaderTests
    {
        private sealed class FakeHandle<T> : IAssetHandle<T> where T : UnityEngine.Object
        {
            public T Asset { get; }
            public bool IsValid { get; private set; } = true;

            public FakeHandle(T asset) => Asset = asset;

            public void Dispose() => IsValid = false;
        }

        private sealed class FakeAssets : IAssetService
        {
            public TextAsset Asset { get; }

            public FakeAssets(string json) => Asset = new TextAsset(json);

            UniTask<IAssetHandle<T>> IAssetService.LoadAsync<T>(string address, CancellationToken token)
            {
                if (!(Asset is T typed))
                {
                    throw new InvalidOperationException("Unexpected asset type: " + typeof(T).FullName);
                }
                return UniTask.FromResult<IAssetHandle<T>>(new FakeHandle<T>(typed));
            }

            ISceneHandle IAssetService.LoadScene(string assetPath, UnityEngine.SceneManagement.LoadSceneMode mode)
            {
                throw new NotSupportedException();
            }

            UniTask<ISceneHandle> IAssetService.LoadSceneAsync(string assetPath, UnityEngine.SceneManagement.LoadSceneMode mode)
            {
                throw new NotSupportedException();
            }
        }

        [Test]
        public void LoadAsync_RejectsManifestWithoutHotAssemblies()
        {
            var assets = new FakeAssets("{\"aotAssemblies\":[],\"hotAssemblies\":[],\"entryAssemblyName\":\"\",\"entryClassName\":\"\"}");
            try
            {
                var loader = new HybridCLRCodeLoader(assets, "HotUpdateManifest", null);
                IFrameworkCodeLoader contract = loader;

                Assert.Throws<ArgumentException>(() =>
                    contract.LoadAsync<object>(CancellationToken.None).GetAwaiter().GetResult());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(assets.Asset);
            }
        }
    }
}
