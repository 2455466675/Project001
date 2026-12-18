using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameFramework.Framework.Runtime
{
    public sealed class LocalScenes : FrameworkService, IFrameworkScenes
    {
        private sealed class LocalHandle : ISceneHandle
        {
            public Scene SceneObject { get; private set; }
            public bool IsDone => SceneObject.isLoaded;
            public bool IsSucceed => IsValid && IsDone;
            public bool IsValid => SceneObject.IsValid();
            public string LastError => IsValid ? string.Empty : "Scene no longer valid";

            public LocalHandle(Scene scene) => SceneObject = scene;

            public void ActivateScene() => SceneManager.SetActiveScene(SceneObject);

            public async UniTask UnloadAsync()
            {
                if (!IsValid || !SceneObject.isLoaded)
                {
                    return;
                }
                var unloading = SceneManager.UnloadSceneAsync(SceneObject);
                if (unloading == null)
                {
                    throw new InvalidOperationException("Cannot unload the only loaded scene");
                }
                SceneObject = default;
                await unloading;
            }

            public async UniTask WaitAsync() => await UniTask.WaitUntil(() => IsDone || !IsValid);

            public void WaitForAsyncComplete()
            {
                if (!IsDone)
                {
                    throw new NotSupportedException("Use WaitAsync for scene transitions");
                }
            }

            public void Release() { } // Scene ownership ends via UnloadAsync.
        }

        private static Scene Resolve(string path) => path.Contains("/")
            ? SceneManager.GetSceneByPath(path) : SceneManager.GetSceneByName(path);

        private bool loading;

        public ISceneHandle Load(string path, LoadSceneMode mode)
        {
            if (loading)
            {
                throw new InvalidOperationException("Transition already in progress");
            }
            return new LocalHandle(SceneManager.LoadScene(path, new LoadSceneParameters(mode)));
        }

        public UniTask<ISceneHandle> LoadAsync(string path, LoadSceneMode mode) =>
            LoadAsync(path, mode, null, default);

        public async UniTask<ISceneHandle> LoadAsync(string path, LoadSceneMode mode,
            IProgress<float> progress, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (loading)
            {
                throw new InvalidOperationException("Transition already in progress");
            }
            if (mode == LoadSceneMode.Additive && Resolve(path).isLoaded)
            {
                throw new InvalidOperationException("Already loaded: " + path);
            }
            loading = true;
            try
            {
                var operation = SceneManager.LoadSceneAsync(path, mode);
                if (operation == null)
                {
                    throw new InvalidOperationException("Cannot load " + path);
                }
                await operation.ToUniTask(progress: progress);
                var scene = Resolve(path);
                if (!scene.isLoaded)
                {
                    throw new InvalidOperationException("Scene missing: " + path);
                }
                var handle = new LocalHandle(scene);
                // Unity cannot cancel an issued Single load. Finish that transition atomically.
                if (token.IsCancellationRequested && mode == LoadSceneMode.Additive)
                {
                    await handle.UnloadAsync();
                    token.ThrowIfCancellationRequested();
                }
                return handle;
            }
            finally { loading = false; }
        }

        public UniTask UnloadAsync(ISceneHandle handle) => handle.UnloadAsync();
    }
}
