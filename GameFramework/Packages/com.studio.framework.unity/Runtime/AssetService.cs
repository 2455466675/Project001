using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GameFramework.Framework.Runtime
{
    public sealed class AssetLease<T> : IAssetHandle<T> where T : Object
    {
        private Action release;
        private readonly T value;

        public T Asset => IsValid ? value : throw new ObjectDisposedException(typeof(T).Name);
        public bool IsValid => release != null && value;

        public AssetLease(T value, Action release)
        {
            this.value = value ? value : throw new ArgumentNullException(nameof(value));
            this.release = release ?? throw new ArgumentNullException(nameof(release));
        }

        public void Dispose() => Interlocked.Exchange(ref release, null)?.Invoke();
    }

    public sealed class LocalAssetProvider : IAssetSource
    {
        public async UniTask<IAssetHandle<T>> AcquireAsync<T>(string address) where T : Object
        {
            var request = Resources.LoadAsync<T>(address);
            await request;
            if (!(request.asset is T value))
            {
                throw new FileNotFoundException("Resources address not found", address);
            }
            // Unity keeps shared Resources assets alive until the next unused-assets collection.
            return new AssetLease<T>(value, () => { });
        }

        public ISceneHandle LoadScene(string assetPath, LoadSceneMode mode)
        {
            throw new NotSupportedException("Local Resources does not load scenes. Use LocalSceneModule.");
        }

        public UniTask<ISceneHandle> LoadSceneAsync(string assetPath, LoadSceneMode mode)
        {
            throw new NotSupportedException("Local Resources does not load scenes. Use LocalSceneModule.");
        }
    }

    // Requests and handles are owned by the Unity thread. Only the waiter is cancelled.
    public sealed class AssetService : FrameworkService, IAssetService, IDisposable
    {
        private sealed class Entry
        {
            public readonly UniTaskCompletionSource<Object> Ready = new UniTaskCompletionSource<Object>();
            public IDisposable Lease;
            public int Users;
            public bool Finished;
        }

        private readonly IAssetSource source;
        private readonly Dictionary<(string, Type), Entry> cache = new Dictionary<(string, Type), Entry>();
        private int activeFetches;
        private UniTaskCompletionSource drained;
        private bool disposed;

        public int Entries => cache.Count;

        public AssetService(IAssetSource source) => this.source = source ?? throw new ArgumentNullException(nameof(source));

        public async UniTask<IAssetHandle<T>> LoadAsync<T>(string address, CancellationToken token = default) where T : Object
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(AssetService));
            }
            if (string.IsNullOrWhiteSpace(address))
            {
                throw new ArgumentException(nameof(address));
            }
            token.ThrowIfCancellationRequested();
            var key = (address, typeof(T));
            if (!cache.TryGetValue(key, out Entry item))
            {
                item = new Entry { Users = 1 };
                cache.Add(key, item);
                Fetch<T>(key, item).Forget();
            }
            else
            {
                ++item.Users;
            }
            try
            {
                var result = await item.Ready.Task.AttachExternalCancellation(token);
                token.ThrowIfCancellationRequested();
                if (disposed)
                {
                    throw new ObjectDisposedException(nameof(AssetService));
                }
                return new AssetLease<T>((T)result, () => Drop(key, item));
            }
            catch
            {
                await UniTask.SwitchToMainThread();
                Drop(key, item);
                throw;
            }
        }

        public ISceneHandle LoadScene(string assetPath, LoadSceneMode mode)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(AssetService));
            }
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                throw new ArgumentException("Scene address must not be empty.", nameof(assetPath));
            }

            return source.LoadScene(assetPath, mode);
        }

        public UniTask<ISceneHandle> LoadSceneAsync(string assetPath, LoadSceneMode mode)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(AssetService));
            }
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                throw new ArgumentException("Scene address must not be empty.", nameof(assetPath));
            }

            return source.LoadSceneAsync(assetPath, mode);
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            foreach (var pair in new List<KeyValuePair<(string,Type),Entry>>(cache))
            {
                pair.Value.Ready.TrySetCanceled();
                Collect(pair.Key, pair.Value);
            }
            cache.Clear();
        }

        public override UniTask DisposeAsync()
        {
            Dispose();
            if (activeFetches == 0)
            {
                return UniTask.CompletedTask;
            }
            if (drained == null)
            {
                drained = new UniTaskCompletionSource();
            }
            return drained.Task;
        }

        private async UniTask Fetch<T>((string address, Type type) key, Entry item) where T : Object
        {
            activeFetches++;
            try
            {
                var lease = await source.AcquireAsync<T>(key.address);
                item.Lease = lease;
                var value = lease.Asset;
                item.Finished = true;
                item.Ready.TrySetResult(value);
            }
            catch (Exception e)
            {
                item.Finished = true;
                cache.Remove(key);
                item.Ready.TrySetException(e);
            }
            finally
            {
                Collect(key, item);
                activeFetches--;
                if (activeFetches == 0 && drained != null)
                {
                    drained.TrySetResult();
                }
            }
        }

        private void Drop((string, Type) key, Entry item)
        {
            --item.Users;
            Collect(key, item);
        }

        private void Collect((string, Type) key, Entry item)
        {
            if (!item.Finished || (!disposed && item.Users > 0))
            {
                return;
            }
            if (cache.TryGetValue(key, out var current) && current == item)
            {
                cache.Remove(key);
            }
            var lease = item.Lease;
            item.Lease = null;
            lease?.Dispose();
        }
    }

    public sealed class PrefabPool : IDisposable
    {
        private readonly IAssetHandle<GameObject> prefab;
        private readonly Stack<GameObject> idle = new Stack<GameObject>();
        private readonly HashSet<GameObject> active = new HashSet<GameObject>();
        private bool disposed;

        public PrefabPool(IAssetHandle<GameObject> ownedPrefab, int warm = 0)
        {
            prefab = ownedPrefab ?? throw new ArgumentNullException(nameof(ownedPrefab));
            for (int i = 0; i < warm; i++)
            {
                var item = Object.Instantiate(prefab.Asset);
                item.SetActive(false);
                idle.Push(item);
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            foreach (var item in active)
            {
                if (item)
                {
                    Object.Destroy(item);
                }
            }
            foreach (var item in idle)
            {
                if (item)
                {
                    Object.Destroy(item);
                }
            }
            active.Clear();
            idle.Clear();
            prefab.Dispose();
        }

        public GameObject Rent(Transform parent = null)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(PrefabPool));
            }
            GameObject item = null;
            while (!item && idle.Count != 0)
            {
                item = idle.Pop();
            }
            if (!item)
            {
                item = Object.Instantiate(prefab.Asset);
            }
            active.Add(item);
            item.transform.SetParent(parent, false);
            item.SetActive(true);
            return item;
        }

        public void Return(GameObject item)
        {
            if (!active.Remove(item))
            {
                throw new ArgumentException("Foreign instance or duplicate return");
            }
            if (!item)
            {
                return;
            }
            item.SetActive(false);
            item.transform.SetParent(null, false);
            idle.Push(item);
        }
    }
}
