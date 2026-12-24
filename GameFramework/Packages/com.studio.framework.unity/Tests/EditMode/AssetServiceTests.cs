using System;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Framework.Tests
{
    public sealed class AssetServiceTests
    {
        private sealed class FakeSource : IAssetSource
        {
            private readonly Object asset;
            private int acquireCount;
            private int releaseCount;

            public int AcquireCount => acquireCount;
            public int ReleaseCount => releaseCount;

            public FakeSource(Object asset)
            {
                this.asset = asset;
            }

            UniTask<IAssetHandle<T>> IAssetSource.AcquireAsync<T>(string address)
            {
                acquireCount++;
                if (!(asset is T typed))
                {
                    throw new InvalidOperationException("Unexpected asset type: " + typeof(T).FullName);
                }

                return UniTask.FromResult<IAssetHandle<T>>(new AssetLease<T>(typed, () => releaseCount++));
            }

            ISceneHandle IAssetSource.LoadScene(string assetPath, LoadSceneMode mode)
            {
                throw new NotSupportedException("AssetServiceTests only load assets.");
            }

            UniTask<ISceneHandle> IAssetSource.LoadSceneAsync(string assetPath, LoadSceneMode mode)
            {
                throw new NotSupportedException("AssetServiceTests only load assets.");
            }
        }

        private sealed class DelayedSource : IAssetSource
        {
            private readonly Object asset;
            private readonly UniTaskCompletionSource gate = new UniTaskCompletionSource();
            private int releaseCount;

            public int ReleaseCount => releaseCount;

            public DelayedSource(Object asset)
            {
                this.asset = asset;
            }

            async UniTask<IAssetHandle<T>> IAssetSource.AcquireAsync<T>(string address)
            {
                await gate.Task;
                if (!(asset is T typed))
                {
                    throw new InvalidOperationException("Unexpected asset type: " + typeof(T).FullName);
                }
                return new AssetLease<T>(typed, () => releaseCount++);
            }

            ISceneHandle IAssetSource.LoadScene(string assetPath, LoadSceneMode mode)
            {
                throw new NotSupportedException("AssetServiceTests only load assets.");
            }

            UniTask<ISceneHandle> IAssetSource.LoadSceneAsync(string assetPath, LoadSceneMode mode)
            {
                throw new NotSupportedException("AssetServiceTests only load assets.");
            }

            public void Complete()
            {
                gate.TrySetResult();
            }
        }

        [Test]
        public void LoadAsync_SharesRequestAndReleasesWhenLastLeaseIsDisposed()
        {
            Texture2D texture = new Texture2D(2, 2);
            FakeSource source = new FakeSource(texture);
            AssetService service = new AssetService(source);
            IAssetHandle<Texture2D> first = null;
            IAssetHandle<Texture2D> second = null;
            try
            {
                first = service.LoadAsync<Texture2D>("test/shared").GetAwaiter().GetResult();
                second = service.LoadAsync<Texture2D>("test/shared").GetAwaiter().GetResult();

                Assert.That(source.AcquireCount, Is.EqualTo(1));
                Assert.That(first.Asset, Is.SameAs(texture));

                first.Dispose();
                Assert.That(source.ReleaseCount, Is.Zero);
                second.Dispose();
                Assert.That(source.ReleaseCount, Is.EqualTo(1));
            }
            finally
            {
                first?.Dispose();
                second?.Dispose();
                service.DisposeAsync().GetAwaiter().GetResult();
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void DisposeAsync_ReleasesActiveLeaseAndRejectsNewRequests()
        {
            Texture2D texture = new Texture2D(2, 2);
            FakeSource source = new FakeSource(texture);
            AssetService service = new AssetService(source);
            IAssetHandle<Texture2D> lease = null;
            try
            {
                lease = service.LoadAsync<Texture2D>("test/close").GetAwaiter().GetResult();
                service.DisposeAsync().GetAwaiter().GetResult();

                Assert.That(source.ReleaseCount, Is.EqualTo(1));
                Assert.Throws<ObjectDisposedException>(() =>
                    service.LoadAsync<Texture2D>("test/close").GetAwaiter().GetResult());
            }
            finally
            {
                lease?.Dispose();
                service.DisposeAsync().GetAwaiter().GetResult();
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void DisposeAsync_WaitsForInFlightFetchAndReleasesLease()
        {
            Texture2D texture = new Texture2D(2, 2);
            DelayedSource source = new DelayedSource(texture);
            AssetService service = new AssetService(source);
            UniTask<IAssetHandle<Texture2D>> pending = default;
            try
            {
                pending = service.LoadAsync<Texture2D>("test/pending");
                UniTask shutdown = service.DisposeAsync();

                Assert.That(shutdown.Status, Is.EqualTo(UniTaskStatus.Pending));
                source.Complete();
                shutdown.GetAwaiter().GetResult();

                Assert.That(source.ReleaseCount, Is.EqualTo(1));
                Assert.Throws<OperationCanceledException>(() => pending.GetAwaiter().GetResult());
            }
            finally
            {
                service.DisposeAsync().GetAwaiter().GetResult();
                Object.DestroyImmediate(texture);
            }
        }
    }
}
